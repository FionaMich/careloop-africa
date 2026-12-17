using System.Net;
using System.Text;
using CareLoop.Loops.Domain;
using CareLoop.Loops.Infrastructure;
using CareLoop.Markets;
using Microsoft.EntityFrameworkCore;

namespace CareLoop.Loops.Api;

/// <summary>
/// The facility worklist as one server-rendered page, for the demo and the README screenshots. The OpenMRS 3 chart
/// panel in apps/o3-open-loops reads the same JSON. Server-rendered on purpose: it works on the facility's oldest laptop.
/// </summary>
public static class WorklistPage
{
    public static void MapWorklistPage(this WebApplication app) =>
        app.MapGet("/worklist", async (LoopsDb db, MarketPack pack, TimeProvider clock, CancellationToken ct) =>
        {
            var open = await db.Loops.AsNoTracking().Where(l => l.Status != LoopStatus.Closed && l.PatientRef != null).OrderBy(l => l.SeverityRank).ThenBy(l => l.FirstContactDueAt).ToListAsync(ct);
            var now = clock.GetUtcNow();
            var sb = new StringBuilder();
            sb.Append($$"""
                <!doctype html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
                <title>Open loops: facility worklist</title>
                <style>
                :root{--paper:#F7F1E8;--surface:#fff;--ink:#1E2340;--muted:#5A5F78;--clay:#A4472A;--ochre:#E0A23B;--urgent:#B3261E;--line:#E6DED2}
                *{box-sizing:border-box}body{margin:0;background:var(--paper);color:var(--ink);font:17px/1.45 "Noto Sans",system-ui,sans-serif}
                header{padding:28px 32px 8px;display:flex;align-items:baseline;gap:16px;flex-wrap:wrap}h1{margin:0;font-size:28px;letter-spacing:-.4px}
                .syn{color:var(--clay);font-weight:700;font-size:14px}.sub{color:var(--muted);font-size:14px}
                main{padding:8px 32px 48px;display:grid;gap:14px;max-width:1100px}
                .row{background:var(--surface);border:1px solid var(--line);border-radius:20px;padding:18px 20px;display:grid;grid-template-columns:100px 1fr;gap:16px;align-items:start}
                .sev{font-size:13px;font-weight:700;padding:6px 10px;border-radius:999px;text-align:center}.s1{background:#FBE3E0;color:var(--urgent)}.s2{background:#FBEFD2;color:#7A4D00}.s3{background:#E6EAF4;color:#3A4A7A}.s4{background:#EEE;color:#555}
                .pt{font-weight:700}.loop{display:grid;grid-template-columns:1.4fr 1fr 1fr 1fr;gap:10px;padding:10px 0;border-top:1px solid var(--line);font-size:15px}
                .loop:first-of-type{border-top:0}.why{color:var(--ink)}.k{color:var(--muted);font-size:12px;display:block}.due.late{color:var(--urgent);font-weight:700}
                .steps{color:var(--muted);font-size:13px;margin:4px 0 0;padding-left:18px}footer{padding:0 32px 32px;color:var(--muted);font-size:13px}
                </style></head><body>
                <header><h1>Open loops</h1><span class="syn">Synthetic data</span><span class="sub">{{WebUtility.HtmlEncode(pack.Country)}} · {{WebUtility.HtmlEncode(pack.Record)}} · sorted by urgency, then deadline · {{now.ToOffset(pack.Zone.GetUtcOffset(now)):HH:mm}} local</span></header><main>
                """);
            if (open.Count == 0)
            {
                sb.Append("<p class=\"sub\">No open loops. Every loop is closed with evidence.</p>");
            }

            foreach (var group in open.GroupBy(l => l.PatientRef!))
            {
                var sev = group.Min(l => l.SeverityRank);
                sb.Append($"<section class=\"row\"><div><span class=\"sev s{sev}\">{Label(sev)}</span></div><div><div class=\"pt\">Patient {WebUtility.HtmlEncode(Short(group.Key))}</div>");
                foreach (var l in group.OrderBy(l => l.SeverityRank))
                {
                    var due = l.Status == LoopStatus.Open ? l.FirstContactDueAt : l.EscalateAt;
                    var late = due < now;
                    sb.Append($"<div class=\"loop\"><div><span class=\"k\">Why</span><span class=\"why\">{WebUtility.HtmlEncode(Why(l))}</span></div>")
                      .Append($"<div><span class=\"k\">Owner</span>{WebUtility.HtmlEncode(l.OwnerRole == OwnerRole.Community ? pack.CommunityWorkerTitle : l.OwnerRole.ToString())}</div>")
                      .Append($"<div><span class=\"k\">Status</span>{l.Status}{(l.ChosenDay is { } d ? $", {d:ddd d MMM}" : "")}</div>")
                      .Append($"<div><span class=\"k\">{(l.Status == LoopStatus.Open ? "First contact by" : "Escalates")}</span><span class=\"due{(late ? " late" : "")}\">{due.ToOffset(pack.Zone.GetUtcOffset(due)):ddd d MMM HH:mm}</span></div></div>");
                    sb.Append("<ul class=\"steps\">");
                    foreach (var s in l.Steps.TakeLast(3))
                    {
                        sb.Append($"<li>{s.At.ToOffset(pack.Zone.GetUtcOffset(s.At)):d MMM HH:mm} {WebUtility.HtmlEncode(s.What)}</li>");
                    }

                    sb.Append("</ul>");
                }

                sb.Append("</div></section>");
            }

            sb.Append($"</main><footer>Rules decide every flag ({WebUtility.HtmlEncode(pack.Thresholds.BloodPressure.Source)}). Patients are shown by record id only; names stay in {WebUtility.HtmlEncode(pack.Record)}. Timers run in {WebUtility.HtmlEncode(pack.TimeZone)}.</footer></body></html>");
            return Results.Content(sb.ToString(), "text/html; charset=utf-8");
        });

    private static string Label(int sev) => sev switch { 1 => "Emergency", 2 => "Urgent", 3 => "Soon", _ => "Review" };

    /// <summary>A facility number is shown whole; a long opaque id (an OpenMRS uuid) is cut to its first block.</summary>
    private static string Short(string patientRef) => patientRef.Length > 16 ? patientRef[..8] : patientRef;

    public static string Why(Loop l) => l.Type switch
    {
        LoopType.RedFlagBp => $"Severe reading {l.TriggerValue}; needs same-day review",
        LoopType.AbnormalBp => $"Blood pressure {l.TriggerValue} above target",
        LoopType.AbnormalGlucose => $"Glucose {l.TriggerValue} above target",
        LoopType.HighViralLoad => $"Viral load {l.TriggerValue}, above threshold; adherence counselling due",
        LoopType.MissedVisit => $"Return visit on {l.TriggerValue} missed",
        LoopType.MissedRefill => $"Refill expected by {l.TriggerValue} not collected",
        LoopType.Referral => $"Community referral: {l.ReasonCode}" + (l.TriggerValue is "referral" or "community-referral" ? "" : $" ({l.TriggerValue})"),
        _ => $"Possible data error: {l.TriggerValue} recorded",
    };
}
