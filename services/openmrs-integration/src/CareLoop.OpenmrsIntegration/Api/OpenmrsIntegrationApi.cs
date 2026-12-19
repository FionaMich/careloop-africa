using CareLoop.OpenmrsIntegration.Domain;
using CareLoop.OpenmrsIntegration.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace CareLoop.OpenmrsIntegration.Api;

public sealed record ReplayRequest(IReadOnlyList<string>? Ids);

public sealed record PatientSummaryView(string PatientRef, string? Sex, string? AgeBand, bool Deceased, bool HasCommunityRef, DateTimeOffset? LastEncounterAt);

public static class OpenmrsIntegrationApi
{
    public static RouteGroupBuilder MapOpenmrsIntegrationApi(this RouteGroupBuilder v1)
    {
        v1.MapPost("/poll", async (PollPass pass, CancellationToken ct) => Results.Ok(await pass.RunAsync(ct)));
        // One batch of at most 200 ids, so a request commits in reasonable time on a slow OpenMRS (issue #24).
        v1.MapPost("/observations/replay", async (ReplayRequest request, PollPass pass, CancellationToken ct) =>
            request.Ids is { Count: > 0 and <= 200 } ids ? Results.Ok(await pass.ReplayObservationsAsync(ids, ct)) : Results.BadRequest("Send between 1 and 200 observation ids"));
        v1.MapGet("/status", async (OpenmrsIntegrationDb db, CancellationToken ct) => Results.Ok(await db.Cursors.AsNoTracking().ToListAsync(ct)));
        v1.MapGet("/patients/{patientRef}/summary", async (string patientRef, OpenmrsIntegrationDb db, TimeProvider clock, CancellationToken ct) =>
            await db.Patients.AsNoTracking().SingleOrDefaultAsync(p => p.PatientRef == patientRef, ct) is { } p ? Results.Ok(View(p, clock.GetUtcNow().Year)) : Results.NotFound());
        v1.MapGet("/patients/{patientRef}/observations", async (string patientRef, OpenmrsIntegrationDb db, CancellationToken ct) =>
            Results.Ok(await db.Observations.AsNoTracking().Where(o => o.PatientRef == patientRef).OrderByDescending(o => o.EffectiveAt).Take(50).ToListAsync(ct)));
        v1.MapGet("/patients/{patientRef}/referrals", async (string patientRef, OpenmrsIntegrationDb db, CancellationToken ct) =>
            Results.Ok(await db.Referrals.AsNoTracking().Where(r => r.PatientRef == patientRef).OrderByDescending(r => r.At).ToListAsync(ct)));
        return v1;
    }

    /// <summary>Age as a ten-year band, never a birth date: enough for rules and summaries, not enough to identify.</summary>
    public static PatientSummaryView View(PatientSummary p, int thisYear) =>
        new(p.PatientRef, p.Sex, p.BirthYear is { } y ? $"{(thisYear - y) / 10 * 10}-{(thisYear - y) / 10 * 10 + 9}" : null, p.Deceased, p.CommunityRef is not null, p.LastEncounterAt);
}
