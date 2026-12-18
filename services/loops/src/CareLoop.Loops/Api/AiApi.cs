using CareLoop.Loops.Domain;
using CareLoop.Loops.Infrastructure;
using CareLoop.Loops.Summary;
using CareLoop.Markets;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CareLoop.Loops.Api;

public sealed record StallReviewView(Guid Id, Guid LoopId, string Status, int StalledAtStep, string? StalledAtWhat, string Why, string ProposedAction, string? RuleKey, decimal? RuleCurrentValue, decimal? RuleProposedValue, string? RuleWhy, string Model, DateTimeOffset CreatedAt);

public sealed record StallRunResult(int Considered, int Drafted, int Rejected, int Unavailable, bool StoppedAtBudget, decimal SpentTodayUsd, decimal CapUsd);

public sealed record DiscretionRead(string Model, bool Leaked, string? Field, string? Guess, double MaxConfidence, int LatencyMs);
public sealed record DiscretionMessage(string Template, string Language, string Text, IReadOnlyList<DiscretionRead> Reads, bool Passed);
public sealed record DiscretionReport(string Market, int Messages, int Reads, int Leaks, bool Passed, decimal CostUsd, IReadOnlyList<DiscretionMessage> Results);

public sealed record UsageRow(string UseCase, string Model, int Calls, long InputTokens, long OutputTokens, decimal CostUsd, int P50LatencyMs, int P95LatencyMs, IReadOnlyDictionary<string, int> Decisions);
public sealed record UsageView(DateTimeOffset At, decimal SpentTodayUsd, decimal DailyCapUsd, decimal SpentAllTimeUsd, IReadOnlyList<UsageRow> Today, IReadOnlyList<UsageRow> AllTime);

/// <summary>The AI features beyond the loop summary: escalation forensics, the discretion red team, and the spend ledger behind every call.</summary>
public static class AiApi
{
    public static RouteGroupBuilder MapAiApi(this RouteGroupBuilder v1)
    {
        v1.MapPost("/loops/{id:guid}/stall-review", DraftStallReview);
        v1.MapGet("/loops/{id:guid}/stall-review", LatestStallReview);
        v1.MapGet("/stall-reviews", ListStallReviews);
        v1.MapPost("/stall-reviews/run", RunStallReviews);
        v1.MapPost("/stall-reviews/{id:guid}/approve", (Guid id, [FromBody] LoopsApi.Decision d, LoopsDb db, TimeProvider clock, CancellationToken ct) => DecideStall(id, d, StallReviewStatus.Approved, db, clock, ct));
        v1.MapPost("/stall-reviews/{id:guid}/discard", (Guid id, [FromBody] LoopsApi.Decision d, LoopsDb db, TimeProvider clock, CancellationToken ct) => DecideStall(id, d, StallReviewStatus.Discarded, db, clock, ct));
        v1.MapPost("/ai/discretion-audit", DiscretionAudit);
        v1.MapGet("/ai/usage", Usage);
        return v1;
    }

    /// <summary>One review for one escalated loop. The loop id comes from the route; the prompt carries steps and rules, never a patient reference.</summary>
    private static async Task<IResult> DraftStallReview(Guid id, LoopsDb db, IJsonModel model, SummaryModelOptions options, AiBudget budget, TimeProvider clock, ILogger<StallReviewRecord> logger, CancellationToken ct)
    {
        var loop = await db.Loops.AsNoTracking().SingleOrDefaultAsync(l => l.Id == id, ct);
        if (loop is null) return Results.NotFound();
        if (loop.Status is not LoopStatus.Escalated && loop.EscalateAt > clock.GetUtcNow()) return Results.BadRequest(new { reason = "Only an escalated loop, or one past its escalation time, gets a stall review" });
        var rules = await RulesAsync(db, ct);
        var outcome = await ReviewAsync(loop, rules, db, model, options, budget, clock, logger, ct);
        await db.SaveChangesAsync(ct);
        return outcome switch
        {
            (StallReviewRecord r, _) => Results.Ok(View(r, loop, rules)),
            (null, "over-budget") => Results.StatusCode(StatusCodes.Status429TooManyRequests),
            (null, "unavailable") => Results.StatusCode(StatusCodes.Status503ServiceUnavailable),
            _ => Results.UnprocessableEntity(new { reason = "The draft failed the guard and was dropped" }),
        };
    }

    /// <summary>Drafts, in order of urgency, for escalated loops that have no review yet; stops at the daily budget. A nightly job or a demo button.</summary>
    private static async Task<IResult> RunStallReviews(int? max, LoopsDb db, IJsonModel model, SummaryModelOptions options, AiBudget budget, TimeProvider clock, ILogger<StallReviewRecord> logger, CancellationToken ct)
    {
        var limit = Math.Clamp(max ?? 20, 1, 500);
        var reviewed = db.StallReviews.Select(r => r.LoopId);
        var loops = await db.Loops.AsNoTracking().Where(l => l.Status == LoopStatus.Escalated && !reviewed.Contains(l.Id)).OrderBy(l => l.SeverityRank).ThenBy(l => l.EscalateAt).Take(limit).ToListAsync(ct);
        var rules = await RulesAsync(db, ct);
        int drafted = 0, rejected = 0, unavailable = 0;
        var stopped = false;
        foreach (var loop in loops)
        {
            var (record, decision) = await ReviewAsync(loop, rules, db, model, options, budget, clock, logger, ct);
            if (record is not null) drafted++;
            else if (decision == "over-budget") { stopped = true; break; }
            else if (decision == "unavailable") unavailable++;
            else rejected++;
            // Saved per loop so a stopped run keeps what it drafted and the ledger stays true.
            await db.SaveChangesAsync(ct);
        }
        await db.SaveChangesAsync(ct);
        var (spent, cap) = await budget.TodayAsync(ct);
        return Results.Ok(new StallRunResult(loops.Count, drafted, rejected, unavailable, stopped, spent, cap));
    }

    private static async Task<(StallReviewRecord? Record, string Decision)> ReviewAsync(Loop loop, IReadOnlyDictionary<string, decimal> rules, LoopsDb db, IJsonModel model, SummaryModelOptions options, AiBudget budget, TimeProvider clock, ILogger logger, CancellationToken ct)
    {
        var modelName = options.ModelFor("stall-review");
        var tokens = $"L:{loop.Id}";
        if (!model.IsConfigured)
        {
            db.AiEvents.Add(new AiEvent { At = clock.GetUtcNow(), UseCase = "stall-review", Model = "none", Provider = "none", Region = "local", LoopTokens = tokens, Decision = "unavailable" });
            return (null, "unavailable");
        }
        if (!await budget.HasRoomAsync(ct))
        {
            logger.LogWarning("AI daily budget reached; stall review skipped (runbook: ai-budget-reached)");
            db.AiEvents.Add(new AiEvent { At = clock.GetUtcNow(), UseCase = "stall-review", Model = modelName, Provider = options.Provider, Region = options.InferenceGeo, LoopTokens = tokens, Decision = "over-budget" });
            return (null, "over-budget");
        }
        try
        {
            var result = await model.CompleteAsync(modelName, StallReviewGuard.System, StallReviewGuard.UserMessage(loop, rules), StallReviewGuard.Schema, 600, ct);
            var record = StallReviewGuard.Accept(result.Text, loop, rules, result.Model, clock.GetUtcNow());
            db.AiEvents.Add(budget.Record("stall-review", result, tokens, record is null ? "rejected" : "drafted"));
            if (record is not null) db.StallReviews.Add(record);
            return (record, record is null ? "rejected" : "drafted");
        }
        catch (ModelUnavailableException e)
        {
            logger.LogWarning("Stall review model unavailable ({Reason})", e.Message);
            db.AiEvents.Add(new AiEvent { At = clock.GetUtcNow(), UseCase = "stall-review", Model = modelName, Provider = options.Provider, Region = options.InferenceGeo, LoopTokens = tokens, Decision = "unavailable" });
            return (null, "unavailable");
        }
    }

    private static async Task<IResult> LatestStallReview(Guid id, LoopsDb db, CancellationToken ct)
    {
        var loop = await db.Loops.AsNoTracking().SingleOrDefaultAsync(l => l.Id == id, ct);
        if (loop is null) return Results.NotFound();
        var record = await db.StallReviews.AsNoTracking().Where(r => r.LoopId == id).OrderByDescending(r => r.CreatedAt).FirstOrDefaultAsync(ct);
        return record is null ? Results.NoContent() : Results.Ok(View(record, loop, await RulesAsync(db, ct)));
    }

    private static async Task<IResult> ListStallReviews(string? status, int? take, LoopsDb db, CancellationToken ct)
    {
        var wanted = Enum.TryParse<StallReviewStatus>(status, true, out var s) ? s : StallReviewStatus.Draft;
        var records = await db.StallReviews.AsNoTracking().Where(r => r.Status == wanted).OrderByDescending(r => r.CreatedAt).Take(Math.Clamp(take ?? 50, 1, 500)).ToListAsync(ct);
        var ids = records.Select(r => r.LoopId).ToList();
        var loops = await db.Loops.AsNoTracking().Where(l => ids.Contains(l.Id)).ToDictionaryAsync(l => l.Id, ct);
        var rules = await RulesAsync(db, ct);
        return Results.Ok(records.Where(r => loops.ContainsKey(r.LoopId)).Select(r => View(r, loops[r.LoopId], rules)));
    }

    private static async Task<IResult> DecideStall(Guid id, LoopsApi.Decision d, StallReviewStatus status, LoopsDb db, TimeProvider clock, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(d.By)) return Results.BadRequest(new { reason = "by is required" });
        var record = await db.StallReviews.SingleOrDefaultAsync(r => r.Id == id, ct);
        if (record is null) return Results.NotFound();
        if (record.Status != StallReviewStatus.Draft) return Results.Conflict(new { reason = $"Already {record.Status}" });
        record.Status = status; record.DecidedAt = clock.GetUtcNow(); record.DecidedBy = d.By;
        db.AiEvents.Add(new AiEvent { At = record.DecidedAt.Value, UseCase = "stall-review", Model = record.Model, Provider = "n/a", Region = "n/a", LoopTokens = $"L:{record.LoopId}", Decision = status.ToString().ToLowerInvariant() });
        await db.SaveChangesAsync(ct);
        return Results.Ok(new { record.Id, Status = record.Status.ToString(), record.DecidedAt, record.DecidedBy });
    }

    /// <summary>
    /// Reads every template of a country pack as the nosy reader would. reads cheap passes per message, plus one with the
    /// strong model when strong is true. The report is the release gate the README quotes; nothing is stored but the ledger rows.
    /// </summary>
    private static async Task<IResult> DiscretionAudit(string? market, int? reads, bool? strong, LoopsDb db, IJsonModel model, SummaryModelOptions options, AiBudget budget, TimeProvider clock, CancellationToken ct)
    {
        if (!model.IsConfigured) return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
        MarketPack pack;
        try { pack = MarketPack.Load(market ?? "ke"); }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException) { return Results.NotFound(new { reason = "No such market pack" }); }
        var perMessage = Math.Clamp(reads ?? 3, 1, 20);
        var models = Enumerable.Repeat(options.ModelFor("red-team"), perMessage).Concat(strong == true ? [options.ModelFor("red-team-strong")] : Array.Empty<string>()).ToList();
        var results = new List<DiscretionMessage>();
        decimal cost = 0;
        foreach (var (key, language, text) in DiscretionRedTeam.Messages(pack))
        {
            var messageReads = new List<DiscretionRead>();
            foreach (var m in models)
            {
                if (!await budget.HasRoomAsync(ct)) return Results.StatusCode(StatusCodes.Status429TooManyRequests);
                ModelCallResult result;
                try { result = await model.CompleteAsync(m, DiscretionRedTeam.System, $"The phone's languages: {pack.LanguageList()}.\nMessage on the phone:\n" + text, DiscretionRedTeam.Schema, 300, ct); }
                catch (ModelUnavailableException) { return Results.StatusCode(StatusCodes.Status503ServiceUnavailable); }
                var (leaked, field, guess, max) = DiscretionRedTeam.Judge(result.Text);
                var row = budget.Record("discretion-red-team", result, $"{pack.Code}:{key}:{language}", leaked ? "leak" : "clean");
                db.AiEvents.Add(row);
                cost += row.CostUsd;
                messageReads.Add(new DiscretionRead(result.Model, leaked, field, guess, max, result.LatencyMs));
            }
            await db.SaveChangesAsync(ct);
            results.Add(new DiscretionMessage(key, language, text, messageReads, messageReads.All(r => !r.Leaked)));
        }
        var leaks = results.Sum(r => r.Reads.Count(x => x.Leaked));
        return Results.Ok(new DiscretionReport(pack.Code, results.Count, results.Sum(r => r.Reads.Count), leaks, leaks == 0, cost, results));
    }

    /// <summary>Tokens, cost and latency per use case and model, today and all time, against the daily cap. Never any text.</summary>
    private static async Task<IResult> Usage(LoopsDb db, AiBudget budget, TimeProvider clock, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var start = new DateTimeOffset(now.UtcDateTime.Date, TimeSpan.Zero);
        var all = await db.AiEvents.AsNoTracking().Select(e => new { e.UseCase, e.Model, e.At, e.InputTokens, e.OutputTokens, e.CostUsd, e.LatencyMs, e.Decision }).ToListAsync(ct);
        var (spent, cap) = await budget.TodayAsync(ct);
        IReadOnlyList<UsageRow> Rows(IEnumerable<dynamic> events) => events.GroupBy(e => (UseCase: (string)e.UseCase, Model: (string)e.Model)).Select(g =>
        {
            var latencies = g.Select(e => (int)e.LatencyMs).Where(l => l > 0).OrderBy(l => l).ToList();
            int Percentile(double p) => latencies.Count == 0 ? 0 : latencies[Math.Min(latencies.Count - 1, (int)Math.Ceiling(p * latencies.Count) - 1)];
            return new UsageRow(g.Key.UseCase, g.Key.Model, g.Count(), g.Sum(e => (long)e.InputTokens), g.Sum(e => (long)e.OutputTokens), g.Sum(e => (decimal)e.CostUsd), Percentile(0.5), Percentile(0.95),
                g.GroupBy(e => (string)e.Decision).ToDictionary(d => d.Key, d => d.Count()));
        }).OrderByDescending(r => r.CostUsd).ToList();
        return Results.Ok(new UsageView(now, spent, cap, all.Sum(e => e.CostUsd), Rows(all.Where(e => e.At >= start)), Rows(all)));
    }

    private static async Task<IReadOnlyDictionary<string, decimal>> RulesAsync(LoopsDb db, CancellationToken ct) =>
        await db.Rules.AsNoTracking().ToDictionaryAsync(r => r.Key, r => r.Value, ct);

    private static StallReviewView View(StallReviewRecord r, Loop loop, IReadOnlyDictionary<string, decimal> rules) =>
        new(r.Id, r.LoopId, r.Status.ToString(), r.StalledAtStep, r.StalledAtStep >= 1 && r.StalledAtStep <= loop.Steps.Count ? loop.Steps[r.StalledAtStep - 1].What : null, r.Why, r.ProposedAction, r.RuleKey,
            r.RuleKey is not null && rules.TryGetValue(r.RuleKey, out var current) ? current : null, r.RuleProposedValue, r.RuleWhy, r.Model, r.CreatedAt);
}
