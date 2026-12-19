using CareLoop.Markets;
using CareLoop.Messaging.Contracts;
using CareLoop.Messaging.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CareLoop.Messaging.Infrastructure;

/// <summary>
/// The one path a message takes to a patient. Consent first, then an approved template in the patient's language, then
/// the deny list once more, then the gateway. Every refusal is recorded and reported back to the loop, never hidden.
/// </summary>
public sealed class Sender(MessagingDb db, MarketPack pack, TimeProvider clock, ILogger<Sender> logger)
{
    public const string Channel = "sms";

    // Template keys and a country code only: the text, the phone and the patient never become a label.
    private static readonly System.Diagnostics.Metrics.Counter<long> Outcomes =
        new System.Diagnostics.Metrics.Meter("CareLoop.Messaging").CreateCounter<long>("careloop.messages", "{message}", "Patient messages sent or refused by the deny list or consent");

    /// <param name="staffText">A desk reply typed by a person instead of a template; it meets the same consent rules and the same deny list.</param>
    public async Task<ContactAttempted> SendAsync(Guid? loopId, string patientRef, string templateKey, IReadOnlyDictionary<string, string> args, CancellationToken ct, string? staffText = null)
    {
        var now = clock.GetUtcNow();
        // A consent added in this unit of work is not in the database yet; look at the tracked rows first so a first-time welcome is not refused.
        var consent = db.Consents.Local.FirstOrDefault(c => c.PatientRef == patientRef) ?? await db.Consents.SingleOrDefaultAsync(c => c.PatientRef == patientRef, ct);
        var message = new Message { LoopId = loopId, PatientRef = patientRef, TemplateKey = templateKey, Language = consent?.Language ?? pack.DefaultLanguage, Channel = Channel, Status = MessageStatus.Queued, CreatedAt = now };
        db.Messages.Add(message);

        var refusal = consent switch
        {
            null => "NoConsent",
            { Status: ConsentStatus.Withdrawn } => "OptedOut",
            { Status: ConsentStatus.PendingNumberConfirmation } => "NumberUnconfirmed",
            { DisclosureRecorded: false, BirthYear: { } y } when now.Year - y < pack.AgeOfConsent => "DisclosureNotRecorded",
            _ => null,
        };
        if (refusal is null && templateKey != "sign-in-code" && consent!.DisclosureRecorded == false && consent.BirthYear is null)
        {
            // Age unknown and disclosure not recorded: treat as a shared phone until the clinic says otherwise (EC-MSG-06).
            refusal = "DisclosureNotRecorded";
        }

        string text;
        try
        {
            text = staffText ?? pack.Render(templateKey, message.Language, args);
        }
        catch (Exception e) when (e is KeyNotFoundException or ArgumentException)
        {
            refusal ??= "TemplateError";
            text = "";
        }

        if (refusal is null && pack.RevealingWord(text) is { } word)
        {
            // Belt and braces: the market tests already prove every template clean; a runtime argument could still leak.
            refusal = "WouldReveal";
            logger.LogError("Template {Template} with its arguments would reveal a deny-listed word; refused", templateKey);
        }

        if (refusal is not null)
        {
            message.Status = MessageStatus.Refused;
            message.RefusedBecause = refusal;
            Outcomes.Add(1, new("outcome", "refused"), new("template", templateKey), new("market", pack.Code));
            logger.LogInformation("Message {MessageId} for loop {LoopId} refused: {Reason}", message.Id, loopId, refusal);
            return new ContactAttempted(loopId ?? Guid.Empty, patientRef, refusal, Channel);
        }

        Deliver(message, consent!.PhoneHash, text, now);
        return new ContactAttempted(loopId ?? Guid.Empty, patientRef, "Sent", Channel);
    }

    /// <summary>Hands the text to the fake gateway. A real gateway adapter would replace only this method.</summary>
    public void Deliver(Message message, string phoneHash, string text, DateTimeOffset now)
    {
        message.Status = MessageStatus.Sent;
        message.Attempts++;
        Outcomes.Add(1, new("outcome", "sent"), new("template", message.TemplateKey), new("market", pack.Code));
        db.Gateway.Add(new GatewayOutbox { MessageId = message.Id, PhoneHash = phoneHash, Text = text, SentAt = now });
    }

    /// <summary>A delivery receipt. Not delivered: one retry, then the loop goes to a person (EC-MSG-03).</summary>
    public async Task<ContactAttempted?> ReceiptAsync(Guid messageId, bool delivered, CancellationToken ct)
    {
        var message = await db.Messages.SingleOrDefaultAsync(m => m.Id == messageId, ct);
        if (message is null || message.Status is MessageStatus.Delivered or MessageStatus.Failed) return null;
        var now = clock.GetUtcNow();
        if (delivered)
        {
            message.Status = MessageStatus.Delivered;
            message.DeliveredAt = now;
            return new ContactAttempted(message.LoopId ?? Guid.Empty, message.PatientRef, "Delivered", Channel);
        }

        if (message.Attempts < 2)
        {
            var last = await db.Gateway.Where(g => g.MessageId == messageId).OrderByDescending(g => g.SentAt).FirstAsync(ct);
            Deliver(message, last.PhoneHash, last.Text, now);
            return null;
        }

        message.Status = MessageStatus.Failed;
        return new ContactAttempted(message.LoopId ?? Guid.Empty, message.PatientRef, "Undeliverable", Channel);
    }
}
