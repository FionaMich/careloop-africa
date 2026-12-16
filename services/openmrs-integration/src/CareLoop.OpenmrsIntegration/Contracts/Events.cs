using CareLoop.Platform.Messaging;

namespace CareLoop.OpenmrsIntegration.Contracts;

// What this service publishes about OpenMRS records: references, codes and values only. Names stay in OpenMRS.

public sealed record ObservationRecorded(string PatientRef, string ObservationRef, string Code, decimal? Value, string? Unit, int? Systolic, int? Diastolic, DateTimeOffset EffectiveAt, string Source) : IntegrationEvent
{
    public override int Version => 1;
    public override string PartitionKey => PatientRef;
}

public sealed record EncounterRecorded(string PatientRef, string EncounterRef, string EncounterType, DateTimeOffset At) : IntegrationEvent
{
    public override int Version => 1;
    public override string PartitionKey => PatientRef;
}

public sealed record ReferralRecorded(string PatientRef, string ReferralRef, string ReasonCode, DateTimeOffset At) : IntegrationEvent
{
    public override int Version => 1;
    public override string PartitionKey => PatientRef;
}

public sealed record ReturnVisitScheduled(string PatientRef, string SourceRef, DateOnly Date) : IntegrationEvent
{
    public override int Version => 1;
    public override string PartitionKey => PatientRef;
}

public sealed record MedicationRequested(string PatientRef, string RequestRef, DateTimeOffset SupplyEndsAt) : IntegrationEvent
{
    public override int Version => 1;
    public override string PartitionKey => PatientRef;
}

public sealed record PatientDeceased(string PatientRef, DateTimeOffset At) : IntegrationEvent
{
    public override int Version => 1;
    public override string PartitionKey => PatientRef;
}

public sealed record PatientRegistered(string PatientRef, string? CommunityRef) : IntegrationEvent
{
    public override int Version => 1;
    public override string PartitionKey => PatientRef;
}
