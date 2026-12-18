using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using CareLoop.Markets;
using CareLoop.Messaging.Domain;
using CareLoop.Platform;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CareLoop.Messaging.Infrastructure;

/// <summary>
/// The rules of the care desk, in one place: who may approve, what a code proves, how much airtime a day, which words a
/// reply may not carry. The endpoints only parse and call these; the tests call the endpoints.
/// shortcut: staff names come from the request body, as in the loops service; the one-time code to the approver's own
/// phone is the control that holds. Read names from the gateway's verified token once gateway sign-in is on.
/// </summary>
public sealed partial class CareDesk(MessagingDb db, MarketPack pack, Sender sender, Phones phones, AfricasTalkingGateway gateway, IOptions<AfricasTalkingOptions> at, IDataProtectionProvider protection, IConfiguration config, TimeProvider clock, ILogger<CareDesk> logger)
{
    public const int CodesPerHour = 5;
    public const int CodeTries = 5;
    public static readonly TimeSpan CodeLife = TimeSpan.FromMinutes(5);
    public const int ReplyMaxLength = 300;
    public const int DayMaxLength = 24;

    private readonly IDataProtector chat = protection.CreateProtector("careloop.messaging.chat");
    private readonly string pepper = config["Messaging:PhonePepper"] ?? "local-dev-pepper-not-for-production";

    // ---------- Verification: a one-time code to the approver's phone ----------

    /// <summary>Sends a fresh code for one purpose to the approver's registered number. The code itself is never returned or logged.</summary>
    public async Task RequestCodeAsync(string purpose, CancellationToken ct)
    {
        var approver = config["Care:ApproverPhone"] is { Length: > 0 } raw ? phones.Normalise(raw) : null;
        if (approver is null) throw new DomainRuleViolation("no-approver-phone", "No approver phone is set (Care:ApproverPhone).");
        var now = clock.GetUtcNow();
        if (await db.ApprovalCodes.CountAsync(a => a.Purpose == purpose && a.CreatedAt >= now.AddHours(-1), ct) >= CodesPerHour)
        {
            throw new DomainRuleViolation("too-many-codes", $"At most {CodesPerHour} codes an hour for one approval.");
        }

        var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        var row = new ApprovalCode { Purpose = purpose, CodeHash = HashCode(purpose, code), CreatedAt = now, ExpiresAt = now + CodeLife };
        db.ApprovalCodes.Add(row);
        var text = pack.Render("approval-code", pack.DefaultLanguage, new Dictionary<string, string> { ["code"] = code });
        db.Gateway.Add(new GatewayOutbox { MessageId = row.Id, PhoneHash = phones.Hash(approver), PhoneEncrypted = phones.Protect(approver), Text = text, SentAt = now });
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Approval code {CodeId} sent for {Purpose}", row.Id, purpose);
    }

    /// <summary>Spends the newest live code for the purpose. Wrong, expired, used or out of tries: refused with the reason.</summary>
    public async Task CheckCodeAsync(string purpose, string? code, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var row = await db.ApprovalCodes.Where(a => a.Purpose == purpose && a.UsedAt == null).OrderByDescending(a => a.CreatedAt).FirstOrDefaultAsync(ct);
        if (row is null) throw new DomainRuleViolation("no-code", "Ask for a code first; it goes to the approver's phone.");
        if (row.ExpiresAt <= now) throw new DomainRuleViolation("code-expired", "That code has expired; ask for a new one.");
        if (row.Attempts >= CodeTries) throw new DomainRuleViolation("code-locked", "Too many wrong tries; ask for a new code.");
        row.Attempts++;
        var given = Encoding.UTF8.GetBytes(HashCode(purpose, (code ?? "").Trim()));
        if (!CryptographicOperations.FixedTimeEquals(given, Encoding.UTF8.GetBytes(row.CodeHash)))
        {
            await db.SaveChangesAsync(ct);
            throw new DomainRuleViolation("code-wrong", "That code is not right.");
        }

        row.UsedAt = now;
    }

    private string HashCode(string purpose, string code) => Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(pepper), Encoding.UTF8.GetBytes($"{purpose}|{code}")));

    private static void SecondPerson(string firstBy, string? by)
    {
        if (string.IsNullOrWhiteSpace(by)) throw new DomainRuleViolation("name-required", "Say who is approving.");
        if (string.Equals(firstBy.Trim(), by.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            throw new DomainRuleViolation("same-person", "The person who drafted it cannot approve it; a second person must.");
        }
    }

    // ---------- Campaigns ----------

    public async Task<Campaign> DraftCampaignAsync(string templateKey, string day, string by, CancellationToken ct)
    {
        if (!templateKey.StartsWith("campaign-", StringComparison.Ordinal) || !pack.Templates.ContainsKey(templateKey))
        {
            throw new DomainRuleViolation("not-a-campaign", "Campaigns use the approved campaign templates only.");
        }

        day = day.Trim();
        if (day.Length is 0 or > DayMaxLength) throw new DomainRuleViolation("day-invalid", $"The day is 1 to {DayMaxLength} characters.");
        if (string.IsNullOrWhiteSpace(by)) throw new DomainRuleViolation("name-required", "Say who drafted it.");
        foreach (var language in pack.Languages)
        {
            if (pack.RevealingWord(pack.Render(templateKey, language, new Dictionary<string, string> { ["day"] = day })) is not null)
            {
                throw new DomainRuleViolation("would-reveal", "That day text would make the message reveal more than a date.");
            }
        }

        var campaign = new Campaign { TemplateKey = templateKey, Day = day, CreatedBy = by.Trim(), CreatedAt = clock.GetUtcNow(), Status = CampaignStatus.Draft };
        db.Campaigns.Add(campaign);
        await db.SaveChangesAsync(ct);
        return campaign;
    }

    /// <summary>Second person, valid code, then one message per opted-in patient through the normal sender: consent, language, deny list.</summary>
    public async Task<Campaign> ApproveCampaignAsync(Guid id, string by, string? code, CancellationToken ct)
    {
        var campaign = await db.Campaigns.SingleOrDefaultAsync(c => c.Id == id, ct) ?? throw new DomainRuleViolation("not-found", "No such campaign.");
        if (campaign.Status != CampaignStatus.Draft) throw new DomainRuleViolation("already-decided", "This campaign was already sent or rejected.");
        SecondPerson(campaign.CreatedBy, by);
        await CheckCodeAsync($"campaign:{id}", code, ct);
        var audience = await db.Consents.Where(c => c.CampaignsAllowed && c.Status == ConsentStatus.Given).Select(c => c.PatientRef).ToListAsync(ct);
        foreach (var patientRef in audience)
        {
            var outcome = await sender.SendAsync(null, patientRef, campaign.TemplateKey, new Dictionary<string, string> { ["day"] = campaign.Day }, ct);
            if (outcome.Outcome == "Sent") campaign.Sent++;
            else campaign.Refused++;
        }

        campaign.Status = CampaignStatus.Sent;
        campaign.DecidedBy = by.Trim();
        campaign.DecidedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
        return campaign;
    }

    public async Task<Campaign> RejectCampaignAsync(Guid id, string by, CancellationToken ct)
    {
        var campaign = await db.Campaigns.SingleOrDefaultAsync(c => c.Id == id, ct) ?? throw new DomainRuleViolation("not-found", "No such campaign.");
        if (campaign.Status != CampaignStatus.Draft) throw new DomainRuleViolation("already-decided", "This campaign was already sent or rejected.");
        campaign.Status = CampaignStatus.Rejected;
        campaign.DecidedBy = by.Trim();
        campaign.DecidedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
        return campaign;
    }

    // ---------- Airtime and data ----------

    /// <summary>One reward per loop and kind. A second proposal for the same pair returns the first, unchanged.</summary>
    public async Task<Reward?> ProposeRewardAsync(Guid loopId, string patientRef, RewardKind kind, string by, CancellationToken ct)
    {
        if (pack.Rewards is not { } rules) return null;
        if (await db.Rewards.FirstOrDefaultAsync(r => r.LoopId == loopId && r.Kind == kind, ct) is { } existing) return existing;
        var consent = await db.Consents.AsNoTracking().SingleOrDefaultAsync(c => c.PatientRef == patientRef, ct);
        if (consent is not { Status: ConsentStatus.Given }) return null;
        var reward = new Reward
        {
            LoopId = loopId, PatientRef = patientRef, Kind = kind, ProposedBy = by, CreatedAt = clock.GetUtcNow(), Status = RewardStatus.Proposed,
            Amount = kind == RewardKind.Airtime ? rules.Airtime : rules.DataMb, Unit = kind == RewardKind.Airtime ? rules.Currency : "MB",
        };
        db.Rewards.Add(reward);
        return reward;
    }

    /// <summary>Second person and a valid code; inside the provider's limits and the clinic's daily cap; then Africa's Talking or the fake.</summary>
    public async Task<Reward> ApproveRewardAsync(Guid id, string by, string? code, CancellationToken ct)
    {
        var reward = await db.Rewards.SingleOrDefaultAsync(r => r.Id == id, ct) ?? throw new DomainRuleViolation("not-found", "No such reward.");
        if (reward.Status != RewardStatus.Proposed) throw new DomainRuleViolation("already-decided", "This reward was already decided.");
        var rules = pack.Rewards ?? throw new DomainRuleViolation("no-rewards", "This market has no reward rules.");
        SecondPerson(reward.ProposedBy, by);
        if (reward.Kind == RewardKind.Airtime)
        {
            if (reward.Amount < rules.AirtimeMin || reward.Amount > rules.AirtimeMax)
            {
                throw new DomainRuleViolation("outside-provider-limits", $"Airtime must be {rules.AirtimeMin} to {rules.AirtimeMax} {rules.Currency}.");
            }

            var spent = await AirtimeTodayAsync(ct);
            if (spent + reward.Amount > rules.AirtimeDailyCap)
            {
                throw new DomainRuleViolation("daily-cap", $"Today's airtime cap of {rules.AirtimeDailyCap} {rules.Currency} would be passed ({spent} already).");
            }
        }

        await CheckCodeAsync($"reward:{id}", code, ct);
        reward.DecidedBy = by.Trim();
        reward.DecidedAt = clock.GetUtcNow();
        if (!at.Value.Enabled)
        {
            // Fake gateway: the top-up lands at once, as the sandbox's status callback would report it.
            reward.ProviderStatus = "fake-gateway";
            await DeliveredAsync(reward, ct);
        }
        else
        {
            var consent = await db.Consents.AsNoTracking().SingleAsync(c => c.PatientRef == reward.PatientRef, ct);
            var e164 = phones.Unprotect(consent.PhoneEncrypted);
            var result = reward.Kind == RewardKind.Airtime
                ? await gateway.SendAirtimeAsync(e164, pack.Money(reward.Amount), reward.Id.ToString(), ct)
                : await gateway.RequestDataAsync(e164, (int)reward.Amount, rules.DataValidity, reward.Id.ToString(), ct);
            reward.ProviderRequestId = result.ProviderMessageId;
            reward.ProviderStatus = result.Status;
            reward.Status = result.Accepted ? RewardStatus.Sent : RewardStatus.Failed;
        }

        await db.SaveChangesAsync(ct);
        return reward;
    }

    public async Task<Reward> RejectRewardAsync(Guid id, string by, CancellationToken ct)
    {
        var reward = await db.Rewards.SingleOrDefaultAsync(r => r.Id == id, ct) ?? throw new DomainRuleViolation("not-found", "No such reward.");
        if (reward.Status != RewardStatus.Proposed) throw new DomainRuleViolation("already-decided", "This reward was already decided.");
        reward.Status = RewardStatus.Rejected;
        reward.DecidedBy = by.Trim();
        reward.DecidedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
        return reward;
    }

    /// <summary>The provider's final word on a top-up. Only a delivered reward is thanked by SMS; a failed one goes back to the desk.</summary>
    public async Task ProviderStatusAsync(string requestId, string status, CancellationToken ct)
    {
        var reward = await db.Rewards.FirstOrDefaultAsync(r => r.ProviderRequestId == requestId, ct);
        if (reward is null || reward.Status != RewardStatus.Sent) return;
        reward.ProviderStatus = status;
        if (status == "Success") await DeliveredAsync(reward, ct);
        else if (status == "Failed") reward.Status = RewardStatus.Failed;
        await db.SaveChangesAsync(ct);
    }

    private async Task DeliveredAsync(Reward reward, CancellationToken ct)
    {
        reward.Status = RewardStatus.Delivered;
        var key = reward.Kind == RewardKind.Airtime ? "reward-airtime" : "reward-data";
        var amount = reward.Kind == RewardKind.Airtime ? pack.Money(reward.Amount) : $"{reward.Amount:0} MB";
        await sender.SendAsync(reward.LoopId, reward.PatientRef, key, new Dictionary<string, string> { ["amount"] = amount }, ct);
    }

    /// <summary>Airtime approved since midnight in the market's time zone, whatever its provider status, so a slow callback cannot open the cap again.</summary>
    public async Task<decimal> AirtimeTodayAsync(CancellationToken ct)
    {
        var local = TimeZoneInfo.ConvertTime(clock.GetUtcNow(), pack.Zone);
        var midnight = new DateTimeOffset(local.Date, local.Offset).ToUniversalTime();
        return await db.Rewards.Where(r => r.Kind == RewardKind.Airtime && r.DecidedAt >= midnight && (r.Status == RewardStatus.Sent || r.Status == RewardStatus.Delivered)).SumAsync(r => r.Amount, ct);
    }

    // ---------- Call-backs ----------

    /// <summary>A patient chose "call me back". One open call per patient: pressing 3 twice does not queue two.</summary>
    public async Task QueueCallAsync(string patientRef, Guid? loopId, string channel, CancellationToken ct)
    {
        var open = db.Calls.Local.Any(c => c.PatientRef == patientRef && c.Status is CallStatus.Waiting or CallStatus.Ringing or CallStatus.Connected)
            || await db.Calls.AnyAsync(c => c.PatientRef == patientRef && (c.Status == CallStatus.Waiting || c.Status == CallStatus.Ringing || c.Status == CallStatus.Connected), ct);
        if (!open) db.Calls.Add(new CareCall { PatientRef = patientRef, LoopId = loopId, Channel = channel, RequestedAt = clock.GetUtcNow(), Status = CallStatus.Waiting });
    }

    public async Task<CareCall> DialAsync(Guid id, string by, CancellationToken ct)
    {
        var call = await db.Calls.SingleOrDefaultAsync(c => c.Id == id, ct) ?? throw new DomainRuleViolation("not-found", "No such call.");
        if (call.Status is not (CallStatus.Waiting or CallStatus.Missed)) throw new DomainRuleViolation("not-waiting", "This call is already in progress or done.");
        if (string.IsNullOrWhiteSpace(by)) throw new DomainRuleViolation("name-required", "Say who is calling.");
        call.HandledBy = by.Trim();
        call.CalledAt = clock.GetUtcNow();
        call.Status = CallStatus.Ringing;
        if (at.Value.VoiceEnabled)
        {
            var consent = await db.Consents.AsNoTracking().SingleAsync(c => c.PatientRef == call.PatientRef, ct);
            var result = await gateway.CallAsync(phones.Unprotect(consent.PhoneEncrypted), call.Id.ToString(), ct);
            call.ProviderSessionId = result.ProviderMessageId;
            if (!result.Accepted) call.Status = CallStatus.Missed;
        }

        await db.SaveChangesAsync(ct);
        return call;
    }

    /// <summary>The call ended. No talk time means nobody answered: the patient gets the neutral "we tried to call" SMS.</summary>
    public async Task EndCallAsync(CareCall call, int seconds, CancellationToken ct)
    {
        if (call.Status is CallStatus.Done or CallStatus.Missed) return;
        call.DurationSeconds = seconds;
        call.Status = seconds > 0 ? CallStatus.Done : CallStatus.Missed;
        if (call.Status == CallStatus.Missed) await sender.SendAsync(call.LoopId, call.PatientRef, "call-missed", new Dictionary<string, string> { ["ussd"] = pack.UssdCode }, ct);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>What Africa's Talking says to the patient once they answer: a neutral greeting in their language, then the desk phone.</summary>
    public async Task<string> VoiceXmlAsync(CareCall call, CancellationToken ct)
    {
        var language = (await db.Consents.AsNoTracking().SingleOrDefaultAsync(c => c.PatientRef == call.PatientRef, ct))?.Language ?? pack.DefaultLanguage;
        var greeting = Greeting(language);
        var voice = pack.Voice?.Voices.GetValueOrDefault(language) ?? "en-US-Standard-C";
        var agent = at.Value.AgentNumber ?? "";
        return $"""<?xml version="1.0" encoding="UTF-8"?><Response><Say voice="{Xml(voice)}" playBeep="false">{Xml(greeting)}</Say><Dial phoneNumbers="{Xml(agent)}" record="false" sequential="true" maxDuration="600"/></Response>""";
    }

    public string Greeting(string language) => pack.Voice?.Greeting.GetValueOrDefault(language) ?? pack.Voice?.Greeting.GetValueOrDefault(pack.DefaultLanguage) ?? "";

    private static string Xml(string s) => System.Security.SecurityElement.Escape(s) ?? "";

    // ---------- Chat ----------

    /// <summary>Digits, stars and hashes drive the menu; anything else a patient writes is a chat message for the desk.</summary>
    public static bool IsMenuInput(string text) => MenuInput().IsMatch(text);

    [GeneratedRegex(@"^[0-9*#\s]*$")]
    private static partial Regex MenuInput();

    /// <summary>Stores what the patient wrote, encrypted, and acknowledges it once per half hour so a long message in parts is not answered five times.</summary>
    public async Task ReceiveChatAsync(Consent consent, string text, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var recent = await db.Chats.AnyAsync(c => c.PatientRef == consent.PatientRef && c.Direction == ChatDirection.In && c.CreatedAt >= now.AddMinutes(-30), ct);
        db.Chats.Add(new ChatMessage { PatientRef = consent.PatientRef, Direction = ChatDirection.In, TextEncrypted = chat.Protect(text), CreatedAt = now });
        if (!recent) await sender.SendAsync(null, consent.PatientRef, "chat-received", new Dictionary<string, string>(), ct);
    }

    /// <summary>A desk reply: short, through the consent rules, and never with a word that could reveal care on a shared phone.</summary>
    public async Task ReplyAsync(string patientRef, string text, string by, CancellationToken ct)
    {
        text = text.Trim();
        if (string.IsNullOrWhiteSpace(by)) throw new DomainRuleViolation("name-required", "Say who is replying.");
        if (text.Length is 0 or > ReplyMaxLength) throw new DomainRuleViolation("reply-length", $"A reply is 1 to {ReplyMaxLength} characters.");
        if (pack.RevealingWord(text) is not null) throw new DomainRuleViolation("would-reveal", "That reply names something a shared phone must not show. Ask the patient to call or visit instead.");
        var outcome = await sender.SendAsync(null, patientRef, "staff-reply", new Dictionary<string, string>(), ct, text);
        if (outcome.Outcome != "Sent") throw new DomainRuleViolation("not-sent", $"Not sent: {outcome.Outcome}.");
        db.Chats.Add(new ChatMessage { PatientRef = patientRef, Direction = ChatDirection.Out, TextEncrypted = chat.Protect(text), By = by.Trim(), CreatedAt = clock.GetUtcNow() });
        await db.SaveChangesAsync(ct);
    }

    public string Read(ChatMessage m) => chat.Unprotect(m.TextEncrypted);
}
