using CareLoop.Platform.Messaging;
using Wolverine.Attributes;

namespace CareLoop.Loops.Contracts;

// Tolerant-reader copies of the events this service consumes. Ids, codes and values only: never names or phone numbers.

[MessageIdentity("ObservationRecorded")]
public sealed record ObservationRecorded(string PatientRef, string ObservationRef, string Code, decimal? Value, string? Unit, int? Systolic, int? Diastolic, DateTimeOffset EffectiveAt, string Source) : IntegrationEvent
{
    public override int Version => 1;
    public override string PartitionKey => PatientRef;
}

[MessageIdentity("EncounterRecorded")]
public sealed record EncounterRecorded(string PatientRef, string EncounterRef, string EncounterType, DateTimeOffset At) : IntegrationEvent
{
    public override int Version => 1;
    public override string PartitionKey => PatientRef;
}

[MessageIdentity("ReferralRecorded")]
public sealed record ReferralRecorded(string PatientRef, string ReferralRef, string ReasonCode, DateTimeOffset At) : IntegrationEvent
{
    public override int Version => 1;
    public override string PartitionKey => PatientRef;
}

[MessageIdentity("ReturnVisitScheduled")]
public sealed record ReturnVisitScheduled(string PatientRef, string SourceRef, DateOnly Date) : IntegrationEvent
{
    public override int Version => 1;
    public override string PartitionKey => PatientRef;
}

[MessageIdentity("MedicationRequested")]
public sealed record MedicationRequested(string PatientRef, string RequestRef, DateTimeOffset SupplyEndsAt) : IntegrationEvent
{
    public override int Version => 1;
    public override string PartitionKey => PatientRef;
}

[MessageIdentity("PatientDeceased")]
public sealed record PatientDeceased(string PatientRef, DateTimeOffset At) : IntegrationEvent
{
    public override int Version => 1;
    public override string PartitionKey => PatientRef;
}

[MessageIdentity("PatientRegistered")]
public sealed record PatientRegistered(string PatientRef, string? CommunityRef) : IntegrationEvent
{
    public override int Version => 1;
    public override string PartitionKey => PatientRef;
}

[MessageIdentity("CommunityReferralReceived")]
public sealed record CommunityReferralReceived(string ReferralRef, string? PatientRef, string CommunityRef, string ReasonCode, int? Systolic, int? Diastolic, DateTimeOffset At, string ChpRef) : IntegrationEvent
{
    public override int Version => 1;
    public override string PartitionKey => PatientRef ?? CommunityRef;
}

[MessageIdentity("CommunityTaskCompleted")]
public sealed record CommunityTaskCompleted(string TaskRef, Guid? LoopId, string SourceRef, string PatientRef, string Outcome, string? EvidenceRef, DateTimeOffset At) : IntegrationEvent
{
    public override int Version => 1;
    public override string PartitionKey => PatientRef;
}

[MessageIdentity("PatientReplied")]
public sealed record PatientReplied(Guid LoopId, string PatientRef, string Choice, DateOnly? Day, string Channel) : IntegrationEvent
{
    public override int Version => 1;
    public override string PartitionKey => PatientRef;
}

[MessageIdentity("ContactAttempted")]
public sealed record ContactAttempted(Guid LoopId, string PatientRef, string Outcome, string Channel) : IntegrationEvent
{
    public override int Version => 1;
    public override string PartitionKey => PatientRef;
}

[MessageIdentity("PatientReadingRecorded")]
public sealed record PatientReadingRecorded(string PatientRef, string ReadingRef, string Code, decimal? Value, int? Systolic, int? Diastolic, DateTimeOffset At) : IntegrationEvent
{
    public override int Version => 1;
    public override string PartitionKey => PatientRef;
}

[MessageIdentity("PatientRescheduleRequested")]
public sealed record PatientRescheduleRequested(string PatientRef, Guid? LoopId, string VisitRef, DateOnly Day) : IntegrationEvent
{
    public override int Version => 1;
    public override string PartitionKey => PatientRef;
}

// Events this service publishes.

[MessageIdentity("LoopOpened")]
public sealed record LoopOpened(Guid LoopId, string? PatientRef, string Type, int Severity, string OwnerRole, string ReasonCode, DateTimeOffset FirstContactDueAt) : IntegrationEvent
{
    public override int Version => 1;
    public override string PartitionKey => PatientRef ?? LoopId.ToString();
}

[MessageIdentity("LoopEscalated")]
public sealed record LoopEscalated(Guid LoopId, string PatientRef, string Type, string FromRole, string ToRole) : IntegrationEvent
{
    public override int Version => 1;
    public override string PartitionKey => PatientRef;
}

[MessageIdentity("LoopClosed")]
public sealed record LoopClosed(Guid LoopId, string PatientRef, string Type, string Reason, string? EvidenceRef) : IntegrationEvent
{
    public override int Version => 1;
    public override string PartitionKey => PatientRef;
}

/// <summary>Asks messaging to send an approved template. The template key is neutral by construction; messaging checks consent.</summary>
[MessageIdentity("ContactRequested")]
public sealed record ContactRequested(Guid LoopId, string PatientRef, string TemplateKey, Dictionary<string, string> Args) : IntegrationEvent
{
    public override int Version => 1;
    public override string PartitionKey => PatientRef;
}

/// <summary>Asks community for a follow-up task: a home visit or a phone call by the patient's community health worker.</summary>
[MessageIdentity("CommunityTaskRequested")]
public sealed record CommunityTaskRequested(Guid LoopId, string PatientRef, string Type, string ReasonCode, string Why) : IntegrationEvent
{
    public override int Version => 1;
    public override string PartitionKey => PatientRef;
}
