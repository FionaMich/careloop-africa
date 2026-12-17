using System.Net;
using System.Text;
using CareLoop.Loops.Domain;
using CareLoop.Loops.Infrastructure;
using CareLoop.Markets;
using Microsoft.EntityFrameworkCore;

namespace CareLoop.Loops.Api;

/// <summary>
/// The facility worklist as one server-rendered page, for the demo and the README screenshots. The OpenMRS 3 chart
/// panel in apps/o3-open-loops reads the same JSON. Server-rendered on purpose: it works on the facility's oldest laptop,
/// and the only script is the filter chips. Same tokens as the patient app (apps/design-tokens): clay and ink.
/// </summary>
public static class WorklistPage
{
    public static void MapWorklistPage(this WebApplication app) =>
        app.MapGet("/worklist", async (LoopsDb db, MarketPack pack, TimeProvider clock, CancellationToken ct) =>
        {
            var open = await db.Loops.AsNoTracking().Where(l => l.Status != LoopStatus.Closed && l.PatientRef != null).OrderBy(l => l.SeverityRank).ThenBy(l => l.FirstContactDueAt).ToListAsync(ct);
            var now = clock.GetUtcNow();
            var local = now.ToOffset(pack.Zone.GetUtcOffset(now));
            var groups = open.GroupBy(l => l.PatientRef!).ToList();
            int Count(int sev) => groups.Count(g => g.Min(l => l.SeverityRank) == sev);
            var late = open.Count(l => Due(l) < now);
            var contacted = open.Count(l => l.Status is LoopStatus.Contacted or LoopStatus.Scheduled or LoopStatus.Escalated);

            var sb = new StringBuilder();
            sb.Append($$"""
                <!doctype html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
                <title>Open loops: facility worklist</title>
                <style>
                :root{--paper:#F7F1E8;--surface:#fff;--ink:#1E2340;--ink-deep:#161A30;--muted:#5A5F78;--on-ink:#F7F1E8;--on-ink-muted:#C9C4D6;--clay:#A4472A;--clay-tint:#F6E3DA;--ochre:#E0A23B;--ochre-tint:#FBEFD2;--on-ochre:#6B4300;--urgent:#B3261E;--urgent-tint:#FBE3E0;--ok:#2F6B4F;--ok-tint:#E3EFE8;--line:#E4DCCF;--line-strong:#CFC6B6}
                *{box-sizing:border-box}html{background:var(--paper)}body{margin:0;background:var(--paper);color:var(--ink);font:16px/1.5 "Noto Sans",system-ui,sans-serif;-webkit-font-smoothing:antialiased}
                .serif{font-family:"Noto Serif Display","Noto Serif",Georgia,serif;font-weight:700;letter-spacing:-.01em}
                .eyebrow{font-size:12px;font-weight:700;letter-spacing:.12em;text-transform:uppercase;color:var(--muted)}
                header{background:var(--ink);color:var(--on-ink);padding:28px 40px 32px;border-radius:0 0 32px 32px}
                .top{display:flex;justify-content:space-between;align-items:center;gap:16px;flex-wrap:wrap}.brand{display:flex;align-items:center;gap:10px;font-weight:700}.brand i{width:28px;height:28px;border-radius:8px;background:var(--clay);display:inline-block}
                header .eyebrow{color:var(--on-ink-muted)}h1{margin:14px 0 6px;font-size:40px;line-height:1.1}.lede{margin:0;color:var(--on-ink-muted);font-size:16px;max-width:60ch}
                .stats{display:grid;grid-template-columns:repeat(auto-fit,minmax(130px,1fr));gap:12px;margin-top:22px}
                .stat{background:rgba(247,241,232,.08);border:1px solid rgba(247,241,232,.14);border-radius:16px;padding:12px 14px}.stat b{display:block;font-size:30px;line-height:1.1;font-variant-numeric:tabular-nums}.stat span{font-size:12px;color:var(--on-ink-muted);letter-spacing:.08em;text-transform:uppercase;font-weight:700}
                .stat.s1 b{color:#F5B5AE}.stat.s2 b{color:#F3D28F}.stat.late b{color:#F5B5AE}
                main{padding:22px 40px 48px;max-width:1180px;display:grid;gap:14px}
                .filters{display:flex;gap:8px;flex-wrap:wrap;align-items:center}.filters .eyebrow{margin-right:6px}
                .chip{border:1px solid var(--line-strong);background:var(--surface);color:var(--ink);border-radius:999px;padding:7px 14px;font:inherit;font-size:14px;font-weight:700;cursor:pointer}.chip[aria-pressed=true]{background:var(--ink);color:var(--on-ink);border-color:var(--ink)}
                .card{background:var(--surface);border:1px solid var(--line);border-left:6px solid var(--line);border-radius:20px;padding:18px 22px;display:grid;gap:12px}
                .card.s1{border-left-color:var(--urgent)}.card.s2{border-left-color:var(--ochre)}.card.s3{border-left-color:var(--ink)}.card.hide{display:none}
                .head{display:flex;align-items:center;gap:12px;flex-wrap:wrap}.pt{font-size:20px}.pt small{color:var(--muted);font-size:13px;font-weight:400;margin-left:8px}
                .pill{display:inline-flex;align-items:center;gap:6px;border-radius:999px;padding:5px 11px;font-size:13px;font-weight:700;background:var(--paper)}
                .pill.s1{background:var(--urgent-tint);color:var(--urgent)}.pill.s2{background:var(--ochre-tint);color:var(--on-ochre)}.pill.s3{background:#E6EAF4;color:#3A4A7A}.pill.s4{background:#EEE;color:#555}
                .pill.ok{background:var(--ok-tint);color:var(--ok)}.pill.clay{background:var(--clay-tint);color:var(--clay)}.pill.late{background:var(--urgent-tint);color:var(--urgent)}
                .loop{display:grid;grid-template-columns:1.5fr .9fr .9fr 1fr;gap:14px;padding:14px 0 4px;border-top:1px solid var(--line)}.loop:first-of-type{border-top:0;padding-top:4px}
                .k{display:block;font-size:11px;font-weight:700;letter-spacing:.1em;text-transform:uppercase;color:var(--muted);margin-bottom:4px}.why{font-weight:700;font-size:17px;line-height:1.35}.v{font-size:15px}
                .due{font-variant-numeric:tabular-nums}.due.late{color:var(--urgent);font-weight:700}
                .steps{display:flex;gap:0;margin:8px 0 10px;padding:0;list-style:none;flex-wrap:wrap}.steps li{position:relative;padding:0 22px 0 18px;font-size:13px;color:var(--muted);white-space:nowrap}
                .steps li::before{content:"";position:absolute;left:0;top:6px;width:10px;height:10px;border-radius:50%;background:var(--ok)}.steps li.next::before{background:var(--surface);border:2px solid var(--line-strong);width:8px;height:8px;top:5px}
                .steps li:not(:last-child)::after{content:"";position:absolute;right:4px;top:10px;width:14px;height:2px;background:var(--line)}.steps time{display:block;color:var(--ink);font-weight:700}
                .empty{padding:40px;text-align:center;color:var(--muted)}footer{padding:0 40px 40px;color:var(--muted);font-size:13px;max-width:1180px}
                @media (max-width:760px){header,main,footer{padding-left:18px;padding-right:18px}.loop{grid-template-columns:1fr 1fr}h1{font-size:32px} }
                </style></head><body>
                <header>
                  <div class="top"><div class="brand"><i></i>CareLoop Africa</div><span class="eyebrow">Synthetic data · {{WebUtility.HtmlEncode(pack.Country)}} · {{WebUtility.HtmlEncode(pack.Record)}} · {{local:ddd d MMM, HH:mm}} local</span></div>
                  <h1 class="serif">Open loops</h1>
                  <p class="lede">Every result, referral, missed visit and missed refill that still needs a person, with its owner and its deadline. Sorted by urgency, then by what is due first.</p>
                  <div class="stats">
                    <div class="stat s1"><b>{{Count(1)}}</b><span>Emergency</span></div><div class="stat s2"><b>{{Count(2)}}</b><span>Urgent</span></div><div class="stat"><b>{{Count(3) + Count(4)}}</b><span>Soon or review</span></div>
                    <div class="stat"><b>{{groups.Count}}</b><span>Patients</span></div><div class="stat"><b>{{contacted}}</b><span>Contacted</span></div><div class="stat late"><b>{{late}}</b><span>Past deadline</span></div>
                  </div>
                </header><main>
                <div class="filters" role="group" aria-label="Filter by owner"><span class="eyebrow">Show</span>
                  <button class="chip" data-f="" aria-pressed="true">All</button><button class="chip" data-f="Clinician" aria-pressed="false">Clinician</button><button class="chip" data-f="Nurse" aria-pressed="false">Nurse</button><button class="chip" data-f="Community" aria-pressed="false">{{WebUtility.HtmlEncode(pack.CommunityWorkerTitle)}}</button><button class="chip" data-f="late" aria-pressed="false">Past deadline</button>
                </div>
                """);
            if (open.Count == 0)
            {
                sb.Append("<div class=\"card\"><p class=\"empty\">No open loops. Every loop is closed with evidence.</p></div>");
            }

            foreach (var group in groups)
            {
                var sev = group.Min(l => l.SeverityRank);
                var owners = string.Join(' ', group.Select(l => l.OwnerRole.ToString()).Distinct());
                var anyLate = group.Any(l => Due(l) < now);
                sb.Append($"<section class=\"card s{sev}\" data-owners=\"{owners}\" data-late=\"{(anyLate ? 1 : 0)}\"><div class=\"head\"><span class=\"pill s{sev}\">{Label(sev)}</span><span class=\"pt serif\">{WebUtility.HtmlEncode(Short(group.Key))}<small>{group.Count()} open loop{(group.Count() == 1 ? "" : "s")}</small></span>");
                if (anyLate) sb.Append("<span class=\"pill late\">Past deadline</span>");
                sb.Append("</div>");
                foreach (var l in group.OrderBy(l => l.SeverityRank))
                {
                    var due = Due(l);
                    var isLate = due < now;
                    var status = l.Status + (l.ChosenDay is { } d ? $", {d:ddd d MMM}" : "");
                    var statusClass = l.Status is LoopStatus.Scheduled ? "ok" : l.Status is LoopStatus.Escalated ? "s1" : l.Status is LoopStatus.Contacted ? "clay" : "";
                    sb.Append($"<div class=\"loop\"><div><span class=\"k\">Why</span><span class=\"why\">{WebUtility.HtmlEncode(Why(l))}</span></div>")
                      .Append($"<div><span class=\"k\">Owner</span><span class=\"v\">{WebUtility.HtmlEncode(l.OwnerRole == OwnerRole.Community ? pack.CommunityWorkerTitle : l.OwnerRole.ToString())}</span></div>")
                      .Append($"<div><span class=\"k\">Status</span><span class=\"pill {statusClass}\">{WebUtility.HtmlEncode(status)}</span></div>")
                      .Append($"<div><span class=\"k\">{(l.Status == LoopStatus.Open ? "First contact by" : "Escalates")}</span><span class=\"v due{(isLate ? " late" : "")}\">{due.ToOffset(pack.Zone.GetUtcOffset(due)):ddd d MMM, HH:mm}</span></div></div>");
                    sb.Append("<ol class=\"steps\">");
                    foreach (var s in l.Steps.TakeLast(4))
                    {
                        sb.Append($"<li><time>{s.At.ToOffset(pack.Zone.GetUtcOffset(s.At)):d MMM HH:mm}</time>{WebUtility.HtmlEncode(s.What)}</li>");
                    }

                    sb.Append($"<li class=\"next\"><time>Next</time>{WebUtility.HtmlEncode(Next(l))}</li></ol>");
                }

                sb.Append("</section>");
            }

            sb.Append($$"""
                </main><footer>Rules decide every flag ({{WebUtility.HtmlEncode(pack.Thresholds.BloodPressure.Source)}}). Patients are shown by record id only; names stay in {{WebUtility.HtmlEncode(pack.Record)}}. Timers run in {{WebUtility.HtmlEncode(pack.TimeZone)}}. The clinician closes a loop with evidence from the OpenMRS chart panel.</footer>
                <script>
                for(const b of document.querySelectorAll('.chip'))b.onclick=()=>{for(const o of document.querySelectorAll('.chip'))o.setAttribute('aria-pressed',o===b);const f=b.dataset.f;for(const c of document.querySelectorAll('.card[data-owners]'))c.classList.toggle('hide',f&&(f==='late'?c.dataset.late!=='1':!c.dataset.owners.split(' ').includes(f)));};
                </script></body></html>
                """);
            return Results.Content(sb.ToString(), "text/html; charset=utf-8");
        });

    private static DateTimeOffset Due(Loop l) => l.Status == LoopStatus.Open ? l.FirstContactDueAt : l.EscalateAt;

    private static string Label(int sev) => sev switch { 1 => "Emergency", 2 => "Urgent", 3 => "Soon", _ => "Review" };

    /// <summary>A facility number is shown whole; a long opaque id (an OpenMRS uuid) is cut to its first block.</summary>
    private static string Short(string patientRef) => patientRef.Length > 16 ? patientRef[..8] : patientRef;

    private static string Next(Loop l) => l.Status switch
    {
        LoopStatus.Pending => "Facility registers the patient",
        LoopStatus.Open => "First contact (SMS, app or a call)",
        LoopStatus.Contacted => "Patient chooses a day, or the owner calls",
        LoopStatus.Scheduled => "Clinic confirms the day; seen at the visit",
        LoopStatus.Escalated => $"{l.OwnerRole} reviews today",
        _ => "Closed with evidence",
    };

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
