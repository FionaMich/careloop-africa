using System.Net;
using System.Text;
using CareLoop.OpenmrsIntegration.Infrastructure;
using Microsoft.Extensions.Configuration;

namespace CareLoop.OpenmrsIntegration.Tests;

public sealed class OpenmrsClientTests
{
    [Fact]
    [Trait("Category", "Regression")]
    public async Task The_request_timeout_comes_from_configuration_and_a_timeout_is_reported_as_one()
    {
        // Under load OpenMRS took 34 s to answer the first page of a catch-up; a fixed 30 s timeout failed every pass, so the
        // Observation cursor could never move (issue #20).
        var options = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["OpenMrs:BaseUrl"] = "http://slow-openmrs/openmrs", ["OpenMrs:TimeoutSeconds"] = "1" })
            .Build().GetSection(OpenmrsOptions.Section).Get<OpenmrsOptions>()!;
        var http = new HttpClient(new AnswersAfter(TimeSpan.FromSeconds(5)));
        OpenmrsClient.Configure(http, options);

        var error = await Assert.ThrowsAsync<OpenmrsUnavailableException>(() =>
            new OpenmrsClient(http, options).ChangedSinceAsync("Observation", DateTimeOffset.UnixEpoch, TestContext.Current.CancellationToken));

        Assert.Equal("OpenMRS did not answer within 1 s", error.Message);
    }

    private sealed class AnswersAfter(TimeSpan delay) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            await Task.Delay(delay, cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("""{"resourceType":"Bundle","type":"searchset"}""", Encoding.UTF8, "application/fhir+json") };
        }
    }
}
