using System.Net;
using System.Net.Http.Json;
using Npgsql;

namespace CareLoop.OpenmrsIntegration.Tests;

/// <summary>Issue #24: readings stored under the old mapping (LOINC 2345-7, glucose in mg/dL) are read again from OpenMRS and
/// published as today's mapper reads them, once.</summary>
[Collection(IntegrationCollection.Name)]
[Trait("Category", "Regression")]
public sealed class ReplayTests(IntegrationFixture fixture)
{
    public sealed record Report(int Read, int Published, int Unchanged, List<string> Missing);

    [Fact]
    public async Task A_pre_fix_glucose_reading_in_mg_dl_is_replayed_once_as_mmol_l_under_the_code_the_rules_know()
    {
        var ct = TestContext.Current.CancellationToken;
        fixture.OpenMrs.Clear();
        var patient = Guid.NewGuid().ToString();
        var observation = Guid.NewGuid().ToString();
        fixture.OpenMrs.Changed("Observation", observation, $$$"""
            {"resourceType":"Observation","id":"{{{observation}}}","meta":{"versionId":"1","lastUpdated":"2026-12-10T08:00:00Z"},"status":"final",
             "code":{"coding":[{"system":"http://loinc.org","code":"2345-7"},{"system":"https://cielterminology.org","code":"887"}]},
             "subject":{"reference":"Patient/{{{patient}}}"},"effectiveDateTime":"2026-12-10T07:55:00Z","valueQuantity":{"value":256,"unit":"mg/dL"}}
            """);
        await StorePreFixRowAsync(observation, patient, ct);
        using var client = fixture.App.CreateClient();

        var first = await ReplayAsync(client, [observation], ct);

        Assert.Equal((1, 1, 0), (first.Read, first.Published, first.Unchanged));
        Assert.Empty(first.Missing);
        var (code, value, unit) = await StoredAsync(observation, ct);
        Assert.Equal(("2339-0", 14.2m, "mmol/L"), (code, value, unit));

        var second = await ReplayAsync(client, [observation], ct);
        Assert.True(second is { Published: 0, Unchanged: 1 }, $"a second replay must publish nothing, it published {second.Published}");
    }

    [Fact]
    public async Task An_id_OpenMRS_does_not_hold_is_reported_missing_and_publishes_nothing()
    {
        var ct = TestContext.Current.CancellationToken;
        fixture.OpenMrs.Clear();
        using var client = fixture.App.CreateClient();
        var gone = Guid.NewGuid().ToString();

        var report = await ReplayAsync(client, [gone], ct);

        Assert.Equal(0, report.Published);
        Assert.Equal([gone], report.Missing);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(201)]
    public async Task A_replay_with_no_ids_or_more_than_one_batch_is_refused(int count)
    {
        using var client = fixture.App.CreateClient();

        var response = await client.PostAsJsonAsync("/v1/observations/replay", new { ids = Enumerable.Range(0, count).Select(_ => Guid.NewGuid().ToString()) }, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static async Task<Report> ReplayAsync(HttpClient client, string[] ids, CancellationToken ct)
    {
        var response = await client.PostAsJsonAsync("/v1/observations/replay", new { ids }, ct);
        Assert.True(response.IsSuccessStatusCode, $"replay answered {(int)response.StatusCode}");
        return (await response.Content.ReadFromJsonAsync<Report>(ct))!;
    }

    /// <summary>The row exactly as the mapper before issue #15 stored it: the LOINC neighbour and the unconverted value.</summary>
    private async Task StorePreFixRowAsync(string observation, string patient, CancellationToken ct)
    {
        await using var connection = new NpgsqlConnection(fixture.AppConnectionString);
        await connection.OpenAsync(ct);
        await using var insert = new NpgsqlCommand("INSERT INTO observations (observation_ref, patient_ref, code, value, unit, effective_at) VALUES (@o, @p, '2345-7', 256, 'mg/dL', '2026-12-10T07:55:00Z')", connection);
        insert.Parameters.AddWithValue("o", observation);
        insert.Parameters.AddWithValue("p", patient);
        await insert.ExecuteNonQueryAsync(ct);
    }

    private async Task<(string Code, decimal? Value, string? Unit)> StoredAsync(string observation, CancellationToken ct)
    {
        await using var connection = new NpgsqlConnection(fixture.AppConnectionString);
        await connection.OpenAsync(ct);
        await using var read = new NpgsqlCommand("SELECT code, value, unit FROM observations WHERE observation_ref = @o", connection);
        read.Parameters.AddWithValue("o", observation);
        await using var row = await read.ExecuteReaderAsync(ct);
        Assert.True(await row.ReadAsync(ct), "the observation row is gone");
        return (row.GetString(0), row.IsDBNull(1) ? null : row.GetDecimal(1), row.IsDBNull(2) ? null : row.GetString(2));
    }
}
