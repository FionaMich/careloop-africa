using CareLoop.Platform;

namespace CareLoop.Loops.Domain;

public enum LoopType { AbnormalBp, RedFlagBp, AbnormalGlucose, HighViralLoad, MissedVisit, MissedRefill, Referral, DataError, RedFlagGlucose }

/// <summary>Pending: a community referral for a patient the facility has not registered yet (EC-LOOP-08).</summary>
public enum LoopStatus { Pending, Open, Contacted, Scheduled, Escalated, Closed }

public enum OwnerRole { Nurse, Clinician, Community }

/// <summary>OutsideWindow: the reading was already too old to act on when it was first read (issue #23).</summary>
public enum CloseReason { Seen, Transferred, Died, DataErrorResolved, Declined, Duplicate, OutsideWindow }

/// <summary>1 is an emergency, 4 is routine. The worklist sorts by it, then by the next deadline.</summary>
public static class Severity
{
    public static int Of(LoopType type) => type switch
    {
        LoopType.RedFlagBp or LoopType.RedFlagGlucose => 1,
        LoopType.HighViralLoad or LoopType.AbnormalBp or LoopType.AbnormalGlucose or LoopType.Referral => 2,
        LoopType.MissedVisit or LoopType.MissedRefill => 3,
        _ => 4,
    };
}

public sealed record LoopStep(DateTimeOffset At, string What, string By);

/// <summary>
/// One thing that was opened about a patient and must be closed with evidence. Every change bumps <see cref="Version"/>
/// and appends a step, so the chart panel and the app can show the trail. Only ids and codes live here: no names,
/// no phone numbers, no free text about the patient.
/// </summary>
public sealed class Loop
{
    private readonly List<LoopStep> steps = [];

    private Loop() { }

    public Guid Id { get; private set; }
    public string? PatientRef { get; private set; }
    public string? CommunityRef { get; private set; }
    public LoopType Type { get; private set; }
    public int SeverityRank { get; private set; }
    public string ReasonCode { get; private set; } = "";
    public string TriggerValue { get; private set; } = "";
    /// <summary>The OpenMRS or CHT record that opened the loop. Unique with the patient and type: the same result twice is one loop (EC-LOOP-01).</summary>
    public string SourceRef { get; private set; } = "";
    public LoopStatus Status { get; private set; }
    public OwnerRole OwnerRole { get; private set; }
    public DateTimeOffset OpenedAt { get; private set; }
    public DateTimeOffset FirstContactDueAt { get; private set; }
    public DateTimeOffset EscalateAt { get; private set; }
    public DateTimeOffset CloseByAt { get; private set; }
    public DateTimeOffset? ClosedAt { get; private set; }
    public CloseReason? CloseReason { get; private set; }
    public string? EvidenceRef { get; private set; }
    public DateOnly? ChosenDay { get; private set; }
    public int Version { get; private set; }
    public string Market { get; private set; } = "";
    public IReadOnlyList<LoopStep> Steps => steps;

    public static Loop Open(string? patientRef, string? communityRef, LoopType type, string reasonCode, string triggerValue, string sourceRef, OwnerRole firstOwner, DateTimeOffset openedAt, TimeSpan firstContact, TimeSpan escalate, TimeSpan closeBy, string market, DateTimeOffset now)
    {
        if (patientRef is null && communityRef is null)
        {
            throw new DomainRuleViolation("loop-needs-a-patient", "A loop needs a patient reference or a community reference.");
        }

        var loop = new Loop
        {
            Id = Guid.CreateVersion7(),
            PatientRef = patientRef,
            CommunityRef = communityRef,
            Type = type,
            SeverityRank = Severity.Of(type),
            ReasonCode = reasonCode,
            TriggerValue = triggerValue,
            SourceRef = sourceRef,
            Status = patientRef is null ? LoopStatus.Pending : LoopStatus.Open,
            OwnerRole = firstOwner,
            // Timers run from the time the record was made in OpenMRS, not from when we noticed it (EC-OPS-01, EC-OPS-04).
            OpenedAt = openedAt,
            FirstContactDueAt = openedAt + firstContact,
            EscalateAt = openedAt + escalate,
            CloseByAt = openedAt + closeBy,
            Market = market,
            Version = 1,
        };
        loop.steps.Add(new LoopStep(now, patientRef is null ? "Opened, waiting for the patient to be registered" : "Opened", "rules"));
        LoopMetrics.RecordOpened(loop);
        return loop;
    }

    /// <summary>Stale on catch-up: a reminder for a loop already past its close-by date would be noise, so it goes straight to a person (EC-OPS-01).</summary>
    public bool ContactWouldBeStale(DateTimeOffset now) => now > CloseByAt;

    /// <summary>A further reading of the same type is a step on the open loop, not a new loop; the clock stays (issue #23). Idempotent per source.</summary>
    public void JoinReading(string sourceRef, string triggerValue, DateTimeOffset recordedAt, DateTimeOffset now)
    {
        RequireOpen();
        if (steps.Any(s => s.What.EndsWith($"({sourceRef})", StringComparison.Ordinal))) return;
        Bump(now, $"Another reading: {triggerValue} on {recordedAt:yyyy-MM-dd} ({sourceRef})", "rules");
    }

    public void MatchPatient(string patientRef, DateTimeOffset now)
    {
        if (Status != LoopStatus.Pending) return;
        PatientRef = patientRef;
        Status = LoopStatus.Open;
        Bump(now, "Patient registered at the facility; loop is open", "openmrs");
    }

    public void MarkContacted(string channel, DateTimeOffset now)
    {
        RequireOpen();
        if (Status == LoopStatus.Open)
        {
            Status = LoopStatus.Contacted;
            LoopMetrics.RecordFirstContact(this, now);
        }

        Bump(now, $"Contact sent by {channel}", "messaging");
    }

    public void RecordContactFailed(string reason, DateTimeOffset now)
    {
        RequireOpen();
        Bump(now, $"Contact not possible: {reason}", "messaging");
    }

    public void Schedule(DateOnly day, DateTimeOffset now, string by)
    {
        RequireOpen();
        ChosenDay = day;
        Status = LoopStatus.Scheduled;
        Bump(now, $"Patient chose {day:yyyy-MM-dd}; the clinic must confirm", by);
    }

    public void CallRequested(DateTimeOffset now)
    {
        RequireOpen();
        if (Status == LoopStatus.Open) Status = LoopStatus.Contacted;
        Bump(now, "Patient asked to be called", "messaging");
    }

    public bool ShouldEscalate(DateTimeOffset now) => Status is LoopStatus.Open or LoopStatus.Contacted && now >= EscalateAt;

    public void Escalate(OwnerRole to, TimeSpan nextWindow, DateTimeOffset now, string why)
    {
        RequireOpen();
        var from = OwnerRole;
        OwnerRole = to;
        Status = LoopStatus.Escalated;
        EscalateAt = now + nextWindow;
        LoopMetrics.RecordEscalated(this, to);
        Bump(now, $"Escalated from {from} to {to}: {why}", "timer");
    }

    public void HandToCommunity(DateTimeOffset now, string why)
    {
        RequireOpen();
        if (OwnerRole == OwnerRole.Community) { Bump(now, why, "messaging"); return; }
        OwnerRole = OwnerRole.Community;
        Status = LoopStatus.Escalated;
        Bump(now, $"Handed to the community health worker: {why}", "messaging");
    }

    public void Close(CloseReason reason, string? evidenceRef, DateTimeOffset now, string by)
    {
        if (Status == LoopStatus.Closed)
        {
            return;
        }

        if (reason is Domain.CloseReason.Seen or Domain.CloseReason.Transferred && string.IsNullOrWhiteSpace(evidenceRef))
        {
            throw new DomainRuleViolation("evidence-required", $"Closing as {reason} needs the record that proves it.");
        }

        Status = LoopStatus.Closed;
        CloseReason = reason;
        EvidenceRef = evidenceRef;
        ClosedAt = now;
        LoopMetrics.RecordClosed(this, reason);
        Bump(now, $"Closed: {reason}" + (evidenceRef is null ? "" : $" (evidence {evidenceRef})"), by);
    }

    /// <summary>An encounter after the loop opened is evidence the patient was seen, for every type but a data error (EC-LOOP-09).</summary>
    public bool EncounterCloses(DateTimeOffset encounterAt) =>
        Status != LoopStatus.Closed && Status != LoopStatus.Pending && Type != LoopType.DataError && encounterAt >= OpenedAt;

    private void RequireOpen()
    {
        if (Status == LoopStatus.Closed)
        {
            throw new DomainRuleViolation("loop-closed", "This loop is already closed.");
        }
    }

    private void Bump(DateTimeOffset now, string what, string by)
    {
        Version++;
        steps.Add(new LoopStep(now, what, by));
    }
}

/// <summary>A date the patient was expected: a return visit or a refill. The clock opens a loop when it passes unmet.</summary>
public sealed class Expectation
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required string PatientRef { get; init; }
    public required LoopType Kind { get; init; }
    public required string SourceRef { get; init; }
    public required DateTimeOffset DueAt { get; init; }
    public DateTimeOffset? SatisfiedAt { get; set; }
    public bool LoopOpened { get; set; }
}

/// <summary>A closure that arrived before its loop (EC-LOOP-02). Applied the moment the loop appears.</summary>
public sealed class PendingClosure
{
    public required string SourceRef { get; init; }
    public required CloseReason Reason { get; init; }
    public string? EvidenceRef { get; init; }
    public required DateTimeOffset At { get; init; }
}

/// <summary>Clinician-editable thresholds, seeded from the market pack and overridable through the API.</summary>
public sealed class Rule
{
    public required string Key { get; init; }
    public required decimal Value { get; set; }
    public required string Source { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
