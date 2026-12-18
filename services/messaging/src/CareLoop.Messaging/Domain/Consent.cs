using System.Security.Cryptography;
using System.Text;

namespace CareLoop.Messaging.Domain;

public enum ConsentStatus { Given, Withdrawn, PendingNumberConfirmation }

/// <summary>
/// One row per patient: whether SMS is allowed, in which language, and whether disclosure to whoever holds the phone is
/// recorded. The number is stored encrypted; lookups use a keyed hash, so the plain number is never a column, a log
/// line or a URL (AGENTS.md section 6).
/// </summary>
public sealed class Consent
{
    public required string PatientRef { get; init; }
    public required string PhoneEncrypted { get; set; }
    public required string PhoneHash { get; set; }
    public required string Language { get; set; }
    public required ConsentStatus Status { get; set; }
    /// <summary>For an adolescent or anyone sharing a phone: the clinic recorded that the phone holder may see clinic messages (EC-MSG-06).</summary>
    public bool DisclosureRecorded { get; set; }
    public int? BirthYear { get; set; }
    /// <summary>A separate yes for clinic-wide campaigns (health days, late hours). Reminders about the patient's own care do not need it.</summary>
    public bool CampaignsAllowed { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public static string Hash(string e164, string pepper) => Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(pepper), Encoding.UTF8.GetBytes(e164)));
}

public enum MessageStatus { Queued, Sent, Delivered, Failed, Refused }

public sealed class Message
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid? LoopId { get; init; }
    public required string PatientRef { get; init; }
    public required string TemplateKey { get; init; }
    public required string Language { get; init; }
    public required string Channel { get; init; }
    public required MessageStatus Status { get; set; }
    public string? RefusedBecause { get; set; }
    public int Attempts { get; set; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset? DeliveredAt { get; set; }
}

/// <summary>What the fake gateway "sent": the rendered text lives only here, in the gateway's own box, for the phone simulator.</summary>
public sealed class GatewayOutbox
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required Guid MessageId { get; init; }
    public required string PhoneHash { get; init; }
    public required string Text { get; init; }
    public DateTimeOffset SentAt { get; init; }
    public bool Delivered { get; set; }
    /// <summary>Set once a real gateway accepted the row; null while the fake gateway holds it. Delivery reports arrive by this id.</summary>
    public string? ProviderMessageId { get; set; }
    public string? ProviderStatus { get; set; }
    public int SendAttempts { get; set; }
    /// <summary>Only for staff numbers, which have no consent row: an approver's one-time code. Patient rows read the number from their consent.</summary>
    public string? PhoneEncrypted { get; init; }
}

/// <summary>A USSD session. Nothing about the loop changes until the final confirmation step (EC-MSG-04).</summary>
public sealed class UssdSession
{
    public required string SessionId { get; init; }
    public required string PhoneHash { get; init; }
    public string Path { get; set; } = "";
    public DateTimeOffset StartedAt { get; init; }
    public DateTimeOffset LastSeenAt { get; set; }
    public bool Ended { get; set; }
}
