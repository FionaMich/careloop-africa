namespace CareLoop.PatientApi.Domain;

public enum DeviceStatus { PendingConfirmation, Active, Revoked }

/// <summary>A phone bound to a patient. The second phone waits until the first one, or the clinic, confirms it (EC-APP-05).</summary>
public sealed class Device
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required string PatientRef { get; init; }
    public required string TokenHash { get; init; }
    public required string Label { get; init; }
    public required DeviceStatus Status { get; set; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset? LastSeenAt { get; set; }
    public int PushesPending { get; set; }
}

/// <summary>A sign-in code in flight. Only its hash and the phone's hash are kept; the number itself never enters this service.</summary>
public sealed class SignInCode
{
    public required string PhoneHash { get; init; }
    public required string CodeHash { get; set; }
    public required string PatientRef { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public int Attempts { get; set; }
}

/// <summary>The patient's own copy of a loop, visit or medicine: ids, codes and dates, never a diagnosis.</summary>
public sealed class PatientItem
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required string PatientRef { get; init; }
    public required string Kind { get; init; } // loop | visit | medicine
    public required string Ref { get; init; }
    public required string Code { get; init; }
    public string? Status { get; set; }
    public DateOnly? Date { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>Something the app wrote offline and sent later. The client id makes a replay a no-op (EC-APP-07).</summary>
public sealed class ClientEvent
{
    public required string ClientId { get; init; }
    public required string PatientRef { get; init; }
    public required string Kind { get; init; } // dose | reading | reschedule
    public required string Payload { get; init; }
    public DateTimeOffset At { get; init; }
    public DateTimeOffset ReceivedAt { get; init; }
}
