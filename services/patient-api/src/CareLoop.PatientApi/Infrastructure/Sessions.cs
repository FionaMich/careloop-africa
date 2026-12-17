using System.Security.Cryptography;
using System.Text;
using CareLoop.PatientApi.Domain;
using Microsoft.EntityFrameworkCore;

namespace CareLoop.PatientApi.Infrastructure;

/// <summary>Bearer tokens for devices. The token is random, shown once, and only its hash is stored. Identity comes from here and nowhere else.</summary>
public sealed class Sessions(IConfiguration config)
{
    private readonly string pepper = config["PatientApi:Pepper"] ?? "local-dev-pepper-not-for-production";

    public string Hash(string value) => Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(pepper), Encoding.UTF8.GetBytes(value)));
    public static string NewToken() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
    public static string NewCode() => RandomNumberGenerator.GetInt32(100000, 1000000).ToString();

    /// <summary>Null means no session; a revoked device gets <see cref="Wipe"/> so the app clears its store (EC-APP-04).</summary>
    public async Task<Device?> ResolveAsync(HttpContext http, PatientApiDb db, TimeProvider clock, CancellationToken ct)
    {
        var header = http.Request.Headers.Authorization.ToString();
        if (!header.StartsWith("Bearer ", StringComparison.Ordinal)) return null;
        var hash = Hash(header[7..]);
        var device = await db.Devices.SingleOrDefaultAsync(d => d.TokenHash == hash, ct);
        if (device is null) return null;
        device.LastSeenAt = clock.GetUtcNow();
        if (device.Status != DeviceStatus.Revoked && device.AccessEndsAt is { } ends && ends <= clock.GetUtcNow())
        {
            // A helper past its review date, or a patient now old enough to decide alone: access ends and the phone wipes on this call (EC-APP-06).
            device.Status = DeviceStatus.Revoked;
            await db.SaveChangesAsync(ct);
        }

        return device;
    }

    public static IResult Wipe() => Results.Json(new { reason = "access-revoked", wipe = true }, statusCode: StatusCodes.Status401Unauthorized);
}
