namespace CareLoop.OpenmrsIntegration.Domain;

/// <summary>Where polling got to per FHIR resource type. Only advanced after a successful pass, so an outage replays nothing and loses nothing (EC-OPS-02).</summary>
public sealed class PollCursor
{
    public required string ResourceType { get; init; }
    public DateTimeOffset LastUpdated { get; set; }
    public DateTimeOffset? LastSuccessAt { get; set; }
    public string? LastError { get; set; }
}

/// <summary>A resource version already turned into an event. A re-poll or a read-back that finds the same version publishes nothing.</summary>
public sealed class SeenResource
{
    public required string ResourceType { get; init; }
    public required string Id { get; init; }
    public required string VersionId { get; set; }
    public DateTimeOffset SeenAt { get; set; }
}

/// <summary>The minimum about a patient that other services need, read from OpenMRS. No name, no address, no phone.</summary>
public sealed class PatientSummary
{
    public required string PatientRef { get; init; }
    public string? Sex { get; set; }
    public int? BirthYear { get; set; }
    public bool Deceased { get; set; }
    /// <summary>The community (CHT) identifier, so a referral made before registration can be matched (EC-LOOP-08).</summary>
    public string? CommunityRef { get; set; }
    public DateTimeOffset? LastEncounterAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class ObservationSummary
{
    public required string ObservationRef { get; init; }
    public required string PatientRef { get; init; }
    public required string Code { get; init; }
    public decimal? Value { get; init; }
    public string? Unit { get; init; }
    public int? Systolic { get; init; }
    public int? Diastolic { get; init; }
    public DateTimeOffset EffectiveAt { get; init; }
}

public sealed class ReferralSummary
{
    public required string ReferralRef { get; init; }
    public required string PatientRef { get; init; }
    public required string ReasonCode { get; init; }
    public DateTimeOffset At { get; init; }
    public string Status { get; set; } = "active";
}
