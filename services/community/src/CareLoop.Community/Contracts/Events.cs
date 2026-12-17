using CareLoop.Platform.Messaging;
using Wolverine.Attributes;

namespace CareLoop.Community.Contracts;

// Consumed.
[MessageIdentity("CommunityTaskRequested")]
public sealed record CommunityTaskRequested(Guid LoopId, string PatientRef, string Type, string ReasonCode, string Why) : IntegrationEvent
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

// Published.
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
