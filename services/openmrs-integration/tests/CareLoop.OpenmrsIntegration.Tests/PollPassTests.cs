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
        await StartEmptyAsync(ct);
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

    [Fact]
    [Trait("Category", "Regression")]
    public async Task A_backlog_bigger_than_one_pass_is_committed_pass_by_pass_so_a_failure_loses_one_batch_not_the_catch_up()
    {
        var ct = TestContext.Current.CancellationToken;
        await StartEmptyAsync(ct);
        var patient = Guid.NewGuid().ToString();
        fixture.OpenMrs.Changed("Patient", patient, $$"""{"resourceType":"Patient","id":"{{patient}}","meta":{"versionId":"1","lastUpdated":"2026-12-19T09:00:00Z"},"gender":"male","birthDate":"1970-01-01"}""");
        for (var minute = 1; minute <= 5; minute++)
        {
            var id = Guid.NewGuid().ToString();
            fixture.OpenMrs.Changed("Observation", id, $$$"""
                {"resourceType":"Observation","id":"{{{id}}}","meta":{"versionId":"1","lastUpdated":"2026-12-19T09:0{{{minute}}}:00Z"},"status":"final",
                 "code":{"coding":[{"system":"https://cielterminology.org","code":"5085"}]},"subject":{"reference":"Patient/{{{patient}}}"},
                 "effectiveDateTime":"2026-12-19T09:00:00Z","valueQuantity":{"value":150,"unit":"mmHg"}}
                """);
        }

        // Two resources a page and one page a pass (the fixture's settings): five readings cannot fit in one pass.
        var published = await PassAsync(ct);
        Assert.Equal(DateTimeOffset.Parse("2026-12-19T09:02:00Z"), await CursorAsync("Observation", ct));

        for (var pass = 0; pass < 10 && await CursorAsync("Observation", ct) < DateTimeOffset.Parse("2026-12-19T09:05:00Z"); pass++)
        {
            published += await PassAsync(ct);
        }

        Assert.Equal(DateTimeOffset.Parse("2026-12-19T09:05:00Z"), await CursorAsync("Observation", ct));
        Assert.Equal(6, published);
    }

    private async Task<int> PassAsync(CancellationToken ct)
    {
        await using var scope = fixture.App.Services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<PollPass>().RunAsync(ct)).Published;
    }

    /// <summary>The collection shares one fake and one database, so each test starts with nothing changed and every cursor at the start.</summary>
    private async Task StartEmptyAsync(CancellationToken ct)
    {
        fixture.OpenMrs.Clear();
        await using var connection = new NpgsqlConnection(fixture.AppConnectionString);
        await connection.OpenAsync(ct);
        await using var reset = new NpgsqlCommand("UPDATE cursors SET last_updated = '1970-01-01T00:00:00Z'", connection);
        await reset.ExecuteNonQueryAsync(ct);
    }

    private async Task<DateTimeOffset> CursorAsync(string type, CancellationToken ct)
    {
        await using var connection = new NpgsqlConnection(fixture.AppConnectionString);
        await connection.OpenAsync(ct);
        await using var read = new NpgsqlCommand("SELECT last_updated FROM cursors WHERE resource_type = @type", connection);
        read.Parameters.AddWithValue("type", type);
        return new DateTimeOffset(((DateTime)(await read.ExecuteScalarAsync(ct))!).ToUniversalTime(), TimeSpan.Zero);
    }

    private async Task<long> OutboxCountAsync(CancellationToken ct)
    {
        await using var connection = new NpgsqlConnection(fixture.AppConnectionString);
        await connection.OpenAsync(ct);
        await using var count = new NpgsqlCommand("SELECT count(*) FROM wolverine.wolverine_outgoing_envelopes", connection);
        return (long)(await count.ExecuteScalarAsync(ct))!;
    }
}

/// <summary>OpenMRS's FHIR API in memory: a search returns the resources changed at or after <c>_lastUpdated=ge</c>, oldest
/// first, <c>_count</c> a page with a <c>next</c> link while more remain; a read returns one by id.</summary>
public sealed class FakeOpenmrs : HttpMessageHandler
{
    private readonly ConcurrentDictionary<string, ConcurrentDictionary<string, string>> changed = new();

    public void Changed(string type, string id, string json) => changed.GetOrAdd(type, _ => new())[id] = json;

    public void Clear() => changed.Clear();

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var uri = request.RequestUri!;
        var query = System.Web.HttpUtility.ParseQueryString(uri.Query);
        string? body;
        if (query["_getpages"] is { } pagedType)
        {
            body = Page(pagedType, DateTimeOffset.Parse(query["since"]!), int.Parse(query["_getpagesoffset"]!), int.Parse(query["_count"]!));
        }
        else
        {
            var path = uri.AbsolutePath.Split("/R4/").Last().Split('/');
            body = path.Length == 2
                ? (changed.TryGetValue(path[0], out var byId) && byId.TryGetValue(path[1], out var one) ? one : null)
                : Page(path[0], DateTimeOffset.Parse(query["_lastUpdated"]!["ge".Length..]), 0, int.Parse(query["_count"]!));
        }

        return Task.FromResult(body is null
            ? new HttpResponseMessage(HttpStatusCode.NotFound)
            : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/fhir+json") });
    }

    private string Page(string type, DateTimeOffset since, int offset, int count)
    {
        var matching = (changed.TryGetValue(type, out var byId) ? byId.Values : [])
            .Select(json => (json, at: DateTimeOffset.Parse(System.Text.Json.JsonDocument.Parse(json).RootElement.GetProperty("meta").GetProperty("lastUpdated").GetString()!)))
            .Where(r => r.at >= since).OrderBy(r => r.at).Select(r => r.json).ToList();
        var next = offset + count < matching.Count
            ? $$""","link":[{"relation":"next","url":"http://fake-openmrs/openmrs/ws/fhir2/R4?_getpages={{type}}&_getpagesoffset={{offset + count}}&_count={{count}}&since={{Uri.EscapeDataString(since.ToString("o"))}}"}]"""
            : "";
        return "{\"resourceType\":\"Bundle\",\"type\":\"searchset\"" + next + ",\"entry\":[" + string.Join(",", matching.Skip(offset).Take(count).Select(json => "{\"resource\":" + json + "}")) + "]}";
    }
}
