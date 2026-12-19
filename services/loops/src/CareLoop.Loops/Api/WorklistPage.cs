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
            string N(int n) => n.ToString();
            var byOwner = open.GroupBy(l => l.OwnerRole).ToDictionary(g => g.Key, g => g.Count());
            int Owner(OwnerRole r) => byOwner.GetValueOrDefault(r);
            static string Hot(int n) => n > 0 ? "hot" : "zero";
            static string Zero(int n) => n > 0 ? "" : "zero";
            static string Plural(int n) => n == 1 ? "" : "s";
            sb.Append($$"""
                <!doctype html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
                <title>Open loops: facility worklist</title>
                <style>
                :root{--paper:#F7F1E8;--surface:#FFFFFF;--ink:#1E2340;--ink-2:#5A5F78;--ink-3:#8A8EA3;--line:rgba(30,35,64,.09);--line-2:rgba(30,35,64,.16);--clay:#A4472A;--clay-ink:#8C3A20;--clay-tint:#F6E3DA;--ochre:#C98A1E;--ochre-tint:#FBEFD2;--ok:#2F6B4F;--ok-tint:#E3EFE8;--urgent:#B3261E;--urgent-tint:#FBE3E0}
                *{box-sizing:border-box}html{background:var(--paper)}body{margin:0;background:var(--paper);color:var(--ink);font:14px/1.5 "Noto Sans",system-ui,sans-serif;-webkit-font-smoothing:antialiased;font-variant-numeric:tabular-nums}
                a{color:inherit}button{font:inherit;color:inherit}
                .serif{font-family:"Noto Serif Display","Noto Serif",Georgia,serif;font-weight:700;letter-spacing:-.01em}
                .top{height:56px;display:flex;align-items:center;gap:24px;padding:0 24px;border-bottom:1px solid var(--line);background:var(--paper);position:sticky;top:0;z-index:2}
                .brand{display:flex;align-items:center;gap:10px;font-weight:600}.brand i{width:20px;height:20px;border-radius:5px;background:var(--clay);display:inline-block}
                .top .where{color:var(--ink-2)}.top .right{margin-left:auto;display:flex;align-items:center;gap:16px;color:var(--ink-2)}.tag{border:1px solid var(--line-2);border-radius:6px;padding:2px 8px;font-size:12px;color:var(--ink-2)}
                .shell{display:grid;grid-template-columns:248px minmax(0,1fr);min-height:calc(100vh - 56px)}
                aside{padding:20px 16px 24px;border-right:1px solid var(--line);display:flex;flex-direction:column;gap:24px}
                .nav h2,.today h2{margin:0 0 8px 12px;font-size:12px;font-weight:500;color:var(--ink-3)}
                .filters{display:flex;flex-direction:column;gap:2px}
                .chip{display:flex;justify-content:space-between;align-items:center;gap:8px;min-height:34px;padding:6px 12px;line-height:1.3;border:0;border-radius:8px;background:transparent;text-align:left;cursor:pointer;transition:background-color .15s ease}
                .chip:hover{background:rgba(30,35,64,.05)}.chip:focus-visible{outline:2px solid var(--clay);outline-offset:1px}.chip[aria-pressed=true]{background:var(--surface);box-shadow:inset 0 0 0 1px var(--line-2)}
                .chip .n{color:var(--ink-3);font-size:13px}.chip[aria-pressed=true] .n{color:var(--ink-2)}
                .today dl{margin:0;display:grid;grid-template-columns:1fr auto;gap:6px 12px;padding:0 12px}.today dt{color:var(--ink-2)}.today dd{margin:0;text-align:right;font-weight:500}.today dd.hot{color:var(--clay-ink)}.today dd.zero{color:var(--ink-3);font-weight:400}
                aside .note{margin-top:auto;padding:0 12px;color:var(--ink-3);font-size:12px;line-height:1.5}
                main{padding:24px 32px 48px;max-width:1440px}
                h1{margin:0;font-size:28px;line-height:1.15}.lede{margin:6px 0 0;color:var(--ink-2)}
                .list{margin-top:24px;background:var(--surface);border:1px solid var(--line);border-radius:12px;overflow:hidden}
                .cols,.loop{display:grid;grid-template-columns:minmax(200px,1.3fr) minmax(96px,.6fr) minmax(140px,.8fr) minmax(190px,1fr) minmax(260px,1.6fr);gap:16px;padding:0 20px}
                .cols{height:36px;align-items:center;color:var(--ink-3);font-size:12px;border-bottom:1px solid var(--line)}
                .card{border-top:1px solid var(--line);position:relative}.card:first-of-type{border-top:0}.card.hide{display:none}
                .card.s1::before{content:"";position:absolute;left:0;top:0;bottom:0;width:3px;background:var(--urgent)}.card.s2::before{content:"";position:absolute;left:0;top:0;bottom:0;width:3px;background:var(--ochre)}
                .head{display:flex;align-items:center;gap:12px;height:44px;padding:0 20px;background:rgba(30,35,64,.025)}
                .ring{width:16px;height:16px;flex:none}.pt{font-weight:600;font-size:15px}.pt small{color:var(--ink-3);font-weight:400;font-size:13px;margin-left:8px}
                .sev{display:inline-flex;align-items:center;gap:6px;color:var(--ink-2);font-size:13px}.sev::before{content:"";width:8px;height:8px;border-radius:50%;background:var(--ink-3)}.sev.s1::before{background:var(--urgent)}.sev.s2::before{background:var(--ochre)}.sev.s3::before{background:var(--ink-2)}
                .late-tag{margin-left:auto;color:var(--clay-ink);font-size:13px;font-weight:500}
                .loop{padding-top:12px;padding-bottom:12px;border-top:1px solid var(--line);align-items:start}.loop:hover{background:rgba(30,35,64,.02)}
                .why{font-weight:500;line-height:1.4}.sub{color:var(--ink-3);font-size:12px;margin-top:2px}
                .status{display:inline-flex;align-items:center;gap:6px}.status::before{content:"";width:8px;height:8px;border-radius:50%;background:var(--ink-3)}.status.ok::before{background:var(--ok)}.status.clay::before{background:var(--clay)}.status.s1::before{background:var(--urgent)}
                .due b{font-weight:500}.due .rel{color:var(--ink-2);margin-left:6px}.due.late b,.due.late .rel{color:var(--clay-ink)}
                .bar{position:relative;height:4px;border-radius:2px;background:rgba(30,35,64,.1);margin-top:8px;overflow:visible}.bar i{position:absolute;left:0;top:0;bottom:0;border-radius:2px;background:var(--ink)}.bar.late i{background:var(--clay)}.bar s{position:absolute;top:-3px;width:2px;height:10px;background:var(--ink-3)}
                .bar-l{display:flex;justify-content:space-between;font-size:11px;color:var(--ink-3);margin-top:4px}
                .steps{margin:0;padding:0;list-style:none;font-size:12px;color:var(--ink-2);display:grid;gap:3px}.steps li{display:flex;gap:8px;align-items:baseline}.steps li::before{content:"";flex:none;width:6px;height:6px;border-radius:50%;background:var(--ok);position:relative;top:-1px}.steps li.next::before{background:transparent;box-shadow:inset 0 0 0 1.5px var(--ink-3)}.steps time{color:var(--ink-3);flex:none;width:84px}.steps li.next{color:var(--ink);font-weight:500}
                .empty{padding:48px;text-align:center;color:var(--ink-2)}
                @media (max-width:900px){.shell{grid-template-columns:1fr}aside{border-right:0;border-bottom:1px solid var(--line)}.filters{flex-direction:row;flex-wrap:wrap}.today{display:none}.cols{display:none}.loop{grid-template-columns:1fr 1fr}main{padding:20px 16px} }
                </style></head><body>
                <div class="top"><div class="brand"><i></i>CareLoop Africa</div><span class="where">Open loops · {{WebUtility.HtmlEncode(pack.Country)}} · {{WebUtility.HtmlEncode(pack.Record)}}</span><div class="right"><span>{{local:ddd d MMM, HH:mm}} {{WebUtility.HtmlEncode(pack.TimeZone)}}</span><span class="tag">Synthetic data</span></div></div>
                <div class="shell"><aside>
                  <div class="nav"><h2>Show</h2><div class="filters" role="group" aria-label="Filter by owner">
                    <button class="chip" data-f="" aria-pressed="true"><span>All open loops</span><span class="n">{{open.Count}}</span></button>
                    <button class="chip" data-f="Clinician" aria-pressed="false"><span>Clinician</span><span class="n">{{Owner(OwnerRole.Clinician)}}</span></button>
                    <button class="chip" data-f="Nurse" aria-pressed="false"><span>Nurse</span><span class="n">{{Owner(OwnerRole.Nurse)}}</span></button>
                    <button class="chip" data-f="Community" aria-pressed="false"><span>{{WebUtility.HtmlEncode(pack.CommunityWorkerTitle)}}</span><span class="n">{{Owner(OwnerRole.Community)}}</span></button>
                    <button class="chip" data-f="late" aria-pressed="false"><span>Past deadline</span><span class="n">{{late}}</span></button>
                  </div></div>
                  <div class="today"><h2>Right now</h2><dl>
                    <dt>Emergency</dt><dd class="{{Hot(Count(1))}}">{{N(Count(1))}}</dd><dt>Urgent</dt><dd class="{{Zero(Count(2))}}">{{N(Count(2))}}</dd><dt>Soon or review</dt><dd class="{{Zero(Count(3) + Count(4))}}">{{N(Count(3) + Count(4))}}</dd>
                    <dt>Patients</dt><dd>{{groups.Count}}</dd><dt>Contacted</dt><dd>{{contacted}}</dd><dt>Past deadline</dt><dd class="{{Hot(late)}}">{{late}}</dd>
                  </dl></div>
                  <p class="note">Rules decide every flag ({{WebUtility.HtmlEncode(pack.Thresholds.BloodPressure.Source)}}). Patients appear by record id only; names stay in {{WebUtility.HtmlEncode(pack.Record)}}. A loop closes with evidence from the OpenMRS chart panel.</p>
                </aside><main>
                <h1 class="serif">Open loops</h1>
                <p class="lede">{{open.Count}} loop{{Plural(open.Count)}} for {{groups.Count}} patient{{Plural(groups.Count)}} that still need a person. Emergencies first, then whatever is due soonest.</p>
                <div class="list"><div class="cols"><span>Why it opened</span><span>Owner</span><span>Status</span><span>Clock</span><span>Steps so far, and next</span></div>
                """);
            if (open.Count == 0)
            {
                sb.Append("<p class=\"empty\">No open loops. Every loop is closed with evidence.</p>");
            }

            foreach (var group in groups)
            {
                var sev = group.Min(l => l.SeverityRank);
                var owners = string.Join(' ', group.Select(l => l.OwnerRole.ToString()).Distinct());
                var anyLate = group.Any(l => Due(l) < now);
                var furthest = group.Max(l => Progress(l));
                sb.Append($"<section class=\"card s{sev}\" data-owners=\"{owners}\" data-late=\"{(anyLate ? 1 : 0)}\"><div class=\"head\">{Ring(furthest, group.Any(l => l.Status == LoopStatus.Escalated))}<span class=\"pt\">{WebUtility.HtmlEncode(Short(group.Key))}<small>{group.Count()} open loop{(group.Count() == 1 ? "" : "s")}</small></span><span class=\"sev s{sev}\">{Label(sev)}</span>");
                if (anyLate) sb.Append("<span class=\"late-tag\">Past deadline</span>");
                sb.Append("</div>");
                foreach (var l in group.OrderBy(l => l.SeverityRank))
                {
                    var due = Due(l);
                    var isLate = due < now;
                    var status = l.Status + (l.ChosenDay is { } d ? $", {d:ddd d MMM}" : "");
                    var statusClass = l.Status is LoopStatus.Scheduled ? "ok" : l.Status is LoopStatus.Escalated ? "s1" : l.Status is LoopStatus.Contacted ? "clay" : "";
                    var span = Math.Max(1, (l.EscalateAt - l.OpenedAt).TotalMinutes);
                    var fill = Math.Clamp((now - l.OpenedAt).TotalMinutes / span * 100, 0, 100);
                    var tick = Math.Clamp((l.FirstContactDueAt - l.OpenedAt).TotalMinutes / span * 100, 0, 100);
                    sb.Append($"<div class=\"loop\" data-owner=\"{l.OwnerRole}\"><div><div class=\"why\">{WebUtility.HtmlEncode(Why(l))}</div><div class=\"sub\">{WebUtility.HtmlEncode(l.ReasonCode)} · opened {Stamp(l.OpenedAt, now, pack.Zone)}</div></div>")
                      .Append($"<div>{WebUtility.HtmlEncode(l.OwnerRole == OwnerRole.Community ? pack.CommunityWorkerTitle : l.OwnerRole.ToString())}</div>")
                      .Append($"<div><span class=\"status {statusClass}\">{WebUtility.HtmlEncode(status)}</span></div>")
                      .Append($"<div class=\"due{(isLate ? " late" : "")}\"><b>{(l.Status == LoopStatus.Open ? "Contact by" : "Escalates")} {Deadline(due, now, pack.Zone)}</b><span class=\"rel\">{Relative(due, now)}</span><div class=\"bar{(isLate ? " late" : "")}\"><i style=\"width:{fill:0}%\"></i><s style=\"left:{tick:0}%\"></s></div><div class=\"bar-l\"><span>opened</span><span>first contact</span><span>escalates</span></div></div>");
                    sb.Append("<ol class=\"steps\">");
                    foreach (var s in l.Steps.TakeLast(3))
                    {
                        sb.Append($"<li><time>{Stamp(s.At, now, pack.Zone)}</time><span>{WebUtility.HtmlEncode(s.What)}</span></li>");
                    }

                    sb.Append($"<li class=\"next\"><time>next</time><span>{WebUtility.HtmlEncode(Next(l))}</span></li></ol></div>");
                }

                sb.Append("</section>");
            }

            sb.Append("""
                </div></main></div>
                <script>
                for(const b of document.querySelectorAll('.chip'))b.onclick=()=>{for(const o of document.querySelectorAll('.chip'))o.setAttribute('aria-pressed',o===b);const f=b.dataset.f;for(const c of document.querySelectorAll('.card[data-owners]'))c.classList.toggle('hide',f&&(f==='late'?c.dataset.late!=='1':!c.dataset.owners.split(' ').includes(f)));};
                </script></body></html>
                """);
            return Results.Content(sb.ToString(), "text/html; charset=utf-8");
        });

    private static DateTimeOffset Due(Loop l) => l.Status == LoopStatus.Open ? l.FirstContactDueAt : l.EscalateAt;

    /// <summary>How far a loop has come: a quarter per state, so the ring beside the patient closes as the loop does.</summary>
    private static int Progress(Loop l) => l.Status switch { LoopStatus.Pending => 0, LoopStatus.Open => 1, LoopStatus.Contacted or LoopStatus.Escalated => 2, LoopStatus.Scheduled => 3, _ => 4 };

    /// <summary>The loop glyph: an open ring that closes a quarter at a time; clay while escalated.</summary>
    private static string Ring(int quarters, bool escalated)
    {
        const double c = 2 * Math.PI * 6;
        var colour = escalated ? "#A4472A" : "#1E2340";
        return $"<svg class=\"ring\" viewBox=\"0 0 16 16\" aria-hidden=\"true\"><circle cx=\"8\" cy=\"8\" r=\"6\" fill=\"none\" stroke=\"rgba(30,35,64,.15)\" stroke-width=\"2\"/><circle cx=\"8\" cy=\"8\" r=\"6\" fill=\"none\" stroke=\"{colour}\" stroke-width=\"2\" stroke-linecap=\"round\" stroke-dasharray=\"{c * quarters / 4:0.##} {c:0.##}\" transform=\"rotate(-90 8 8)\"/></svg>";
    }

    private static string Relative(DateTimeOffset due, DateTimeOffset now)
    {
        var d = due - now;
        var late = d < TimeSpan.Zero;
        d = d.Duration();
        var text = d.TotalHours < 1 ? $"{(int)d.TotalMinutes} min" : d.TotalHours < 48 ? $"{(int)d.TotalHours} h" : $"{(int)d.TotalDays} d";
        return late ? $"{text} late" : $"in {text}";
    }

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

    public static string Stamp(DateTimeOffset at, DateTimeOffset now, TimeZoneInfo zone)
    {
        var local = at.ToOffset(zone.GetUtcOffset(at));
        return local.Year == now.ToOffset(zone.GetUtcOffset(now)).Year ? $"{local:d MMM HH:mm}" : $"{local:d MMM yyyy HH:mm}";
    }

    public static string Deadline(DateTimeOffset due, DateTimeOffset now, TimeZoneInfo zone) =>
        (due - now).Duration() <= TimeSpan.FromDays(6) ? $"{due.ToOffset(zone.GetUtcOffset(due)):ddd HH:mm}" : Stamp(due, now, zone);

    public static string Why(Loop l) => l.Type switch
    {
        LoopType.RedFlagBp => $"Severe reading {l.TriggerValue}; needs same-day review",
        LoopType.RedFlagGlucose => $"Glucose {l.TriggerValue}, red flag; needs same-day review",
        LoopType.AbnormalBp => $"Blood pressure {l.TriggerValue} above target",
        LoopType.AbnormalGlucose => $"Glucose {l.TriggerValue} above target",
        LoopType.HighViralLoad => $"Viral load {l.TriggerValue}, above threshold; adherence counselling due",
        LoopType.MissedVisit => $"Return visit on {l.TriggerValue} missed",
        LoopType.MissedRefill => $"Refill expected by {l.TriggerValue} not collected",
        LoopType.Referral => $"Community referral: {l.ReasonCode}" + (l.TriggerValue is "referral" or "community-referral" ? "" : $" ({l.TriggerValue})"),
        _ => $"Possible data error: {l.TriggerValue} recorded",
    };
}
