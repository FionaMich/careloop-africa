using CareLoop.Messaging.Api;
using Microsoft.Extensions.Logging;
using System.Net;
using System.Net.Http.Json;
using CareLoop.Markets;
using CareLoop.Messaging.Domain;
using CareLoop.Messaging.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CareLoop.Messaging.Tests;

/// <summary>The three Africa's Talking callbacks and the outbox dispatcher, against the real service with a stubbed gateway.</summary>
[Collection(IntegrationCollection.Name)]
public sealed class AfricasTalkingCallbackTests(IntegrationFixture fixture)
{
    private const string Base = "/v1/gateway/africastalking";
    private static string WithToken(string path) => $"{Base}{path}?token={IntegrationFixture.CallbackToken}";

    [Fact, Trait("Category", "EdgeCase")]
    public async Task EC_MSG_009_a_callback_without_the_shared_token_is_refused_before_anything_is_read()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = fixture.App.CreateClient();
        var form = Form(("sessionId", "s1"), ("phoneNumber", "+200000000001"), ("text", ""));

        var missing = await client.PostAsync($"{Base}/ussd", form, ct);
        var wrong = await client.PostAsync($"{Base}/ussd?token=not-the-token", Form(("sessionId", "s1"), ("phoneNumber", "+200000000001"), ("text", "")), ct);
        var sms = await client.PostAsync($"{Base}/sms?token=", Form(("from", "+200000000001"), ("text", "STOP")), ct);

        Assert.Equal(HttpStatusCode.Unauthorized, missing.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, sms.StatusCode);
    }

    [Fact]
    public async Task a_ussd_callback_answers_in_africas_talking_plain_text_with_CON_then_END()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = fixture.App.CreateClient();
        var (patientRef, phone) = await ConsentedPatientAsync(client, ct);
        var session = $"ATUid_{Guid.NewGuid():N}";

        var first = await client.PostAsync(WithToken("/ussd"), Form(("sessionId", session), ("serviceCode", "*384*1234#"), ("phoneNumber", phone), ("text", "")), ct);
        var menu = await first.Content.ReadAsStringAsync(ct);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.StartsWith("text/plain", first.Content.Headers.ContentType!.MediaType);
        Assert.StartsWith("CON ", menu);

        var exit = await client.PostAsync(WithToken("/ussd"), Form(("sessionId", session), ("phoneNumber", phone), ("text", "3")), ct);
        Assert.StartsWith("END ", await exit.Content.ReadAsStringAsync(ct));
        _ = patientRef;
    }

    [Fact, Trait("Category", "EdgeCase")]
    public async Task EC_MSG_011_two_steps_of_one_new_ussd_session_arriving_at_once_are_both_answered()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = fixture.App.CreateClient();
        var (_, phone) = await ConsentedPatientAsync(client, ct);
        var session = $"ATUid_{Guid.NewGuid():N}";

        // The gateway retries a slow first step while the next one is already on its way: both insert the same session id.
        var replies = await Task.WhenAll(
            client.PostAsync(WithToken("/ussd"), Form(("sessionId", session), ("phoneNumber", phone), ("text", "")), ct),
            client.PostAsync(WithToken("/ussd"), Form(("sessionId", session), ("phoneNumber", phone), ("text", "1")), ct));

        Assert.All(replies, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        foreach (var r in replies) Assert.Matches("^(CON|END) ", await r.Content.ReadAsStringAsync(ct));
    }

    [Fact]
    public async Task an_incoming_sms_saying_STOP_withdraws_consent()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = fixture.App.CreateClient();
        var (patientRef, phone) = await ConsentedPatientAsync(client, ct);

        var inbound = await client.PostAsync(WithToken("/sms"), Form(("from", phone), ("to", "20880"), ("text", "STOP"), ("id", "ATXid_in1"), ("date", "2026-12-17 09:00:00")), ct);

        Assert.Equal(HttpStatusCode.OK, inbound.StatusCode);
        var consent = await client.GetFromJsonAsync<ConsentView>($"/v1/consents/{patientRef}", ct);
        Assert.Equal("Withdrawn", consent!.Status);
    }

    [Fact]
    public async Task the_dispatcher_hands_queued_rows_to_the_gateway_and_a_delivery_report_closes_them_by_provider_id()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = fixture.App.CreateClient();
        var (patientRef, phone) = await ConsentedPatientAsync(client, ct);
        var providerId = $"ATXid_{Guid.NewGuid():N}";
        var sent = new List<string>();
        var gateway = AfricasTalkingGatewayTests.Gateway(new AfricasTalkingOptions { ApiKey = "k" }, async req =>
        {
            sent.Add(await req.Content!.ReadAsStringAsync());
            return AfricasTalkingGatewayTests.Json($$$"""{"SMSMessageData":{"Recipients":[{"statusCode":101,"status":"Success","messageId":"{{{providerId}}}"}]}}""");
        });

        await using (var scope = fixture.App.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MessagingDb>();
            var hash = await ParkOtherRowsAsync(db, scope.ServiceProvider.GetRequiredService<Phones>(), phone, ct);
            var accepted = await GatewayDispatcher.DispatchOnceAsync(db, gateway, scope.ServiceProvider.GetRequiredService<Phones>(), TimeProvider.System, Logger(), ct);
            Assert.Equal(1, accepted);
            var row = await db.Gateway.AsNoTracking().SingleAsync(g => g.PhoneHash == hash, ct);
            Assert.Equal(providerId, row.ProviderMessageId);
            Assert.False(row.Delivered);
        }

        Assert.Contains($"to={Uri.EscapeDataString(phone)}", Assert.Single(sent));

        var report = await client.PostAsync(WithToken("/delivery"), Form(("id", providerId), ("status", "Success"), ("phoneNumber", phone), ("networkCode", "63902")), ct);
        Assert.Equal(HttpStatusCode.OK, report.StatusCode);

        var messages = await client.GetFromJsonAsync<List<MessageView>>($"/v1/patients/{patientRef}/messages", ct);
        Assert.Equal("Delivered", Assert.Single(messages!).Status);
    }

    [Fact, Trait("Category", "EdgeCase")]
    public async Task EC_MSG_010_a_send_the_gateway_refuses_counts_an_attempt_stays_queued_and_logs_no_number()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = fixture.App.CreateClient();
        var (_, phone) = await ConsentedPatientAsync(client, ct);
        var gateway = AfricasTalkingGatewayTests.Gateway(new AfricasTalkingOptions { ApiKey = "k" }, _ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.Forbidden)));

        await using var scope = fixture.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MessagingDb>();
        var phones = scope.ServiceProvider.GetRequiredService<Phones>();
        var hash = await ParkOtherRowsAsync(db, phones, phone, ct);
        var before = fixture.ExportedLogs.Count;

        var accepted = await GatewayDispatcher.DispatchOnceAsync(db, gateway, phones, TimeProvider.System, Logger(), ct);

        Assert.Equal(0, accepted);
        var row = await db.Gateway.AsNoTracking().SingleAsync(g => g.PhoneHash == hash, ct);
        Assert.Null(row.ProviderMessageId);
        Assert.Equal(1, row.SendAttempts);
        Assert.Equal("http-403", row.ProviderStatus);
        var lines = fixture.ExportedLogs.Skip(before).ToList();
        Assert.Contains(lines, l => l.Contains("not accepted"));
        Assert.DoesNotContain(lines, l => l.Contains(phone) || l.Contains(phone[^9..]));
    }

    private ILogger Logger() => fixture.App.Services.GetRequiredService<ILoggerFactory>().CreateLogger("dispatcher-test");

    private static FormUrlEncodedContent Form(params (string, string)[] fields) => new(fields.Select(f => new KeyValuePair<string, string>(f.Item1, f.Item2)));

    private static async Task<(string PatientRef, string Phone)> ConsentedPatientAsync(HttpClient client, CancellationToken ct)
    {
        var patientRef = $"at-{Guid.NewGuid():N}";
        var phone = MarketPack.Current().Phone.ToE164(IntegrationFixture.NationalPhone(Random.Shared.Next(10000, 99999)))!;
        var consent = await client.PutAsJsonAsync($"/v1/consents/{patientRef}", new { phone, language = "en", disclosureRecorded = true }, ct);
        Assert.True(consent.IsSuccessStatusCode, $"consent: {consent.StatusCode}");
        return (patientRef, phone);
    }

    /// <summary>Rows other tests queued are marked as spent so one dispatch pass sees only this test's row.</summary>
    private static async Task<string> ParkOtherRowsAsync(MessagingDb db, Phones phones, string phone, CancellationToken ct)
    {
        var hash = phones.Hash(phone);
        await db.Gateway.Where(g => g.PhoneHash != hash && g.ProviderMessageId == null).ExecuteUpdateAsync(s => s.SetProperty(g => g.SendAttempts, GatewayDispatcher.MaxSendAttempts), ct);
        return hash;
    }
}
