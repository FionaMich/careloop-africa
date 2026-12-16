namespace CareLoop.Community.Domain;

public enum TaskStatus { Open, Completed, Cancelled }

/// <summary>A follow-up for a community health worker, in the shape the CHT pulls: who to see, why (a code), by when.</summary>
public sealed class FollowUpTask
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required Guid LoopId { get; init; }
    public required string PatientRef { get; init; }
    public required string ChpRef { get; set; }
    public required string LoopType { get; init; }
    public required string ReasonCode { get; init; }
    public required string Why { get; init; }
    public required TaskStatus Status { get; set; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateOnly DueOn { get; init; }
    public string? Outcome { get; set; }
    public string? EvidenceRef { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
}

/// <summary>A referral the CHT pushed, kept so a duplicate push is one referral.</summary>
public sealed class Referral
{
    public required string ReferralRef { get; init; }
    public string? PatientRef { get; init; }
    public required string CommunityRef { get; init; }
    public required string ChpRef { get; init; }
    public required string ReasonCode { get; init; }
    public DateTimeOffset ReportedAt { get; init; }
}

/// <summary>Which community worker looks after which patient. Seeded by the facility; the CHT holds the real roster.</summary>
public sealed class Assignment
{
    public required string PatientRef { get; init; }
    public required string ChpRef { get; set; }
}
