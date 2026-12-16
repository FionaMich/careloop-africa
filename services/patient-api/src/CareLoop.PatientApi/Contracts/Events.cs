using CareLoop.Platform.Messaging;

namespace CareLoop.PatientApi.Contracts;

// Consumed.
public sealed record LoopOpened(Guid LoopId, string? PatientRef, string Type, int Severity, string OwnerRole, string ReasonCode, DateTimeOffset FirstContactDueAt) : IntegrationEvent
{
    public override int Version => 1;
    public override string PartitionKey => PatientRef ?? LoopId.ToString();
}

public sealed record LoopClosed(Guid LoopId, string PatientRef, string Type, string Reason, string? EvidenceRef) : IntegrationEvent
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

// Published. Loops consumes both.
public sealed record PatientReadingRecorded(string PatientRef, string ReadingRef, string Code, decimal? Value, int? Systolic, int? Diastolic, DateTimeOffset At) : IntegrationEvent
{
    public override int Version => 1;
    public override string PartitionKey => PatientRef;
}

public sealed record PatientRescheduleRequested(string PatientRef, Guid? LoopId, string VisitRef, DateOnly Day) : IntegrationEvent
{
    public override int Version => 1;
    public override string PartitionKey => PatientRef;
}
