using System.Text.Json;
using System.Text.Json.Serialization;
using CareLoop.Community.Contracts;
using CareLoop.Community.Domain;
using CareLoop.Community.Infrastructure;
using CareLoop.Platform;
using Microsoft.EntityFrameworkCore;
using Wolverine.EntityFrameworkCore;

namespace CareLoop.Community.Api;

/// <summary>
/// A CHT referral report in the documented data_record shape (docs.communityhealthtoolkit.org, OpenMRS integration):
/// the form name, the reporting contact, the patient's community id and the form fields. Names in the fields are ignored
/// here; only ids, codes and the reading travel on.
/// </summary>
public sealed record ChtReport(
    [property: JsonPropertyName("_id")] string Id,
    [property: JsonPropertyName("form")] string Form,
    [property: JsonPropertyName("reported_date")] long ReportedDate,
    [property: JsonPropertyName("contact")] ChtContact Contact,
    [property: JsonPropertyName("patient_id")] string PatientId,
    [property: JsonPropertyName("fields")] JsonElement Fields);

public sealed record ChtContact([property: JsonPropertyName("_id")] string Id);

public sealed record CompleteTask(string Outcome, string? EvidenceRef);
public sealed record AssignRequest(string ChpRef);

public static class CommunityApi
{
    public static RouteGroupBuilder MapCommunityApi(this RouteGroupBuilder v1)
    {
        v1.MapPost("/cht/reports", Report);
        v1.MapGet("/cht/tasks", async (string chp, CommunityDb db, CancellationToken ct) =>
            Results.Ok(await db.Tasks.AsNoTracking().Where(t => t.ChpRef == chp && t.Status == Domain.TaskStatus.Open).OrderBy(t => t.DueOn).ThenBy(t => t.CreatedAt).ToListAsync(ct)));
        v1.MapGet("/patients/{patientRef}/tasks", async (string patientRef, CommunityDb db, CancellationToken ct) =>
            Results.Ok(await db.Tasks.AsNoTracking().Where(t => t.PatientRef == patientRef).OrderByDescending(t => t.CreatedAt).ToListAsync(ct)));
        v1.MapPost("/cht/tasks/{id:guid}/complete", Complete);
        v1.MapPut("/patients/{patientRef}/chp", async (string patientRef, AssignRequest r, CommunityDb db, CancellationToken ct) =>
        {
            var a = await db.Assignments.FindAsync([patientRef], ct);
            if (a is null) db.Assignments.Add(new Assignment { PatientRef = patientRef, ChpRef = r.ChpRef });
            else a.ChpRef = r.ChpRef;
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });
        return v1;
    }

    /// <summary>The CHT pushes a referral. The same report twice is one referral; the facility may not know the patient yet (EC-LOOP-08).</summary>
    private static async Task<IResult> Report(ChtReport report, IDbContextOutbox<CommunityDb> outbox, CancellationToken ct)
    {
        var db = outbox.DbContext;
        if (!string.Equals(report.Form, "referral", StringComparison.OrdinalIgnoreCase)) return Results.Accepted(value: new { ignored = report.Form });
        if (await db.Referrals.FindAsync([report.Id], ct) is not null) return Results.Ok(new { report.Id, duplicate = true });
        string? Field(string name) => report.Fields.TryGetProperty(name, out var v) ? v.ValueKind == JsonValueKind.Number ? v.GetRawText() : v.GetString() : null;
        var reason = Field("referral_reason") ?? "community-referral";
        var patientRef = Field("openmrs_patient_uuid");
        int? systolic = int.TryParse(Field("systolic"), out var s) ? s : null;
        int? diastolic = int.TryParse(Field("diastolic"), out var d) ? d : null;
        var at = DateTimeOffset.FromUnixTimeMilliseconds(report.ReportedDate);
        db.Referrals.Add(new Referral { ReferralRef = report.Id, PatientRef = patientRef, CommunityRef = report.PatientId, ChpRef = report.Contact.Id, ReasonCode = reason, ReportedAt = at });
        if (patientRef is not null && await db.Assignments.FindAsync([patientRef], ct) is null)
        {
            db.Assignments.Add(new Assignment { PatientRef = patientRef, ChpRef = report.Contact.Id });
        }

        await outbox.PublishAsync(new CommunityReferralReceived(report.Id, patientRef, report.PatientId, reason, systolic, diastolic, at, report.Contact.Id));
        await outbox.SaveChangesAndFlushMessagesAsync(ct);
        return Results.Created($"/v1/cht/reports/{report.Id}", new { report.Id });
    }

    /// <summary>The worker closes the task with what they found. Seen and Transferred need evidence (EC-LOOP-03).</summary>
    private static async Task<IResult> Complete(Guid id, CompleteTask r, IDbContextOutbox<CommunityDb> outbox, TimeProvider clock, CancellationToken ct)
    {
        var db = outbox.DbContext;
        var task = await db.Tasks.SingleOrDefaultAsync(t => t.Id == id, ct) ?? throw new DomainRuleViolation("task-not-found", "No such task.");
        if (task.Status != Domain.TaskStatus.Open) throw new DomainRuleViolation("task-closed", "This task is already closed.");
        if (r.Outcome is "Seen" or "Transferred" && string.IsNullOrWhiteSpace(r.EvidenceRef)) throw new DomainRuleViolation("evidence-required", $"{r.Outcome} needs the record that proves it.");
        task.Status = Domain.TaskStatus.Completed;
        task.Outcome = r.Outcome;
        task.EvidenceRef = r.EvidenceRef;
        task.CompletedAt = clock.GetUtcNow();
        await outbox.PublishAsync(new CommunityTaskCompleted(task.Id.ToString(), task.LoopId, $"task:{task.Id}", task.PatientRef, r.Outcome, r.EvidenceRef, task.CompletedAt.Value));
        await outbox.SaveChangesAndFlushMessagesAsync(ct);
        return Results.Ok(task);
    }
}
