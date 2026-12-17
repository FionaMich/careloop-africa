using System.Net.Http.Json;
using System.Text.Json;
using CareLoop.Markets;
using CareLoop.PatientApi.Contracts;
using CareLoop.PatientApi.Domain;
using CareLoop.PatientApi.Infrastructure;
using CareLoop.Platform;
using Microsoft.EntityFrameworkCore;
using Wolverine.EntityFrameworkCore;

namespace CareLoop.PatientApi.Api;

public sealed record StartSignIn(string Phone);
public sealed record VerifySignIn(string Phone, string Code, string DeviceLabel);
public sealed record SyncItem(string ClientId, string Kind, JsonElement Payload, DateTimeOffset At);
public sealed record HelperRequest(DateTimeOffset AccessEndsAt);
public sealed record SyncRequest(IReadOnlyList<SyncItem> Events, DateTimeOffset? Since);

public static class PatientApi
{
    public static RouteGroupBuilder MapPatientApi(this RouteGroupBuilder v1)
    {
        v1.MapPost("/auth/start", Start);
        v1.MapPost("/auth/verify", Verify);
        v1.MapPost("/sync", Sync);
        v1.MapGet("/me/devices", async (HttpContext http, PatientApiDb db, Sessions sessions, TimeProvider clock, CancellationToken ct) =>
        {
            var me = await sessions.ResolveAsync(http, db, clock, ct);
            if (me is null) return Results.Unauthorized();
            if (me.Status == DeviceStatus.Revoked) return Sessions.Wipe();
            return Results.Ok(await db.Devices.AsNoTracking().Where(d => d.PatientRef == me.PatientRef).Select(d => new { d.Id, d.Label, d.Status, d.LastSeenAt, d.Role, d.AccessEndsAt }).ToListAsync(ct));
        });
        v1.MapPost("/me/devices/{id:guid}/confirm", async (Guid id, HttpContext http, PatientApiDb db, Sessions sessions, TimeProvider clock, CancellationToken ct) =>
        {
            var me = await sessions.ResolveAsync(http, db, clock, ct);
            if (me is null || me.Status != DeviceStatus.Active) return Results.Unauthorized();
            var other = await db.Devices.SingleOrDefaultAsync(d => d.Id == id && d.PatientRef == me.PatientRef, ct);
            if (other is null) return Results.NotFound();
            if (other.Status == DeviceStatus.PendingConfirmation) other.Status = DeviceStatus.Active;
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });
        v1.MapPost("/me/sign-out", async (HttpContext http, PatientApiDb db, Sessions sessions, TimeProvider clock, CancellationToken ct) =>
        {
            var me = await sessions.ResolveAsync(http, db, clock, ct);
            if (me is null) return Results.Unauthorized();
            me.Status = DeviceStatus.Revoked;
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });
        // Facility side: revoke every device, for a lost phone or a patient's request. The app wipes on its next call (EC-APP-04).
        v1.MapPost("/patients/{patientRef}/revoke", async (string patientRef, PatientApiDb db, CancellationToken ct) =>
        {
            var n = await db.Devices.Where(d => d.PatientRef == patientRef && d.Status != DeviceStatus.Revoked).ExecuteUpdateAsync(s => s.SetProperty(d => d.Status, DeviceStatus.Revoked), ct);
            return Results.Ok(new { revoked = n });
        });
        // Facility side: a caregiver's phone is a helper with an end date, the earlier of the review date and the patient's age of consent (EC-APP-06).
        v1.MapPost("/patients/{patientRef}/devices/{id:guid}/helper", async (string patientRef, Guid id, HelperRequest r, PatientApiDb db, TimeProvider clock, CancellationToken ct) =>
        {
            var device = await db.Devices.SingleOrDefaultAsync(d => d.Id == id && d.PatientRef == patientRef, ct);
            if (device is null) return Results.NotFound();
            if (r.AccessEndsAt <= clock.GetUtcNow()) throw new DomainRuleViolation("helper-end-in-past", "Helper access must end in the future.");
            device.Role = "helper";
            device.AccessEndsAt = r.AccessEndsAt;
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });
        // The fake push: the app polls for a count; the only payload a real push would carry is "You have an update" (EC-APP-10).
        v1.MapGet("/me/push", async (HttpContext http, PatientApiDb db, Sessions sessions, MarketPack pack, TimeProvider clock, CancellationToken ct) =>
        {
            var me = await sessions.ResolveAsync(http, db, clock, ct);
            if (me is null) return Results.Unauthorized();
            if (me.Status == DeviceStatus.Revoked) return Sessions.Wipe();
            var n = me.PushesPending;
            me.PushesPending = 0;
            await db.SaveChangesAsync(ct);
            return Results.Ok(new { pending = n, title = pack.Render("push-update", pack.DefaultLanguage), body = "" });
        });
        return v1;
    }

    /// <summary>Asks messaging to send a six-digit code to a number the clinic already holds. The number passes through and is not stored.</summary>
    private static async Task<IResult> Start(StartSignIn r, PatientApiDb db, Sessions sessions, IHttpClientFactory http, MarketPack pack, TimeProvider clock, CancellationToken ct)
    {
        var e164 = pack.Phone.ToE164(r.Phone);
        if (e164 is null) return Results.BadRequest(new { reason = "bad-number" });
        var code = Sessions.NewCode();
        var reply = await http.CreateClient("messaging").PostAsJsonAsync("/v1/otp", new { phone = e164, code }, ct);
        // The same answer whether or not the number is known, so the endpoint cannot be used to find out who is a patient.
        if (!reply.IsSuccessStatusCode) return Results.Accepted();
        var patientRef = (await reply.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("patientRef").GetString()!;
        var hash = sessions.Hash(e164);
        var row = await db.SignInCodes.FindAsync([hash], ct);
        if (row is null) db.SignInCodes.Add(row = new SignInCode { PhoneHash = hash, CodeHash = "", PatientRef = patientRef });
        row.CodeHash = sessions.Hash(code);
        row.PatientRef = patientRef;
        row.ExpiresAt = clock.GetUtcNow().AddMinutes(10);
        row.Attempts = 0;
        await db.SaveChangesAsync(ct);
        return Results.Accepted();
    }

    /// <summary>Five wrong codes burn the code. A second device binds as pending until an active one confirms it (EC-APP-05).</summary>
    private static async Task<IResult> Verify(VerifySignIn r, PatientApiDb db, Sessions sessions, MarketPack pack, TimeProvider clock, CancellationToken ct)
    {
        var e164 = pack.Phone.ToE164(r.Phone);
        var row = e164 is null ? null : await db.SignInCodes.FindAsync([sessions.Hash(e164)], ct);
        if (row is null || row.ExpiresAt < clock.GetUtcNow() || row.Attempts >= 5) return Results.Unauthorized();
        if (row.CodeHash != sessions.Hash(r.Code))
        {
            row.Attempts++;
            await db.SaveChangesAsync(ct);
            return Results.Unauthorized();
        }

        db.SignInCodes.Remove(row);
        var hasActive = await db.Devices.AnyAsync(d => d.PatientRef == row.PatientRef && d.Status == DeviceStatus.Active, ct);
        var token = Sessions.NewToken();
        var device = new Device { PatientRef = row.PatientRef, TokenHash = sessions.Hash(token), Label = r.DeviceLabel, Status = hasActive ? DeviceStatus.PendingConfirmation : DeviceStatus.Active, CreatedAt = clock.GetUtcNow() };
        db.Devices.Add(device);
        await db.SaveChangesAsync(ct);
        return Results.Ok(new { token, deviceId = device.Id, status = device.Status.ToString(), market = pack.Code, emergency = pack.EmergencyNumbers });
    }

    /// <summary>
    /// One round trip: the app's queued events go up, the patient's items come down. Patient identity is the token's, never the body's.
    /// A reading or reschedule is accepted, not confirmed; the clinic confirms through its own events (design rule: nothing is shown as confirmed while offline).
    /// </summary>
    private static async Task<IResult> Sync(SyncRequest r, HttpContext http, IDbContextOutbox<PatientApiDb> outbox, Sessions sessions, MarketPack pack, TimeProvider clock, CancellationToken ct)
    {
        var db = outbox.DbContext;
        var me = await sessions.ResolveAsync(http, db, clock, ct);
        if (me is null) return Results.Unauthorized();
        if (me.Status == DeviceStatus.Revoked) return Sessions.Wipe();
        if (me.Status == DeviceStatus.PendingConfirmation) return Results.Json(new { reason = "device-pending-confirmation" }, statusCode: StatusCodes.Status403Forbidden);

        var accepted = new List<string>();
        foreach (var e in r.Events)
        {
            if (await db.ClientEvents.AnyAsync(c => c.ClientId == e.ClientId, ct)) { accepted.Add(e.ClientId); continue; }
            var at = e.At.ToUniversalTime(); // phones send their local offset; Postgres stores UTC only
            db.ClientEvents.Add(new ClientEvent { ClientId = e.ClientId, PatientRef = me.PatientRef, Kind = e.Kind, Payload = e.Payload.GetRawText(), At = at, ReceivedAt = clock.GetUtcNow() });
            switch (e.Kind)
            {
                case "reading":
                    var code = e.Payload.GetProperty("code").GetString() ?? throw new DomainRuleViolation("reading-code", "A reading needs a code.");
                    int? Int(string n) => e.Payload.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : null;
                    decimal? value = e.Payload.TryGetProperty("value", out var val) && val.ValueKind == JsonValueKind.Number ? val.GetDecimal() : null;
                    await outbox.PublishAsync(new PatientReadingRecorded(me.PatientRef, $"app:{e.ClientId}", code, value, Int("systolic"), Int("diastolic"), at));
                    break;
                case "reschedule":
                    var day = DateOnly.Parse(e.Payload.GetProperty("day").GetString()!);
                    if (day < DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime)) throw new DomainRuleViolation("day-in-past", "Choose a day from today on.");
                    Guid? loopId = e.Payload.TryGetProperty("loopId", out var l) && Guid.TryParse(l.GetString(), out var g) ? g : null;
                    await outbox.PublishAsync(new PatientRescheduleRequested(me.PatientRef, loopId, e.Payload.GetProperty("visitRef").GetString() ?? "", day));
                    break;
                case "dose":
                    break; // Kept for the patient's own history; the clinic never acts on a single dose.
                default:
                    throw new DomainRuleViolation("unknown-event", $"Unknown event kind {e.Kind}.");
            }

            accepted.Add(e.ClientId);
        }

        var since = r.Since ?? DateTimeOffset.MinValue;
        var items = await db.Items.AsNoTracking().Where(i => i.PatientRef == me.PatientRef && i.UpdatedAt > since).ToListAsync(ct);
        var mine = await db.ClientEvents.AsNoTracking().Where(c => c.PatientRef == me.PatientRef && c.ReceivedAt > since).Select(c => new { c.ClientId, c.Kind, c.At }).ToListAsync(ct);
        await outbox.SaveChangesAndFlushMessagesAsync(ct);
        return Results.Ok(new { accepted, items, events = mine, serverTime = clock.GetUtcNow(), emergency = pack.EmergencyNumbers, thresholds = pack.Thresholds });
    }
}
