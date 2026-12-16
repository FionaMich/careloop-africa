using CareLoop.Markets;
using CareLoop.Messaging.Domain;
using Microsoft.AspNetCore.DataProtection;

namespace CareLoop.Messaging.Infrastructure;

/// <summary>Encrypts numbers at rest with ASP.NET Core Data Protection and hashes them for lookup. The pepper comes from configuration, never the repository.</summary>
public sealed class Phones(IDataProtectionProvider protection, IConfiguration config, MarketPack pack)
{
    private readonly IDataProtector protector = protection.CreateProtector("careloop.messaging.phone");
    private readonly string pepper = config["Messaging:PhonePepper"] ?? "local-dev-pepper-not-for-production";

    public string? Normalise(string raw) => raw.StartsWith('+') && !raw.StartsWith("+" + pack.Phone.CountryCode) ? null : pack.Phone.ToE164(raw);

    public string Hash(string e164) => Consent.Hash(e164, pepper);
    public string Protect(string e164) => protector.Protect(e164);
    public string Unprotect(string stored) => protector.Unprotect(stored);
}
