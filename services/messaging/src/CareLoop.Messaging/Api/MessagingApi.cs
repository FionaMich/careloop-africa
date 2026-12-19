using Npgsql;
using CareLoop.Markets;
using CareLoop.Messaging.Contracts;
using CareLoop.Messaging.Domain;
using CareLoop.Messaging.Infrastructure;
using CareLoop.Platform;
using Microsoft.EntityFrameworkCore;
using Wolverine.EntityFrameworkCore;

namespace CareLoop.Messaging.Api;

public sealed record ConsentRequest(string Phone, string? Language, bool DisclosureRecorded, int? BirthYear, bool CampaignsAllowed = false);
public sealed record ConsentView(string PatientRef, string Status, string Language, bool DisclosureRecorded, bool CampaignsAllowed, DateTimeOffset UpdatedAt);
public sealed record InboundSms(string From, string Text);
public sealed record Receipt(Guid MessageId, bool Delivered);
public sealed record UssdRequest(string SessionId, string PhoneNumber, string Text);
public sealed record OtpRequest(string Phone, string Code);
public sealed record MessageView(Guid Id, Guid? LoopId, string TemplateKey, string Language, string Status, string? RefusedBecause, int Attempts, DateTimeOffset CreatedAt);

public static class MessagingApi
{
    public static RouteGroupBuilder MapMessagingApi(this RouteGroupBuilder v1)
    {
        v1.MapPut("/consents/{patientRef}", PutConsent);
        v1.MapGet("/consents/{patientRef}", async (string patientRef, MessagingDb db, CancellationToken ct) =>
            await db.Consents.AsNoTracking().SingleOrDefaultAsync(c => c.PatientRef == patientRef, ct) is { } c ? Results.Ok(View(c)) : Results.NotFound());
        v1.MapPost("/consents/{patientRef}/confirm-number", async (string patientRef, MessagingDb db, TimeProvider clock, CancellationToken ct) =>
        {
            var c = await db.Consents.SingleOrDefaultAsync(x => x.PatientRef == patientRef, ct);
            if (c is null) return Results.NotFound();
            c.Status = ConsentStatus.Given;
            c.UpdatedAt = clock.GetUtcNow();
            await db.SaveChangesAsync(ct);
            return Results.Ok(View(c));
        });
        v1.MapPost("/consents/{patientRef}/withdraw", async (string patientRef, IDbContextOutbox<MessagingDb> outbox, TimeProvider clock, CancellationToken ct) =>
        {
            var c = await outbox.DbContext.Consents.SingleOrDefaultAsync(x => x.PatientRef == patientRef, ct);
            if (c is null) return Results.NotFound();
            c.Status = ConsentStatus.Withdrawn;
            c.UpdatedAt = clock.GetUtcNow();
            await outbox.PublishAsync(new PatientOptedOut(patientRef, "clinic"));
            await outbox.SaveChangesAndFlushMessagesAsync(ct);
            return Results.Ok(View(c));
        });
        v1.MapGet("/patients/{patientRef}/messages", async (string patientRef, MessagingDb db, CancellationToken ct) =>
            Results.Ok(await db.Messages.AsNoTracking().Where(m => m.PatientRef == patientRef).OrderByDescending(m => m.CreatedAt).Select(m => new MessageView(m.Id, m.LoopId, m.TemplateKey, m.Language, m.Status.ToString(), m.RefusedBecause, m.Attempts, m.CreatedAt)).ToListAsync(ct)));
        v1.MapPost("/otp", SendOtp);
        v1.MapPost("/gateway/receipts", async (Receipt r, IDbContextOutbox<MessagingDb> outbox, Sender sender, CancellationToken ct) =>
        {
            if (await sender.ReceiptAsync(r.MessageId, r.Delivered, ct) is { } attempted) await outbox.PublishAsync(attempted);
            await outbox.SaveChangesAndFlushMessagesAsync(ct);
            return Results.Accepted();
        });
        v1.MapPost("/gateway/inbound", Inbound);
        v1.MapPost("/ussd", Ussd);
        v1.MapAfricasTalkingCallbacks();
        v1.MapCareApi();
        return v1;
    }

    private static ConsentView View(Consent c) => new(c.PatientRef, c.Status.ToString(), c.Language, c.DisclosureRecorded, c.CampaignsAllowed, c.UpdatedAt);

    /// <summary>Records or changes a number. A changed number waits for the facility to confirm it (EC-MSG-05).</summary>
    private static async Task<IResult> PutConsent(string patientRef, ConsentRequest r, MessagingDb db, Phones phones, MarketPack pack, IDbContextOutbox<MessagingDb> outbox, Sender sender, TimeProvider clock, CancellationToken ct)
    {
        var e164 = phones.Normalise(r.Phone) ?? throw new DomainRuleViolation("phone-invalid", "That is not a mobile number of this country.");
        var hash = phones.Hash(e164);
        var now = clock.GetUtcNow();
        var consent = await db.Consents.SingleOrDefaultAsync(c => c.PatientRef == patientRef, ct);
        var changed = consent is not null && consent.PhoneHash != hash;
        var isNew = consent is null;
        if (consent is null)
        {
            consent = new Consent { PatientRef = patientRef, PhoneEncrypted = phones.Protect(e164), PhoneHash = hash, Language = pack.LanguageOrDefault(r.Language), Status = ConsentStatus.Given };
            db.Consents.Add(consent);
        }
        else
        {
            consent.PhoneEncrypted = phones.Protect(e164);
            consent.PhoneHash = hash;
            consent.Language = pack.LanguageOrDefault(r.Language);
            consent.Status = changed ? ConsentStatus.PendingNumberConfirmation : ConsentStatus.Given;
        }

        consent.DisclosureRecorded = r.DisclosureRecorded;
        consent.BirthYear = r.BirthYear;
        consent.CampaignsAllowed = r.CampaignsAllowed;
        consent.UpdatedAt = now;
        if (isNew)
        {
            // Once, when consent is first recorded. Re-sending the same consent must not re-send the welcome (idempotent seed).
            await sender.SendAsync(null, patientRef, "welcome", new Dictionary<string, string>(), ct);
        }

        await outbox.SaveChangesAndFlushMessagesAsync(ct);
        return Results.Ok(View(consent));
    }

    /// <summary>Two patients can share one phone (EC-MSG-023). The phone speaks for the patient who most recently said yes on it.</summary>
    internal static Task<Consent?> ConsentForPhoneAsync(IQueryable<Consent> consents, string phoneHash, CancellationToken ct) =>
        consents.Where(c => c.PhoneHash == phoneHash)
            .OrderByDescending(c => c.Status == ConsentStatus.Given)
            .ThenByDescending(c => c.UpdatedAt)
            .FirstOrDefaultAsync(ct);

    /// <summary>A sign-in code for the app. The number must already be the one the clinic holds; the code is the only content.</summary>
    /// <summary>At most five codes an hour to one number (EC-MSG-08), so a stolen number cannot be hammered and the patient is not flooded.</summary>
    public const int SignInCodesPerHour = 5;

    private static async Task<IResult> SendOtp(OtpRequest r, MessagingDb db, Phones phones, Sender sender, TimeProvider clock, CancellationToken ct)
    {
        var e164 = phones.Normalise(r.Phone);
        var consent = e164 is null ? null : await ConsentForPhoneAsync(db.Consents.AsNoTracking(), phones.Hash(e164), ct);
        if (consent is null) return Results.NotFound(new { reason = "number-not-registered" });
        var since = clock.GetUtcNow().AddHours(-1);
        var recent = await db.Messages.CountAsync(m => m.PatientRef == consent.PatientRef && m.TemplateKey == "sign-in-code" && m.CreatedAt >= since, ct);
        if (recent >= SignInCodesPerHour) return Results.Json(new { reason = "too-many-codes" }, statusCode: StatusCodes.Status429TooManyRequests);
        var result = await sender.SendAsync(null, consent.PatientRef, "sign-in-code", new Dictionary<string, string> { ["code"] = r.Code }, ct);
        await db.SaveChangesAsync(ct);
        return result.Outcome == "Sent" ? Results.Ok(new { consent.PatientRef }) : Results.Conflict(new { reason = result.Outcome });
    }

    /// <summary>An SMS from the patient: a stop word withdraws consent at once (EC-MSG-02); digits drive the same menu as USSD.</summary>
    internal static async Task<IResult> Inbound(InboundSms sms, IDbContextOutbox<MessagingDb> outbox, Phones phones, MarketPack pack, Sender sender, CareDesk desk, TimeProvider clock, CancellationToken ct)
    {
        var db = outbox.DbContext;
        var e164 = phones.Normalise(sms.From);
        var consent = e164 is null ? null : await ConsentForPhoneAsync(db.Consents, phones.Hash(e164), ct);
        if (consent is null) return Results.Accepted();
        var text = sms.Text.Trim();
        var stopWords = pack.Ussd["stop-word"].Values.Append("STOP");
        if (stopWords.Any(w => string.Equals(w, text, StringComparison.OrdinalIgnoreCase)))
        {
            // A stop word speaks for the phone, so every patient who shares it is opted out, not only the one the menu serves.
            foreach (var shared in await db.Consents.Where(c => c.PhoneHash == consent.PhoneHash && c.Status != ConsentStatus.Withdrawn).ToListAsync(ct))
            {
                shared.Status = ConsentStatus.Withdrawn;
                shared.UpdatedAt = clock.GetUtcNow();
                await outbox.PublishAsync(new PatientOptedOut(shared.PatientRef, Sender.Channel));
            }
            // The goodbye is the one message allowed after a stop word, and it is sent before the status is checked again.
            var bye = new Message { PatientRef = consent.PatientRef, TemplateKey = "opted-out", Language = consent.Language, Channel = Sender.Channel, Status = MessageStatus.Queued, CreatedAt = clock.GetUtcNow() };
            db.Messages.Add(bye);
            sender.Deliver(bye, consent.PhoneHash, pack.Render("opted-out", consent.Language), clock.GetUtcNow());
            await outbox.SaveChangesAndFlushMessagesAsync(ct);
            return Results.Accepted();
        }

        if (!CareDesk.IsMenuInput(text))
        {
            // Words, not menu digits: the patient is writing to the desk (customer care by SMS).
            await desk.ReceiveChatAsync(consent, text, ct);
            await outbox.SaveChangesAndFlushMessagesAsync(ct);
            return Results.Accepted();
        }

        var reply = await DriveMenuAsync(db, pack, consent, $"sms:{consent.PhoneHash}", text, clock, ct);
        var latest = reply.Choice is null ? null : await LatestLoopAsync(db, consent.PhoneHash, ct);
        if (reply.Choice is not null && latest is { } answered)
        {
            await outbox.PublishAsync(new PatientReplied(answered.LoopId, answered.PatientRef, reply.Choice, reply.Day, Sender.Channel));
        }

        if (reply.Choice == "CallMeBack") await desk.QueueCallAsync(latest?.PatientRef ?? consent.PatientRef, latest?.LoopId, Sender.Channel, ct);

        var answer = new Message { PatientRef = consent.PatientRef, TemplateKey = "menu-reply", Language = consent.Language, Channel = Sender.Channel, Status = MessageStatus.Queued, CreatedAt = clock.GetUtcNow() };
        db.Messages.Add(answer);
        sender.Deliver(answer, consent.PhoneHash, reply.Text, clock.GetUtcNow());
        await outbox.SaveChangesAndFlushMessagesAsync(ct);
        return Results.Accepted();
    }

    /// <summary>Africa's Talking shape: the text is the whole path so far ("2*1*1"). CON continues, END finishes.</summary>
    internal static async Task<IResult> Ussd(UssdRequest r, IDbContextOutbox<MessagingDb> outbox, Phones phones, MarketPack pack, CareDesk desk, TimeProvider clock, CancellationToken ct)
    {
        try
        {
            return await UssdOnce(r, outbox, phones, pack, desk, clock, ct);
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Two steps of one new session arrived at once and both tried to insert it (EC-MSG-011). The path is the whole
            // menu so far, so the request that lost the insert is simply answered again against the row that won.
            outbox.DbContext.ChangeTracker.Clear();
            return await UssdOnce(r, outbox, phones, pack, desk, clock, ct);
        }
    }

    private static async Task<IResult> UssdOnce(UssdRequest r, IDbContextOutbox<MessagingDb> outbox, Phones phones, MarketPack pack, CareDesk desk, TimeProvider clock, CancellationToken ct)
    {
        var db = outbox.DbContext;
        var e164 = phones.Normalise(r.PhoneNumber);
        var consent = e164 is null ? null : await ConsentForPhoneAsync(db.Consents, phones.Hash(e164), ct);
        if (consent is null) return Results.Text("END " + pack.Ussd["cancelled"][pack.DefaultLanguage], "text/plain");
        var session = await db.UssdSessions.FindAsync([r.SessionId], ct);
        if (session is null)
        {
            session = new UssdSession { SessionId = r.SessionId, PhoneHash = consent.PhoneHash, StartedAt = clock.GetUtcNow(), LastSeenAt = clock.GetUtcNow() };
            db.UssdSessions.Add(session);
        }

        session.Path = r.Text;
        session.LastSeenAt = clock.GetUtcNow();
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), pack.Zone).Date);
        var reply = Menu.Answer(pack, consent.Language, r.Text, today, null);
        session.Ended = !reply.Continue;
        var latest = reply.Choice is null ? null : await LatestLoopAsync(db, consent.PhoneHash, ct);
        if (reply.Choice is not null && latest is { } answered)
        {
            await outbox.PublishAsync(new PatientReplied(answered.LoopId, answered.PatientRef, reply.Choice, reply.Day, "ussd"));
        }

        if (reply.Choice == "CallMeBack") await desk.QueueCallAsync(latest?.PatientRef ?? consent.PatientRef, latest?.LoopId, "ussd", ct);

        await outbox.SaveChangesAndFlushMessagesAsync(ct);
        return Results.Text((reply.Continue ? "CON " : "END ") + reply.Text, "text/plain; charset=utf-8");
    }

    private static async Task<MenuReply> DriveMenuAsync(MessagingDb db, MarketPack pack, Consent consent, string sessionId, string text, TimeProvider clock, CancellationToken ct)
    {
        var session = await db.UssdSessions.FindAsync([sessionId], ct);
        if (session is null || session.Ended || clock.GetUtcNow() - session.LastSeenAt > TimeSpan.FromMinutes(30))
        {
            if (session is not null) db.UssdSessions.Remove(session);
            session = new UssdSession { SessionId = sessionId, PhoneHash = consent.PhoneHash, StartedAt = clock.GetUtcNow(), LastSeenAt = clock.GetUtcNow() };
            db.UssdSessions.Add(session);
        }

        session.Path = string.IsNullOrEmpty(session.Path) ? text : $"{session.Path}*{text}";
        session.LastSeenAt = clock.GetUtcNow();
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), pack.Zone).Date);
        var reply = Menu.Answer(pack, consent.Language, session.Path, today, null);
        session.Ended = !reply.Continue;
        return reply;
    }

    /// <summary>A reply answers the last loop message this phone received, whichever of the patients sharing it was addressed
    /// (issue #16): the consent the menu serves can belong to someone whose own last loop is already closed.</summary>
    private static async Task<(Guid LoopId, string PatientRef)?> LatestLoopAsync(MessagingDb db, string phoneHash, CancellationToken ct)
    {
        var latest = await db.Messages
            .Where(m => m.LoopId != null && (m.Status == MessageStatus.Sent || m.Status == MessageStatus.Delivered)
                        && db.Consents.Any(c => c.PhoneHash == phoneHash && c.PatientRef == m.PatientRef))
            .OrderByDescending(m => m.CreatedAt)
            .Select(m => new { m.LoopId, m.PatientRef })
            .FirstOrDefaultAsync(ct);
        return latest is null ? null : (latest.LoopId!.Value, latest.PatientRef);
    }
}
