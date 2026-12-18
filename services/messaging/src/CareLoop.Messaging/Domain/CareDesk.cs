namespace CareLoop.Messaging.Domain;

/// <summary>
/// The care desk: what a clinic does with Africa's Talking beyond reminders. Campaigns to patients who opted in, airtime
/// or data as thanks for a closed loop, call-backs and an SMS chat with the desk. Every write that reaches a patient's
/// phone or spends money waits for a second person with a one-time code (<see cref="ApprovalCode"/>).
/// </summary>
public enum CampaignStatus { Draft, Sent, Rejected }

public sealed class Campaign
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    /// <summary>Only templates whose key starts with "campaign-": the wording was approved with the pack, not typed here.</summary>
    public required string TemplateKey { get; init; }
    /// <summary>The one value staff fill in, such as "Sat 9 Jan". It still passes the deny list with the rendered text.</summary>
    public required string Day { get; init; }
    public required string CreatedBy { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public CampaignStatus Status { get; set; }
    public string? DecidedBy { get; set; }
    public DateTimeOffset? DecidedAt { get; set; }
    public int Sent { get; set; }
    public int Refused { get; set; }
}

public enum RewardKind { Airtime, Data }

public enum RewardStatus { Proposed, Sent, Delivered, Failed, Rejected }

/// <summary>Thanks for a loop closed with evidence. One per loop and kind, so a replayed event or a double click pays once.</summary>
public sealed class Reward
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required Guid LoopId { get; init; }
    public required string PatientRef { get; init; }
    public required RewardKind Kind { get; init; }
    /// <summary>Airtime in the market's currency; data in megabytes.</summary>
    public required decimal Amount { get; init; }
    public required string Unit { get; init; }
    public required string ProposedBy { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public RewardStatus Status { get; set; }
    public string? DecidedBy { get; set; }
    public DateTimeOffset? DecidedAt { get; set; }
    /// <summary>Africa's Talking requestId (airtime) or transactionId (data); status callbacks arrive by it.</summary>
    public string? ProviderRequestId { get; set; }
    public string? ProviderStatus { get; set; }
}

public enum CallStatus { Waiting, Ringing, Connected, Missed, Done }

/// <summary>A patient asked to be called back (USSD or SMS choice 3). The desk calls through Africa's Talking voice, or the simulator in the demo.</summary>
public sealed class CareCall
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required string PatientRef { get; init; }
    public Guid? LoopId { get; init; }
    public required string Channel { get; init; }
    public DateTimeOffset RequestedAt { get; init; }
    public CallStatus Status { get; set; }
    public string? HandledBy { get; set; }
    public DateTimeOffset? CalledAt { get; set; }
    public string? ProviderSessionId { get; set; }
    public int? DurationSeconds { get; set; }
}

public enum ChatDirection { In, Out }

/// <summary>Free text by SMS between a patient and the desk. Stored encrypted: a patient may write anything, including a diagnosis.</summary>
public sealed class ChatMessage
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required string PatientRef { get; init; }
    public required ChatDirection Direction { get; init; }
    public required string TextEncrypted { get; init; }
    public string? By { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}

/// <summary>
/// A six-digit code sent by SMS to the approver's registered phone: Africa's Talking's verification use case applied to
/// staff. Stored as a keyed hash, valid five minutes, five tries, one use, bound to one purpose such as "reward:{id}".
/// </summary>
public sealed class ApprovalCode
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required string Purpose { get; init; }
    public required string CodeHash { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset ExpiresAt { get; init; }
    public int Attempts { get; set; }
    public DateTimeOffset? UsedAt { get; set; }
}
