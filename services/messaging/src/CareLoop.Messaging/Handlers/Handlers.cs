using CareLoop.Messaging.Contracts;
using CareLoop.Messaging.Domain;
using CareLoop.Messaging.Infrastructure;
using CareLoop.Platform.Messaging;
using Microsoft.EntityFrameworkCore;
using Wolverine;

namespace CareLoop.Messaging.Handlers;

public static class ContactRequestedHandler
{
    /// <summary>The same request twice sends one message (EC-SVC-02): the inbox claim runs before the send.</summary>
    public static async Task<OutgoingMessages> Handle(ContactRequested m, MessagingDb db, Sender sender, CancellationToken ct)
    {
        var outgoing = new OutgoingMessages();
        if (!await db.TryClaimAsync(m, nameof(ContactRequestedHandler), ct)) return outgoing;
        outgoing.Add(await sender.SendAsync(m.LoopId, m.PatientRef, m.TemplateKey, m.Args, ct));
        return outgoing;
    }
}

public static class PatientDeceasedHandler
{
    /// <summary>Every message stops at once (EC-LOOP-04).</summary>
    public static async Task Handle(PatientDeceased m, MessagingDb db, TimeProvider clock, CancellationToken ct)
    {
        if (!await db.TryClaimAsync(m, nameof(PatientDeceasedHandler), ct)) return;
        if (await db.Consents.SingleOrDefaultAsync(c => c.PatientRef == m.PatientRef, ct) is { } consent)
        {
            consent.Status = ConsentStatus.Withdrawn;
            consent.UpdatedAt = clock.GetUtcNow();
        }

        foreach (var queued in await db.Messages.Where(x => x.PatientRef == m.PatientRef && x.Status == MessageStatus.Queued).ToListAsync(ct))
        {
            queued.Status = MessageStatus.Refused;
            queued.RefusedBecause = "Deceased";
        }
    }
}

public static class LoopClosedHandler
{
    public const string Rule = "rule: loop closed with evidence";

    /// <summary>A loop closed with evidence because care was given earns the patient a proposed airtime thank-you; a person
    /// approves it with a code (EC-MSG-016). A death, a duplicate or a data error earns nothing (issue #19).</summary>
    public static async Task Handle(LoopClosed m, MessagingDb db, CareDesk desk, CancellationToken ct)
    {
        if (!await db.TryClaimAsync(m, nameof(LoopClosedHandler), ct)) return;
        if (string.IsNullOrWhiteSpace(m.EvidenceRef) || m.Reason is not ("Seen" or "Transferred")) return;
        await desk.ProposeRewardAsync(m.LoopId, m.PatientRef, RewardKind.Airtime, Rule, ct);
    }
}
