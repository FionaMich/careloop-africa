using CareLoop.Markets;
using CareLoop.Messaging.Domain;
using CareLoop.Messaging.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CareLoop.Messaging.Api;

public sealed record Actor(string By);
public sealed record Approve(string By, string? Code);
public sealed record DraftCampaign(string TemplateKey, string Day, string By);
public sealed record Reply(string By, string Text);
public sealed record EndCall(int Seconds);

/// <summary>
/// The care desk API behind the /care console: campaigns, airtime and data thanks, call-backs, chat, the delivery log and
/// step-up codes. Responses carry patient references and statuses, never a phone number; chat text is shown only here.
/// </summary>
public static class CareApi
{
    public static RouteGroupBuilder MapCareApi(this RouteGroupBuilder v1)
    {
        var care = v1.MapGroup("/care");
        care.MapGet("/overview", Overview);
        care.MapGet("/templates", (MarketPack pack) => Results.Ok(pack.Templates.Keys.Where(k => k.StartsWith("campaign-", StringComparison.Ordinal))
            .Select(k => new { key = k, preview = pack.Render(k, pack.DefaultLanguage, new Dictionary<string, string> { ["day"] = "{day}" }) })));

        care.MapGet("/campaigns", async (MessagingDb db, CancellationToken ct) => Results.Ok(await db.Campaigns.AsNoTracking().OrderByDescending(c => c.CreatedAt).Take(30).ToListAsync(ct)));
        care.MapPost("/campaigns", async (DraftCampaign r, CareDesk desk, CancellationToken ct) => Results.Ok(await desk.DraftCampaignAsync(r.TemplateKey, r.Day, r.By, ct)));
        care.MapPost("/campaigns/{id:guid}/code", async (Guid id, CareDesk desk, CancellationToken ct) => { await desk.RequestCodeAsync($"campaign:{id}", ct); return Results.Accepted(); });
        care.MapPost("/campaigns/{id:guid}/approve", async (Guid id, Approve r, CareDesk desk, CancellationToken ct) => Results.Ok(await desk.ApproveCampaignAsync(id, r.By, r.Code, ct)));
        care.MapPost("/campaigns/{id:guid}/reject", async (Guid id, Actor r, CareDesk desk, CancellationToken ct) => Results.Ok(await desk.RejectCampaignAsync(id, r.By, ct)));

        care.MapGet("/rewards", async (MessagingDb db, CareDesk desk, MarketPack pack, CancellationToken ct) => Results.Ok(new
        {
            today = await desk.AirtimeTodayAsync(ct), cap = pack.Rewards?.AirtimeDailyCap, currency = pack.Rewards?.Currency,
            items = await db.Rewards.AsNoTracking().OrderByDescending(r => r.CreatedAt).Take(40).ToListAsync(ct),
        }));
        care.MapPost("/rewards/{id:guid}/code", async (Guid id, CareDesk desk, CancellationToken ct) => { await desk.RequestCodeAsync($"reward:{id}", ct); return Results.Accepted(); });
        care.MapPost("/rewards/{id:guid}/approve", async (Guid id, Approve r, CareDesk desk, CancellationToken ct) => Results.Ok(await desk.ApproveRewardAsync(id, r.By, r.Code, ct)));
        care.MapPost("/rewards/{id:guid}/reject", async (Guid id, Actor r, CareDesk desk, CancellationToken ct) => Results.Ok(await desk.RejectRewardAsync(id, r.By, ct)));
        care.MapPost("/rewards/{id:guid}/data", async (Guid id, Actor r, MessagingDb db, CareDesk desk, CancellationToken ct) =>
        {
            var airtime = await db.Rewards.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
            if (airtime is null) return Results.NotFound();
            var data = await desk.ProposeRewardAsync(airtime.LoopId, airtime.PatientRef, RewardKind.Data, r.By, ct);
            await db.SaveChangesAsync(ct);
            return data is null ? Results.Conflict(new { reason = "no-consent" }) : Results.Ok(data);
        });

        care.MapGet("/calls", async (MessagingDb db, CancellationToken ct) => Results.Ok(await db.Calls.AsNoTracking().OrderByDescending(c => c.RequestedAt).Take(40).ToListAsync(ct)));
        care.MapPost("/calls/{id:guid}/dial", async (Guid id, Actor r, CareDesk desk, CancellationToken ct) => Results.Ok(await desk.DialAsync(id, r.By, ct)));
        care.MapPost("/calls/{id:guid}/end", async (Guid id, EndCall r, MessagingDb db, CareDesk desk, CancellationToken ct) =>
        {
            var call = await db.Calls.SingleOrDefaultAsync(c => c.Id == id, ct);
            if (call is null) return Results.NotFound();
            await desk.EndCallAsync(call, Math.Max(0, r.Seconds), ct);
            return Results.Ok(call);
        });

        care.MapGet("/chats", async (MessagingDb db, CareDesk desk, CancellationToken ct) =>
        {
            var rows = await db.Chats.AsNoTracking().OrderByDescending(c => c.CreatedAt).Take(200).ToListAsync(ct);
            return Results.Ok(rows.GroupBy(c => c.PatientRef).Select(g => new
            {
                patientRef = g.Key,
                last = g.First().CreatedAt,
                waiting = g.First().Direction == ChatDirection.In,
                messages = g.OrderBy(m => m.CreatedAt).Select(m => new { direction = m.Direction.ToString(), text = desk.Read(m), m.By, at = m.CreatedAt }),
            }));
        });
        care.MapPost("/chats/{patientRef}/reply", async (string patientRef, Reply r, CareDesk desk, CancellationToken ct) => { await desk.ReplyAsync(patientRef, r.Text, r.By, ct); return Results.Ok(); });

        care.MapGet("/notifications", async (MessagingDb db, CancellationToken ct) =>
        {
            var messages = await db.Messages.AsNoTracking().OrderByDescending(m => m.CreatedAt).Take(20).ToListAsync(ct);
            var ids = messages.Select(m => m.Id).ToList();
            var provider = await db.Gateway.AsNoTracking().Where(g => ids.Contains(g.MessageId)).GroupBy(g => g.MessageId).Select(g => new { g.Key, status = g.Max(x => x.ProviderStatus) }).ToDictionaryAsync(x => x.Key, x => x.status, ct);
            return Results.Ok(messages.Select(m => new { m.Id, m.PatientRef, m.TemplateKey, m.Language, status = m.Status.ToString(), m.RefusedBecause, m.Attempts, m.CreatedAt, provider = provider.GetValueOrDefault(m.Id) }));
        });
        return v1;
    }

    private static async Task<IResult> Overview(MessagingDb db, MarketPack pack, IOptions<AfricasTalkingOptions> at, CareDesk desk, TimeProvider clock, CancellationToken ct)
    {
        var since = clock.GetUtcNow().AddDays(-7);
        var o = at.Value;
        return Results.Ok(new
        {
            market = new { pack.Code, pack.Country, pack.UssdCode, currency = pack.Rewards?.Currency },
            gateway = o.Enabled ? new { mode = "africastalking", host = new Uri(o.BaseUrl).Host, o.Username, voice = o.VoiceEnabled } : new { mode = "fake", host = "simulator", Username = "-", voice = false },
            optedIn = await db.Consents.CountAsync(c => c.CampaignsAllowed && c.Status == ConsentStatus.Given, ct),
            consents = await db.Consents.CountAsync(c => c.Status == ConsentStatus.Given, ct),
            sent7d = await db.Messages.CountAsync(m => m.CreatedAt >= since && (m.Status == MessageStatus.Sent || m.Status == MessageStatus.Delivered), ct),
            delivered7d = await db.Messages.CountAsync(m => m.CreatedAt >= since && m.Status == MessageStatus.Delivered, ct),
            refused7d = await db.Messages.CountAsync(m => m.CreatedAt >= since && m.Status == MessageStatus.Refused, ct),
            callsWaiting = await db.Calls.CountAsync(c => c.Status == CallStatus.Waiting || c.Status == CallStatus.Missed, ct),
            chatsWaiting = (await db.Chats.AsNoTracking().GroupBy(c => c.PatientRef).Select(g => g.OrderByDescending(x => x.CreatedAt).First().Direction).ToListAsync(ct)).Count(d => d == ChatDirection.In),
            rewardsProposed = await db.Rewards.CountAsync(r => r.Status == RewardStatus.Proposed, ct),
            airtimeToday = await desk.AirtimeTodayAsync(ct),
            airtimeCap = pack.Rewards?.AirtimeDailyCap,
            codesLastHour = await db.ApprovalCodes.CountAsync(a => a.CreatedAt >= clock.GetUtcNow().AddHours(-1), ct),
        });
    }
}
