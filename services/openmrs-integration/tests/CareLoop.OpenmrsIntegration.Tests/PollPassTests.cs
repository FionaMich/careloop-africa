using System.Collections.Concurrent;
using System.Net;
using System.Text;
using CareLoop.OpenmrsIntegration.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace CareLoop.OpenmrsIntegration.Tests;

[Collection(IntegrationCollection.Name)]
public sealed class PollPassTests(IntegrationFixture fixture)
{
    [Fact]
    [Trait("Category", "Regression")]
    public async Task Every_event_of_a_pass_leaves_the_outbox_when_a_patient_and_an_observation_changed_together()
    {
        var ct = TestContext.Current.CancellationToken;
        var patient = Guid.NewGuid().ToString();
        var observation = Guid.NewGuid().ToString();
        fixture.OpenMrs.Changed("Patient", patient, $$"""{"resourceType":"Patient","id":"{{patient}}","meta":{"versionId":"1","lastUpdated":"2026-12-19T08:00:00Z"},"gender":"female","birthDate":"1961-04-02"}""");
        fixture.OpenMrs.Changed("Observation", observation, $$$"""
            {"resourceType":"Observation","id":"{{{observation}}}","meta":{"versionId":"1","lastUpdated":"2026-12-19T08:00:01Z"},"status":"final",
             "code":{"coding":[{"system":"https://cielterminology.org","code":"5085"}]},"subject":{"reference":"Patient/{{{patient}}}"},
             "effectiveDateTime":"2026-12-19T07:59:00Z","valueQuantity":{"value":182,"unit":"mmHg"}}
            """);

        await using var scope = fixture.App.Services.CreateAsyncScope();
        var report = await scope.ServiceProvider.GetRequiredService<PollPass>().RunAsync(ct);

        Assert.Equal(2, report.Published);
        var deadline = DateTime.UtcNow.AddSeconds(30);
        long waiting;
        do
        {
            await Task.Delay(200, ct);
            waiting = await OutboxCountAsync(ct);
        }
        while (waiting > 0 && DateTime.UtcNow < deadline);

        Assert.True(waiting == 0, $"{waiting} event(s) were written to the outbox and never sent (issue #14)");
    }

    private async Task<long> OutboxCountAsync(CancellationToken ct)
    {
        await using var connection = new NpgsqlConnection(fixture.AppConnectionString);
        await connection.OpenAsync(ct);
        await using var count = new NpgsqlCommand("SELECT count(*) FROM wolverine.wolverine_outgoing_envelopes", connection);
        return (long)(await count.ExecuteScalarAsync(ct))!;
    }
}

/// <summary>OpenMRS's FHIR API in memory: a search returns the resources marked changed, a read returns one by id.</summary>
public sealed class FakeOpenmrs : HttpMessageHandler
{
    private readonly ConcurrentDictionary<string, ConcurrentDictionary<string, string>> changed = new();

    public void Changed(string type, string id, string json) => changed.GetOrAdd(type, _ => new())[id] = json;

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var path = request.RequestUri!.AbsolutePath.Split("/R4/").Last().Split('/');
        var resources = changed.TryGetValue(path[0], out var byId) ? byId.ToArray() : [];
        string? body = path.Length == 2
            ? resources.Where(r => r.Key == path[1]).Select(r => r.Value).FirstOrDefault()
            : "{\"resourceType\":\"Bundle\",\"type\":\"searchset\",\"entry\":[" + string.Join(",", resources.Select(r => "{\"resource\":" + r.Value + "}")) + "]}";
        return Task.FromResult(body is null
            ? new HttpResponseMessage(HttpStatusCode.NotFound)
            : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/fhir+json") });
    }
}
