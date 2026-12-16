namespace CareLoop.Platform.Logging;

/// <summary>
/// The synthetic canary patient (docs/personas.md: "Canary Zzyzx-Test"). Seeded into every environment; if any of these
/// values reaches a log, trace, queue message, cache key or URL, patient data is leaking. The scrubber removes them from
/// logs and the canary tests fail if they ever reach a sink. The phone number has no country code, so it can never be a real line in any market.
/// </summary>
public static class Canary
{
    public const string GivenName = "Canary";
    public const string FamilyName = "Zzyzx-Test";
    public const string Phone = "+000700999001";
    public const string NationalId = "CANARY-0001";

    public static readonly IReadOnlyList<string> Values = [$"{GivenName} {FamilyName}", FamilyName, Phone, NationalId];
}
