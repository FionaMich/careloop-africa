using CareLoop.Platform.Messaging;
using Wolverine.Attributes;

namespace CareLoop.OpenmrsIntegration.Contracts;

// What this service publishes about OpenMRS records: references, codes and values only. Names stay in OpenMRS.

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
