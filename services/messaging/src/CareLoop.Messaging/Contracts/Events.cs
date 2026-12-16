using CareLoop.Platform.Messaging;

namespace CareLoop.Messaging.Contracts;

// Consumed (tolerant-reader copies).
public sealed record ContactRequested(Guid LoopId, string PatientRef, string TemplateKey, Dictionary<string, string> Args) : IntegrationEvent
{
    public override int Version => 1;
    public override string PartitionKey => PatientRef;
}

public sealed record LoopClosed(Guid LoopId, string PatientRef, string Type, string Reason, string? EvidenceRef) : IntegrationEvent
{
    public override int Version => 1;
    public override string PartitionKey => PatientRef;
}

public sealed record PatientDeceased(string PatientRef, DateTimeOffset At) : IntegrationEvent
{
    public override int Version => 1;
    public override string PartitionKey => PatientRef;
}

// Published.
public sealed record ContactAttempted(Guid LoopId, string PatientRef, string Outcome, string Channel) : IntegrationEvent
{
    public override int Version => 1;
    public override string PartitionKey => PatientRef;
}

public sealed record PatientReplied(Guid LoopId, string PatientRef, string Choice, DateOnly? Day, string Channel) : IntegrationEvent
{
    public override int Version => 1;
    public override string PartitionKey => PatientRef;
}

public sealed record PatientOptedOut(string PatientRef, string Channel) : IntegrationEvent
{
    public override int Version => 1;
    public override string PartitionKey => PatientRef;
}
