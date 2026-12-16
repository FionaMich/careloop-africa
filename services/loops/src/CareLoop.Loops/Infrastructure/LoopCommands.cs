using CareLoop.Loops.Contracts;
using CareLoop.Loops.Domain;
using CareLoop.Markets;
using CareLoop.Platform;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CareLoop.Loops.Infrastructure;

/// <summary>
/// The writes handlers and endpoints share. Everything returns the events to publish; the caller commits them with
/// the row changes through the outbox, so an event exists if and only if the change committed.
/// </summary>
public sealed class LoopCommands(LoopsDb db, MarketPack pack, TimeProvider clock, ILogger<LoopCommands> logger)
{
    public async Task<LoopRules> RulesAsync(CancellationToken ct)
    {
        var rows = await db.Rules.AsNoTracking().ToDictionaryAsync(r => r.Key, r => r.Value, ct);
        var defaults = LoopRules.DefaultsFrom(pack);
        foreach (var (k, v) in defaults)
        {
            rows.TryAdd(k, v);
        }

        return new LoopRules(rows);
    }

    /// <summary>Idempotent: the same source twice is one loop (EC-LOOP-01). A closure that arrived first is applied at once (EC-LOOP-02).</summary>
    public async Task<(Loop? Loop, List<object> Events)> OpenAsync(string? patientRef, string? communityRef, Candidate c, string sourceRef, DateTimeOffset recordedAt, CancellationToken ct)
    {
        var events = new List<object>();
        if (await db.Loops.AnyAsync(l => l.SourceRef == sourceRef && l.Type == c.Type, ct))
        {
            return (null, events);
        }

        var now = clock.GetUtcNow();
        if ((now - recordedAt).Duration() > TimeSpan.FromMinutes(5))
        {
            // The record's own time wins; the skew is logged so a wrong server clock is visible (EC-OPS-04).
            logger.LogWarning("Clock skew: record time differs from server time by {SkewMinutes} minutes for loop type {Type}", (int)(now - recordedAt).TotalMinutes, c.Type);
        }

        var (first, _, contact, escalate, closeBy) = LoopRules.Timing(pack, c.Type);
        var loop = Loop.Open(patientRef, communityRef, c.Type, c.ReasonCode, c.TriggerValue, sourceRef, first, recordedAt, contact, escalate, closeBy, pack.Code, now);
        db.Loops.Add(loop);

        if (await db.PendingClosures.FindAsync([sourceRef], ct) is { } pending)
        {
            loop.Close(pending.Reason, pending.EvidenceRef, now, "community");
            db.PendingClosures.Remove(pending);
            events.Add(new LoopClosed(loop.Id, loop.PatientRef ?? "", loop.Type.ToString(), pending.Reason.ToString(), pending.EvidenceRef));
            return (loop, events);
        }

        events.Add(new LoopOpened(loop.Id, loop.PatientRef, loop.Type.ToString(), loop.SeverityRank, loop.OwnerRole.ToString(), loop.ReasonCode, loop.FirstContactDueAt));
        if (loop.Status == LoopStatus.Open)
        {
            events.AddRange(FirstContact(loop, now));
        }

        return (loop, events);
    }

    /// <summary>The first move for a new loop: a neutral message for most types; a data error stays with the clinician.</summary>
    public IEnumerable<object> FirstContact(Loop loop, DateTimeOffset now)
    {
        if (loop.Type == LoopType.DataError || loop.PatientRef is null)
        {
            yield break;
        }

        if (loop.ContactWouldBeStale(now))
        {
            // Catch-up after an outage: no stale reminder, straight to a person (EC-OPS-01).
            loop.HandToCommunity(now, "found after its close-by date during catch-up");
            yield return new CommunityTaskRequested(loop.Id, loop.PatientRef, loop.Type.ToString(), loop.ReasonCode, "stale-on-catch-up");
            yield break;
        }

        if (loop.OwnerRole == OwnerRole.Community)
        {
            yield return new CommunityTaskRequested(loop.Id, loop.PatientRef, loop.Type.ToString(), loop.ReasonCode, "first-owner");
            yield break;
        }

        yield return new ContactRequested(loop.Id, loop.PatientRef, "clinic-wants-to-see-you", new Dictionary<string, string> { ["ussd"] = pack.UssdCode });
    }

    public async Task<List<object>> CloseAllAsync(string patientRef, CloseReason reason, string? evidenceRef, Func<Loop, bool> which, string by, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var events = new List<object>();
        foreach (var loop in await db.Loops.Where(l => l.PatientRef == patientRef && l.Status != LoopStatus.Closed).ToListAsync(ct))
        {
            if (!which(loop)) continue;
            loop.Close(reason, evidenceRef, now, by);
            events.Add(new LoopClosed(loop.Id, patientRef, loop.Type.ToString(), reason.ToString(), evidenceRef));
        }

        return events;
    }

    public async Task<Loop> RequireAsync(Guid id, CancellationToken ct) =>
        await db.Loops.SingleOrDefaultAsync(l => l.Id == id, ct) ?? throw new DomainRuleViolation("loop-not-found", "No such loop.");

    public async Task<List<object>> EscalateDueAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var events = new List<object>();
        var due = await db.Loops.Where(l => (l.Status == LoopStatus.Open || l.Status == LoopStatus.Contacted) && l.EscalateAt <= now).ToListAsync(ct);
        foreach (var loop in due)
        {
            var (_, next, _, escalate, _) = LoopRules.Timing(pack, loop.Type);
            var from = loop.OwnerRole;
            loop.Escalate(next, escalate, now, "no evidence of closure by the deadline");
            events.Add(new LoopEscalated(loop.Id, loop.PatientRef!, loop.Type.ToString(), from.ToString(), next.ToString()));
            if (next == OwnerRole.Community)
            {
                events.Add(new CommunityTaskRequested(loop.Id, loop.PatientRef!, loop.Type.ToString(), loop.ReasonCode, "escalated"));
            }
        }

        return events;
    }

    /// <summary>Return visits and refills: when the expected date passes with no encounter, a missed-visit or missed-refill loop opens.</summary>
    public async Task<List<object>> OpenMissedAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var events = new List<object>();
        foreach (var x in await db.Expectations.Where(x => !x.LoopOpened && x.SatisfiedAt == null).ToListAsync(ct))
        {
            var (_, _, contact, _, _) = LoopRules.Timing(pack, x.Kind);
            if (x.DueAt + contact > now) continue;
            x.LoopOpened = true;
            var (_, e) = await OpenAsync(x.PatientRef, null, new Candidate(x.Kind, x.Kind == LoopType.MissedVisit ? "visit-missed" : "refill-missed", x.DueAt.ToString("yyyy-MM-dd")), x.SourceRef, x.DueAt, ct);
            events.AddRange(e);
        }

        return events;
    }
}
