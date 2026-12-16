using CareLoop.Loops.Contracts;
using CareLoop.Loops.Domain;
using CareLoop.Loops.Infrastructure;
using CareLoop.Platform.Messaging;
using Microsoft.EntityFrameworkCore;
using Wolverine;

namespace CareLoop.Loops.Handlers;

// Every handler claims the event first (the inbox) and runs inside Wolverine's EF transaction, so the claim,
// the loop changes and the outgoing events commit together or not at all.

public static class ObservationRecordedHandler
{
    public static async Task<OutgoingMessages> Handle(ObservationRecorded m, LoopsDb db, LoopCommands commands, CancellationToken ct)
    {
        var outgoing = new OutgoingMessages();
        if (!await db.TryClaimAsync(m, nameof(ObservationRecordedHandler), ct)) return outgoing;
        var rules = await commands.RulesAsync(ct);
        if (rules.Evaluate(new Measurement(m.Code, m.Value, m.Systolic, m.Diastolic)) is { } candidate)
        {
            var (_, events) = await commands.OpenAsync(m.PatientRef, null, candidate, $"obs:{m.ObservationRef}", m.EffectiveAt, ct);
            outgoing.AddRange(events);
        }

        return outgoing;
    }
}

public static class PatientReadingRecordedHandler
{
    /// <summary>A reading from the patient's own app follows the same rules; a red flag opens a loop at once (EC-APP-07).</summary>
    public static async Task<OutgoingMessages> Handle(PatientReadingRecorded m, LoopsDb db, LoopCommands commands, CancellationToken ct)
    {
        var outgoing = new OutgoingMessages();
        if (!await db.TryClaimAsync(m, nameof(PatientReadingRecordedHandler), ct)) return outgoing;
        var rules = await commands.RulesAsync(ct);
        if (rules.Evaluate(new Measurement(m.Code, m.Value, m.Systolic, m.Diastolic)) is { } candidate)
        {
            var (_, events) = await commands.OpenAsync(m.PatientRef, null, candidate, $"app:{m.ReadingRef}", m.At, ct);
            outgoing.AddRange(events);
        }

        return outgoing;
    }
}

public static class ReferralRecordedHandler
{
    public static async Task<OutgoingMessages> Handle(ReferralRecorded m, LoopsDb db, LoopCommands commands, CancellationToken ct)
    {
        var outgoing = new OutgoingMessages();
        if (!await db.TryClaimAsync(m, nameof(ReferralRecordedHandler), ct)) return outgoing;
        var (_, events) = await commands.OpenAsync(m.PatientRef, null, new Candidate(LoopType.Referral, m.ReasonCode, "referral"), $"ref:{m.ReferralRef}", m.At, ct);
        outgoing.AddRange(events);
        return outgoing;
    }
}

public static class CommunityReferralReceivedHandler
{
    /// <summary>A CHP referral before the facility knows the patient waits as Pending and is matched on registration (EC-LOOP-08).</summary>
    public static async Task<OutgoingMessages> Handle(CommunityReferralReceived m, LoopsDb db, LoopCommands commands, CancellationToken ct)
    {
        var outgoing = new OutgoingMessages();
        if (!await db.TryClaimAsync(m, nameof(CommunityReferralReceivedHandler), ct)) return outgoing;
        var rules = await commands.RulesAsync(ct);
        var candidate = m.Systolic is not null
            ? rules.Evaluate(new Measurement(LoopRules.BloodPressurePanelCode, null, m.Systolic, m.Diastolic)) ?? new Candidate(LoopType.Referral, m.ReasonCode, $"{m.Systolic}/{m.Diastolic}")
            : new Candidate(LoopType.Referral, m.ReasonCode, "community-referral");
        var (_, events) = await commands.OpenAsync(m.PatientRef, m.CommunityRef, candidate, $"cht:{m.ReferralRef}", m.At, ct);
        outgoing.AddRange(events);
        return outgoing;
    }
}

public static class PatientRegisteredHandler
{
    public static async Task<OutgoingMessages> Handle(PatientRegistered m, LoopsDb db, LoopCommands commands, TimeProvider clock, CancellationToken ct)
    {
        var outgoing = new OutgoingMessages();
        if (!await db.TryClaimAsync(m, nameof(PatientRegisteredHandler), ct) || m.CommunityRef is null) return outgoing;
        var now = clock.GetUtcNow();
        foreach (var loop in await db.Loops.Where(l => l.CommunityRef == m.CommunityRef && l.Status == LoopStatus.Pending).ToListAsync(ct))
        {
            loop.MatchPatient(m.PatientRef, now);
            outgoing.AddRange(commands.FirstContact(loop, now));
        }

        return outgoing;
    }
}

public static class EncounterRecordedHandler
{
    /// <summary>The patient was seen: every open loop closes with the encounter as evidence (EC-LOOP-09).</summary>
    public static async Task<OutgoingMessages> Handle(EncounterRecorded m, LoopsDb db, LoopCommands commands, CancellationToken ct)
    {
        var outgoing = new OutgoingMessages();
        if (!await db.TryClaimAsync(m, nameof(EncounterRecordedHandler), ct)) return outgoing;
        foreach (var x in await db.Expectations.Where(x => x.PatientRef == m.PatientRef && x.SatisfiedAt == null && x.DueAt <= m.At.AddDays(1)).ToListAsync(ct))
        {
            x.SatisfiedAt = m.At;
        }

        outgoing.AddRange(await commands.CloseAllAsync(m.PatientRef, CloseReason.Seen, $"enc:{m.EncounterRef}", l => l.EncounterCloses(m.At), "openmrs", ct));
        return outgoing;
    }
}

public static class PatientDeceasedHandler
{
    /// <summary>Every loop closes and every message stops at once (EC-LOOP-04). Messaging consumes the same event.</summary>
    public static async Task<OutgoingMessages> Handle(PatientDeceased m, LoopsDb db, LoopCommands commands, CancellationToken ct)
    {
        var outgoing = new OutgoingMessages();
        if (!await db.TryClaimAsync(m, nameof(PatientDeceasedHandler), ct)) return outgoing;
        outgoing.AddRange(await commands.CloseAllAsync(m.PatientRef, CloseReason.Died, null, _ => true, "openmrs", ct));
        return outgoing;
    }
}

public static class ReturnVisitScheduledHandler
{
    public static async Task Handle(ReturnVisitScheduled m, LoopsDb db, CancellationToken ct)
    {
        if (!await db.TryClaimAsync(m, nameof(ReturnVisitScheduledHandler), ct)) return;
        if (await db.Expectations.AnyAsync(x => x.SourceRef == m.SourceRef && x.Kind == LoopType.MissedVisit, ct)) return;
        db.Expectations.Add(new Expectation { PatientRef = m.PatientRef, Kind = LoopType.MissedVisit, SourceRef = m.SourceRef, DueAt = m.Date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc) });
    }
}

public static class MedicationRequestedHandler
{
    public static async Task Handle(MedicationRequested m, LoopsDb db, CancellationToken ct)
    {
        if (!await db.TryClaimAsync(m, nameof(MedicationRequestedHandler), ct)) return;
        if (await db.Expectations.AnyAsync(x => x.SourceRef == m.RequestRef && x.Kind == LoopType.MissedRefill, ct)) return;
        db.Expectations.Add(new Expectation { PatientRef = m.PatientRef, Kind = LoopType.MissedRefill, SourceRef = m.RequestRef, DueAt = m.SupplyEndsAt });
    }
}

public static class CommunityTaskCompletedHandler
{
    /// <summary>Closure from the community, with evidence. If it arrives before the loop, it waits for it (EC-LOOP-02).</summary>
    public static async Task<OutgoingMessages> Handle(CommunityTaskCompleted m, LoopsDb db, TimeProvider clock, CancellationToken ct)
    {
        var outgoing = new OutgoingMessages();
        if (!await db.TryClaimAsync(m, nameof(CommunityTaskCompletedHandler), ct)) return outgoing;
        var reason = m.Outcome switch
        {
            "Seen" => CloseReason.Seen,
            "Transferred" => CloseReason.Transferred,
            "Died" => CloseReason.Died,
            "Declined" => CloseReason.Declined,
            _ => (CloseReason?)null,
        };
        if (reason is null) return outgoing;
        var loop = m.LoopId is { } id
            ? await db.Loops.SingleOrDefaultAsync(l => l.Id == id, ct)
            : await db.Loops.Where(l => l.SourceRef == m.SourceRef).OrderByDescending(l => l.OpenedAt).FirstOrDefaultAsync(ct);
        if (loop is null)
        {
            if (await db.PendingClosures.FindAsync([m.SourceRef], ct) is null)
            {
                db.PendingClosures.Add(new PendingClosure { SourceRef = m.SourceRef, Reason = reason.Value, EvidenceRef = m.EvidenceRef, At = m.At });
            }

            return outgoing;
        }

        loop.Close(reason.Value, m.EvidenceRef ?? $"task:{m.TaskRef}", clock.GetUtcNow(), "community");
        outgoing.Add(new LoopClosed(loop.Id, loop.PatientRef ?? m.PatientRef, loop.Type.ToString(), reason.ToString()!, loop.EvidenceRef));
        return outgoing;
    }
}

public static class PatientRepliedHandler
{
    public static async Task Handle(PatientReplied m, LoopsDb db, TimeProvider clock, CancellationToken ct)
    {
        if (!await db.TryClaimAsync(m, nameof(PatientRepliedHandler), ct)) return;
        var loop = await db.Loops.SingleOrDefaultAsync(l => l.Id == m.LoopId && l.PatientRef == m.PatientRef, ct);
        if (loop is null || loop.Status == LoopStatus.Closed) return;
        var now = clock.GetUtcNow();
        switch (m.Choice)
        {
            case "ChoseDay" when m.Day is { } day: loop.Schedule(day, now, m.Channel); break;
            case "CallMeBack": loop.CallRequested(now); break;
            case "CannotMakeIt": loop.RecordContactFailed("patient cannot make the day offered", now); break;
        }
    }
}

public static class PatientRescheduleRequestedHandler
{
    public static async Task Handle(PatientRescheduleRequested m, LoopsDb db, TimeProvider clock, CancellationToken ct)
    {
        if (!await db.TryClaimAsync(m, nameof(PatientRescheduleRequestedHandler), ct)) return;
        var loop = m.LoopId is { } id
            ? await db.Loops.SingleOrDefaultAsync(l => l.Id == id && l.PatientRef == m.PatientRef, ct)
            : await db.Loops.Where(l => l.PatientRef == m.PatientRef && l.Status != LoopStatus.Closed).OrderBy(l => l.SeverityRank).FirstOrDefaultAsync(ct);
        if (loop is null || loop.Status == LoopStatus.Closed) return;
        loop.Schedule(m.Day, clock.GetUtcNow(), "app");
    }
}

public static class ContactAttemptedHandler
{
    /// <summary>No consent, opted out, undeliverable twice or disclosure not recorded: the loop goes to a person, never to another message (EC-MSG-02, EC-MSG-03, EC-MSG-06).</summary>
    public static async Task<OutgoingMessages> Handle(ContactAttempted m, LoopsDb db, TimeProvider clock, CancellationToken ct)
    {
        var outgoing = new OutgoingMessages();
        if (!await db.TryClaimAsync(m, nameof(ContactAttemptedHandler), ct)) return outgoing;
        var loop = await db.Loops.SingleOrDefaultAsync(l => l.Id == m.LoopId, ct);
        if (loop is null || loop.Status == LoopStatus.Closed) return outgoing;
        var now = clock.GetUtcNow();
        if (m.Outcome is "Sent" or "Delivered")
        {
            loop.MarkContacted(m.Channel, now);
            return outgoing;
        }

        loop.RecordContactFailed(m.Outcome, now);
        loop.HandToCommunity(now, m.Outcome);
        outgoing.Add(new CommunityTaskRequested(loop.Id, loop.PatientRef!, loop.Type.ToString(), loop.ReasonCode, m.Outcome));
        return outgoing;
    }
}
