using Microsoft.Extensions.Logging;
using System.Net;
using System.Text;
using CareLoop.Messaging.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CareLoop.Messaging.Tests;

/// <summary>Africa's Talking is never called in a test: a stub answers as its sandbox would, so these prove the call we make and how we read the answer.</summary>
public sealed class AfricasTalkingGatewayTests
{
    private const string Number = "+200000000001"; // E.164 with no real country code; the market packs own the real formats

    [Fact]
    public async Task sends_one_form_post_to_version1_messaging_with_the_key_in_a_header_and_reads_the_message_id()
    {
        HttpRequestMessage? seen = null;
        string? body = null;
        var gateway = Gateway(new AfricasTalkingOptions { ApiKey = "sandbox-key", From = "CARELOOP" }, async req =>
        {
            seen = req;
            body = await req.Content!.ReadAsStringAsync();
            return Json("""{"SMSMessageData":{"Message":"Sent to 1/1 Total Cost: KES 0.8000","Recipients":[{"statusCode":101,"number":"+200000000001","status":"Success","cost":"KES 0.8000","messageId":"ATXid_abc123"}]}}""");
        });

        var result = await gateway.SendAsync(Number, "Hello from the clinic", TestContext.Current.CancellationToken);

        Assert.True(result.Accepted);
        Assert.Equal("ATXid_abc123", result.ProviderMessageId);
        Assert.Equal(HttpMethod.Post, seen!.Method);
        Assert.Equal("/version1/messaging", seen.RequestUri!.AbsolutePath);
        Assert.Equal("api.sandbox.africastalking.com", seen.RequestUri.Host);
        Assert.Equal("sandbox-key", seen.Headers.GetValues("apiKey").Single());
        Assert.Contains("username=sandbox", body);
        Assert.Contains("to=%2B200000000001", body);
        Assert.Contains("message=Hello+from+the+clinic", body);
        Assert.Contains("from=CARELOOP", body);
    }

    [Theory]
    [InlineData(403, "InsufficientBalance")]
    [InlineData(406, "UserInBlacklist")]
    public async Task a_recipient_the_gateway_refuses_is_not_accepted_and_keeps_the_provider_status(int code, string status)
    {
        var gateway = Gateway(new AfricasTalkingOptions { ApiKey = "k" }, _ => Task.FromResult(Json($$$"""{"SMSMessageData":{"Recipients":[{"statusCode":{{{code}}},"status":"{{{status}}}","number":"{{{Number}}}"}]}}""")));

        var result = await gateway.SendAsync(Number, "x", TestContext.Current.CancellationToken);

        Assert.False(result.Accepted);
        Assert.Null(result.ProviderMessageId);
        Assert.Equal(status, result.Status);
    }

    [Fact]
    public async Task an_http_error_is_not_accepted_and_the_warning_names_only_the_status_code()
    {
        var logger = new ListLogger();
        var gateway = Gateway(new AfricasTalkingOptions { ApiKey = "k" }, _ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized)), logger);

        var result = await gateway.SendAsync(Number, "the text", TestContext.Current.CancellationToken);

        Assert.False(result.Accepted);
        Assert.Equal("http-401", result.Status);
        var line = Assert.Single(logger.Lines);
        Assert.Contains("401", line);
        Assert.DoesNotContain("200000000001", line);
        Assert.DoesNotContain("the text", line);
    }

    [Fact]
    public void the_gateway_is_off_until_an_api_key_exists()
    {
        Assert.False(new AfricasTalkingOptions().Enabled);
        Assert.False(new AfricasTalkingOptions { ApiKey = "  " }.Enabled);
        Assert.True(new AfricasTalkingOptions { ApiKey = "k" }.Enabled);
    }

    [Fact, Trait("Category", "EdgeCase")]
    public async Task EC_MSG_022_airtime_data_and_voice_requests_match_the_documented_shapes_and_airtime_carries_an_idempotency_key()
    {
        var seen = new List<(HttpRequestMessage Request, string Body)>();
        var gateway = Gateway(new AfricasTalkingOptions { ApiKey = "sandbox-key", VoiceNumber = "+200000000100", AgentNumber = "+200000000200" }, async req =>
        {
            seen.Add((req, await req.Content!.ReadAsStringAsync()));
            return req.RequestUri!.AbsolutePath switch
            {
                "/version1/airtime/send" => Json("""{"numSent":1,"totalAmount":"KES 50.0000","responses":[{"phoneNumber":"+200000000001","amount":"KES 50.0000","status":"Sent","requestId":"ATQid_1","errorMessage":"None"}],"errorMessage":"None"}"""),
                "/mobile/data/request" => Json("""{"entries":[{"phoneNumber":"+200000000001","provider":"Safaricom","status":"Queued","transactionId":"ATPid_1","value":"KES 10.0000"}]}"""),
                _ => Json("""{"entries":[{"phoneNumber":"+200000000001","status":"Queued","sessionId":"ATVId_1"}],"errorMessage":"None"}"""),
            };
        });
        var ct = TestContext.Current.CancellationToken;

        var airtime = await gateway.SendAirtimeAsync(Number, "KES 50.00", "reward-1", ct);
        var data = await gateway.RequestDataAsync(Number, 50, "Day", "reward-2", ct);
        var call = await gateway.CallAsync(Number, "call-1", ct);

        Assert.Equal((true, "ATQid_1"), (airtime.Accepted, airtime.ProviderMessageId));
        Assert.Equal((true, "ATPid_1"), (data.Accepted, data.ProviderMessageId));
        Assert.Equal((true, "ATVId_1"), (call.Accepted, call.ProviderMessageId));
        var (a, aBody) = seen[0];
        Assert.Equal("api.sandbox.africastalking.com", a.RequestUri!.Host);
        Assert.Equal("reward-1", a.Headers.GetValues("Idempotency-Key").Single());
        Assert.Contains("\"amount\":\"KES 50.00\"", aBody);
        Assert.Contains("\"username\":\"sandbox\"", aBody);
        var (d, dBody) = seen[1];
        Assert.Equal("bundles.sandbox.africastalking.com", d.RequestUri!.Host);
        Assert.Contains("\"unit\":\"MB\"", dBody);
        Assert.Contains("\"validity\":\"Day\"", dBody);
        var (v, vBody) = seen[2];
        Assert.Equal(("voice.africastalking.com", "/call"), (v.RequestUri!.Host, v.RequestUri.AbsolutePath));
        Assert.Contains("from=%2B200000000100", vBody);
        Assert.All(seen, s => Assert.Equal("sandbox-key", s.Request.Headers.GetValues("apiKey").Single()));
    }

    [Fact]
    public async Task a_failed_airtime_send_is_reported_with_the_provider_reason_and_no_request_id()
    {
        var gateway = Gateway(new AfricasTalkingOptions { ApiKey = "k" }, _ => Task.FromResult(Json("""{"numSent":0,"responses":[{"phoneNumber":"+200000000001","status":"Failed","requestId":"None","errorMessage":"Insufficient Credit"}],"errorMessage":"None"}""")));
        var result = await gateway.SendAirtimeAsync(Number, "KES 50.00", "reward-3", TestContext.Current.CancellationToken);
        Assert.False(result.Accepted);
        Assert.Equal("Insufficient Credit", result.Status);
    }

    internal static AfricasTalkingGateway Gateway(AfricasTalkingOptions options, Func<HttpRequestMessage, Task<HttpResponseMessage>> answer, ILogger<AfricasTalkingGateway>? logger = null) =>
        new(new HttpClient(new StubHandler(answer)), Options.Create(options), logger ?? NullLogger<AfricasTalkingGateway>.Instance);

    internal static HttpResponseMessage Json(string json) => new(HttpStatusCode.Created) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    internal sealed class StubHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => answer(request);
    }

    internal sealed class ListLogger : ILogger<AfricasTalkingGateway>
    {
        public List<string> Lines { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) => Lines.Add(formatter(state, exception));
    }
}
