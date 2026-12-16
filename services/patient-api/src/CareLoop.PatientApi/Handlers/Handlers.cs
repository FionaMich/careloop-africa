using CareLoop.PatientApi.Contracts;
using CareLoop.PatientApi.Domain;
using CareLoop.PatientApi.Infrastructure;
using CareLoop.Platform.Messaging;
using Microsoft.EntityFrameworkCore;

namespace CareLoop.PatientApi.Handlers;

/// <summary>Keeps the patient's own copy of loops, visits and medicines, and queues a push with no content (EC-APP-10).</summary>
public static class PatientItems
{
    public static async Task UpsertAsync(PatientApiDb db, string patientRef, string kind, string @ref, string code, string? status, DateOnly? date, TimeProvider clock, CancellationToken ct)
    {
        var item = await db.Items.SingleOrDefaultAsync(i => i.PatientRef == patientRef && i.Kind == kind && i.Ref == @ref, ct);
        if (item is null) db.Items.Add(item = new PatientItem { PatientRef = patientRef, Kind = kind, Ref = @ref, Code = code });
        item.Status = status;
        item.Date = date;
        item.UpdatedAt = clock.GetUtcNow();
        foreach (var d in await db.Devices.Where(d => d.PatientRef == patientRef && d.Status == DeviceStatus.Active).ToListAsync(ct)) d.PushesPending++;
    }
}

public static class LoopOpenedHandler
{
    public static async Task Handle(LoopOpened m, PatientApiDb db, TimeProvider clock, CancellationToken ct)
    {
        if (m.PatientRef is null || !await db.TryClaimAsync(m, nameof(LoopOpenedHandler), ct)) return;
        await PatientItems.UpsertAsync(db, m.PatientRef, "loop", m.LoopId.ToString(), m.Type, "open", DateOnly.FromDateTime(m.FirstContactDueAt.UtcDateTime), clock, ct);
    }
}

public static class LoopClosedHandler
{
    public static async Task Handle(LoopClosed m, PatientApiDb db, TimeProvider clock, CancellationToken ct)
    {
        if (!await db.TryClaimAsync(m, nameof(LoopClosedHandler), ct)) return;
        await PatientItems.UpsertAsync(db, m.PatientRef, "loop", m.LoopId.ToString(), m.Type, "closed", null, clock, ct);
    }
}

public static class ReturnVisitScheduledHandler
{
    public static async Task Handle(ReturnVisitScheduled m, PatientApiDb db, TimeProvider clock, CancellationToken ct)
    {
        if (!await db.TryClaimAsync(m, nameof(ReturnVisitScheduledHandler), ct)) return;
        await PatientItems.UpsertAsync(db, m.PatientRef, "visit", m.SourceRef, "return-visit", "confirmed", m.Date, clock, ct);
    }
}

public static class MedicationRequestedHandler
{
    public static async Task Handle(MedicationRequested m, PatientApiDb db, TimeProvider clock, CancellationToken ct)
    {
        if (!await db.TryClaimAsync(m, nameof(MedicationRequestedHandler), ct)) return;
        await PatientItems.UpsertAsync(db, m.PatientRef, "medicine", m.RequestRef, "refill", "active", DateOnly.FromDateTime(m.SupplyEndsAt.UtcDateTime), clock, ct);
    }
}
