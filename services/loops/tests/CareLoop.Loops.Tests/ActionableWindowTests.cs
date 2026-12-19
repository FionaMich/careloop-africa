using System.Net.Http.Json;
using System.Text.Json;
using CareLoop.Loops.Domain;
using CareLoop.Loops.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CareLoop.Loops.Tests;

/// <summary>Issue #23: a reading too old to act on opens no loop, and one patient holds one open loop per type.</summary>
[Collection(IntegrationCollection.Name)]
[Trait("Category", "Regression")]
public sealed class ActionableWindowTests(IntegrationFixture fixture)
{
    private static readonly Candidate LowGlucose = new(LoopType.RedFlagGlucose, "glucose-low", "3.1 mmol/L");
    private static readonly Candidate RaisedBp = new(LoopType.AbnormalBp, "bp-above-target", "150/95");
    private static readonly Candidate SevereBp = new(LoopType.RedFlagBp, "bp-severe", "184/114");
    private static DateTimeOffset Now => DateTimeOffset.UtcNow;
    private static string NewPatient() => $"patient-{Guid.NewGuid():N}";

    [Fact]
    public async Task A_red_flag_reading_older_than_its_window_on_first_read_opens_no_loop()
    {
        var patient = NewPatient();

        var (loop, events) = await OpenAsync(patient, LowGlucose, $"obs:{Guid.NewGuid()}", Now.AddDays(-20));

        Assert.Null(loop);
        Assert.Empty(events);
        Assert.Empty(await LoopsOfAsync(patient));
    }

    [Fact]
    public async Task A_red_flag_reading_inside_its_window_still_opens_a_loop()
    {
        var patient = NewPatient();

        var (loop, _) = await OpenAsync(patient, LowGlucose, $"obs:{Guid.NewGuid()}", Now.AddDays(-2));

        Assert.NotNull(loop);
        Assert.Single(await LoopsOfAsync(patient));
    }

    [Fact]
    public async Task A_missed_visit_has_no_window_because_its_clock_starts_at_the_missed_date()
    {
        var patient = NewPatient();

        var (loop, _) = await OpenAsync(patient, new Candidate(LoopType.MissedVisit, "visit-missed", "2026-10-01"), $"visit:{Guid.NewGuid()}", Now.AddDays(-60));

        Assert.NotNull(loop);
    }

    [Fact]
    public async Task A_second_reading_of_the_same_type_joins_the_open_loop_once_and_keeps_its_clock()
    {
        var patient = NewPatient();
        var second = $"obs:{Guid.NewGuid()}";
        var (first, _) = await OpenAsync(patient, RaisedBp, $"obs:{Guid.NewGuid()}", Now.AddDays(-3));

        await OpenAsync(patient, RaisedBp with { TriggerValue = "158/99" }, second, Now.AddDays(-1));
        await OpenAsync(patient, RaisedBp with { TriggerValue = "158/99" }, second, Now.AddDays(-1));

        var loop = Assert.Single(await LoopsOfAsync(patient));
        Assert.Equal(first!.Id, loop.Id);
        Assert.Equal(first.OpenedAt, loop.OpenedAt, TimeSpan.FromMilliseconds(1));
        Assert.Single(loop.Steps, s => s.What.Contains(second) && s.What.Contains("158/99"));
    }

    [Fact]
    public async Task A_more_severe_reading_still_opens_its_own_loop_beside_the_raised_one()
    {
        var patient = NewPatient();
        await OpenAsync(patient, RaisedBp, $"obs:{Guid.NewGuid()}", Now.AddDays(-3));

        await OpenAsync(patient, SevereBp, $"obs:{Guid.NewGuid()}", Now.AddHours(-2));

        Assert.Equal([LoopType.AbnormalBp, LoopType.RedFlagBp], (await LoopsOfAsync(patient)).Select(l => l.Type).Order());
    }

    [Fact]
    public async Task Reconcile_reports_without_changing_anything_then_closes_stale_and_duplicate_loops_on_apply()
    {
        var ct = TestContext.Current.CancellationToken;
        var stale = NewPatient();
        var twice = NewPatient();
        var old = Loop.Open(stale, null, LoopType.RedFlagGlucose, "glucose-low", "3.0 mmol/L", $"obs:{Guid.NewGuid()}", OwnerRole.Clinician, Now.AddDays(-40), TimeSpan.FromHours(1), TimeSpan.FromDays(1), TimeSpan.FromDays(7), "ke", Now);
        var kept = Loop.Open(twice, null, LoopType.AbnormalBp, "bp-above-target", "150/95", $"obs:{Guid.NewGuid()}", OwnerRole.Nurse, Now.AddDays(-10), TimeSpan.FromHours(24), TimeSpan.FromDays(3), TimeSpan.FromDays(14), "ke", Now);
        var duplicate = Loop.Open(twice, null, LoopType.AbnormalBp, "bp-above-target", "152/96", $"obs:{Guid.NewGuid()}", OwnerRole.Nurse, Now.AddDays(-5), TimeSpan.FromHours(24), TimeSpan.FromDays(3), TimeSpan.FromDays(14), "ke", Now);
        using (var scope = fixture.App.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<LoopsDb>();
            db.Loops.AddRange(old, kept, duplicate);
            await db.SaveChangesAsync(ct);
        }

        using var client = fixture.App.CreateClient();
        var dry = await client.PostAsJsonAsync("/v1/loops/reconcile", new { by = "clinical-lead", apply = false }, ct);
        dry.EnsureSuccessStatusCode();
        var report = await dry.Content.ReadFromJsonAsync<JsonElement>(ct);
        var listed = report.GetProperty("loopIds").EnumerateArray().Select(e => e.GetGuid()).ToList();
        Assert.False(report.GetProperty("applied").GetBoolean());
        Assert.Contains(old.Id, listed);
        Assert.Contains(duplicate.Id, listed);
        Assert.DoesNotContain(kept.Id, listed);
        Assert.All(await LoopsOfAsync(stale, twice), l => Assert.NotEqual(LoopStatus.Closed, l.Status));

        var applied = await client.PostAsJsonAsync("/v1/loops/reconcile", new { by = "clinical-lead", apply = true }, ct);
        applied.EnsureSuccessStatusCode();

        var after = (await LoopsOfAsync(stale, twice)).ToDictionary(l => l.Id);
        Assert.Equal("OutsideWindow", after[old.Id].CloseReason?.ToString());
        Assert.Equal("Duplicate", after[duplicate.Id].CloseReason?.ToString());
        Assert.Equal($"loop:{kept.Id}", after[duplicate.Id].EvidenceRef);
        Assert.NotEqual(LoopStatus.Closed, after[kept.Id].Status);
    }

    private async Task<(Loop? Loop, List<object> Events)> OpenAsync(string patient, Candidate c, string source, DateTimeOffset recordedAt)
    {
        var ct = TestContext.Current.CancellationToken;
        using var scope = fixture.App.Services.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<LoopCommands>().OpenAsync(patient, null, c, source, recordedAt, ct);
        await scope.ServiceProvider.GetRequiredService<LoopsDb>().SaveChangesAsync(ct);
        return result;
    }

    private async Task<List<Loop>> LoopsOfAsync(params string[] patients)
    {
        using var scope = fixture.App.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<LoopsDb>().Loops.AsNoTracking().Where(l => patients.Contains(l.PatientRef!)).ToListAsync(TestContext.Current.CancellationToken);
    }
}
