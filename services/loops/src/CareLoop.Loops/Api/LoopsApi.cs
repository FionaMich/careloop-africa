using CareLoop.Loops.Domain;
using CareLoop.Loops.Infrastructure;
using CareLoop.Loops.Knowledge;
using CareLoop.Loops.Summary;
using CareLoop.Markets;
using CareLoop.Platform;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Wolverine.EntityFrameworkCore;

namespace CareLoop.Loops.Api;

public sealed record LoopView(Guid Id, string? PatientRef, string Type, int Severity, string ReasonCode, string TriggerValue, string Status, string OwnerRole, string OwnerLabel, DateTimeOffset OpenedAt, DateTimeOffset FirstContactDueAt, DateTimeOffset EscalateAt, DateTimeOffset CloseByAt, DateTimeOffset? ClosedAt, string? CloseReason, string? EvidenceRef, DateOnly? ChosenDay, int Version, IReadOnlyList<LoopStep> Steps);

public sealed record WorklistRow(string PatientRef, int Severity, DateTimeOffset NextDeadline, IReadOnlyList<LoopView> Loops);

public sealed record CloseRequest(CloseReason Reason, string? EvidenceRef, string By);

public sealed record ReconcileRequest(string By, bool Apply = false);

public sealed record ReconcileResult(bool Applied, IReadOnlyDictionary<string, int> OutsideWindow, IReadOnlyDictionary<string, int> Duplicate, IReadOnlyList<Guid> LoopIds);

public sealed record RuleView(string Key, decimal Value, string Source, DateTimeOffset? UpdatedAt);

public sealed record SummaryView(Guid Id, string Status, string Model, IReadOnlyList<SummaryLine> Lines, int DroppedLines, DateTimeOffset CreatedAt, IReadOnlyList<SummaryPassage> Passages);

public static class LoopsApi
{
    public static RouteGroupBuilder MapLoopsApi(this RouteGroupBuilder v1)
    {
        v1.MapGet("/worklist", Worklist);
        v1.MapGet("/patients/{patientRef}/loops", PatientLoops);
        v1.MapGet("/loops/{id:guid}", GetLoop);
        v1.MapPost("/loops/{id:guid}/close", Close);
        v1.MapPost("/loops/reconcile", Reconcile);
        v1.MapGet("/rules", Rules);
        v1.MapPut("/rules/{key}", PutRule);
        v1.MapPost("/clock/tick", Tick);
        v1.MapPost("/patients/{patientRef}/summary", DraftSummary);
        v1.MapGet("/guidelines/search", Guidelines);
        v1.MapPost("/summaries/{id:guid}/approve", (Guid id, [FromBody] Decision d, LoopsDb db, TimeProvider clock, CancellationToken ct) => Decide(id, d, SummaryStatus.Approved, db, clock, ct));
        v1.MapPost("/summaries/{id:guid}/discard", (Guid id, [FromBody] Decision d, LoopsDb db, TimeProvider clock, CancellationToken ct) => Decide(id, d, SummaryStatus.Discarded, db, clock, ct));
        v1.MapAiApi();
        v1.MapHelperApi();
        v1.MapGet("/market", (MarketPack pack) => Results.Ok(new { pack.Code, pack.Country, pack.Languages, pack.DefaultLanguage, pack.EmergencyNumbers, pack.TimeZone, pack.CommunityWorkerTitle, pack.UssdCode, pack.Record, pack.Law }));
        return v1;
    }

    public static LoopView View(Loop l, MarketPack pack) => new(l.Id, l.PatientRef, LoopRules.Key(l.Type), l.SeverityRank, l.ReasonCode, l.TriggerValue, l.Status.ToString(), l.OwnerRole.ToString(),
        l.OwnerRole == OwnerRole.Community ? pack.CommunityWorkerTitle : l.OwnerRole.ToString(), l.OpenedAt, l.FirstContactDueAt, l.EscalateAt, l.CloseByAt, l.ClosedAt, l.CloseReason?.ToString(), l.EvidenceRef, l.ChosenDay, l.Version, l.Steps);

    /// <summary>Open loops grouped by patient, most urgent first, then the nearest deadline (EC-LOOP-06).</summary>
    private static async Task<IResult> Worklist(LoopsDb db, MarketPack pack, CancellationToken ct)
    {
        var open = await db.Loops.AsNoTracking().Where(l => l.Status != LoopStatus.Closed && l.PatientRef != null).ToListAsync(ct);
        var rows = open.GroupBy(l => l.PatientRef!)
            .Select(g => new WorklistRow(g.Key, g.Min(l => l.SeverityRank), g.Min(l => l.Status == LoopStatus.Open ? l.FirstContactDueAt : l.EscalateAt), g.OrderBy(l => l.SeverityRank).Select(l => View(l, pack)).ToList()))
            .OrderBy(r => r.Severity).ThenBy(r => r.NextDeadline).ToList();
        return Results.Ok(rows);
    }

    private static async Task<IResult> PatientLoops(string patientRef, LoopsDb db, MarketPack pack, CancellationToken ct, bool includeClosed = false) =>
        Results.Ok((await db.Loops.AsNoTracking().Where(l => l.PatientRef == patientRef && (includeClosed || l.Status != LoopStatus.Closed)).OrderBy(l => l.SeverityRank).ThenBy(l => l.OpenedAt).ToListAsync(ct)).Select(l => View(l, pack)));

    private static async Task<IResult> GetLoop(Guid id, LoopsDb db, MarketPack pack, CancellationToken ct) =>
        await db.Loops.AsNoTracking().SingleOrDefaultAsync(l => l.Id == id, ct) is { } l ? Results.Ok(View(l, pack)) : Results.NotFound();

    /// <summary>A person closes a loop with evidence: seen, transferred (EC-LOOP-03), data error resolved, declined.</summary>
    private static async Task<IResult> Close(Guid id, CloseRequest request, IDbContextOutbox<LoopsDb> outbox, LoopCommands commands, MarketPack pack, TimeProvider clock, CancellationToken ct)
    {
        var loop = await commands.RequireAsync(id, ct);
        loop.Close(request.Reason, request.EvidenceRef, clock.GetUtcNow(), request.By);
        await outbox.PublishAsync(new Contracts.LoopClosed(loop.Id, loop.PatientRef ?? "", loop.Type.ToString(), request.Reason.ToString(), request.EvidenceRef));
        await outbox.SaveChangesAndFlushMessagesAsync(ct);
        return Results.Ok(View(loop, pack));
    }

    /// <summary>Dry run unless apply is true; every closure goes through the outbox so community tasks and the app follow (issue #23).</summary>
    private static async Task<IResult> Reconcile(ReconcileRequest request, IDbContextOutbox<LoopsDb> outbox, LoopCommands commands, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.By)) throw new DomainRuleViolation("by-required", "Say who is reconciling.");
        var (outside, duplicate, ids, events) = await commands.ReconcileAsync(request.Apply, request.By, ct);
        if (request.Apply)
        {
            foreach (var e in events) await outbox.PublishAsync(e);
            await outbox.SaveChangesAndFlushMessagesAsync(ct);
        }

        return Results.Ok(new ReconcileResult(request.Apply, outside, duplicate, ids));
    }

    private static async Task<IResult> Rules(LoopsDb db, MarketPack pack, CancellationToken ct)
    {
        var overrides = await db.Rules.AsNoTracking().ToDictionaryAsync(r => r.Key, ct);
        var sources = LoopRules.Sources(pack);
        return Results.Ok(LoopRules.DefaultsFrom(pack).Select(d => overrides.TryGetValue(d.Key, out var r)
            ? new RuleView(d.Key, r.Value, r.Source, r.UpdatedAt)
            : new RuleView(d.Key, d.Value, sources[d.Key.Split('.')[0]], null)));
    }

    private static async Task<IResult> PutRule(string key, RuleView body, LoopsDb db, MarketPack pack, TimeProvider clock, CancellationToken ct)
    {
        if (!LoopRules.DefaultsFrom(pack).ContainsKey(key)) return Results.NotFound();
        if (body.Value <= 0) throw new DomainRuleViolation("rule-value", "A threshold must be a positive number.");
        var rule = await db.Rules.FindAsync([key], ct);
        if (rule is null) db.Rules.Add(new Rule { Key = key, Value = body.Value, Source = body.Source, UpdatedAt = clock.GetUtcNow() });
        else { rule.Value = body.Value; rule.Source = body.Source; rule.UpdatedAt = clock.GetUtcNow(); }
        await db.SaveChangesAsync(ct);
        return Results.Ok(new RuleView(key, body.Value, body.Source, clock.GetUtcNow()));
    }

    private static async Task<IResult> Tick(IServiceProvider services, CancellationToken ct) => Results.Ok(new { published = await LoopClock.TickAsync(services, ct) });

    /// <summary>One model call with a call card. Patient identity comes from the route the clinician opened, never from the model.</summary>
    private static async Task<IResult> DraftSummary(string patientRef, LoopsDb db, ILoopSummaryModel model, SummaryModelOptions options, GuidelineRetriever retriever, KnowledgeOptions knowledge, AiBudget budget, TimeProvider clock, ILogger<LoopSummaryRecord> logger, CancellationToken ct)
    {
        var loops = await db.Loops.AsNoTracking().Where(l => l.PatientRef == patientRef && l.Status != LoopStatus.Closed).OrderBy(l => l.SeverityRank).ToListAsync(ct);
        var input = LoopSummaryGuard.Input(loops);
        var tokens = string.Join(',', input.Loops.Select(l => l.Token));
        var now = clock.GetUtcNow();
        if (loops.Count > 0)
        {
            // Retrieval runs even without a summary model, so the fallback list can still show the passage behind each loop.
            var passages = await RetrieveAsync(retriever, knowledge, input.Loops, logger, ct);
            input = input with { Passages = passages };
            db.AiEvents.Add(new AiEvent { At = now, UseCase = "guideline-embedding", Model = retriever.Embedder.Model, Provider = retriever.Embedder.Provider, Region = retriever.Embedder.Region, LoopTokens = tokens, Decision = passages.Count > 0 ? "retrieved" : "none" });
        }

        var refs = string.Join(';', (input.Passages ?? []).Select(p => $"{p.Token}={p.PassageId}"));
        LoopSummaryRecord record;
        if (!model.IsConfigured || loops.Count == 0)
        {
            record = new LoopSummaryRecord { PatientRef = patientRef, Status = SummaryStatus.Fallback, Lines = LoopSummaryGuard.PlainList(input), Model = "none", GuidelineRefs = refs, CreatedAt = now };
            db.AiEvents.Add(new AiEvent { At = now, UseCase = "loop-summary", Model = "none", Provider = "none", Region = "local", LoopTokens = tokens, Decision = "fallback", SummaryId = record.Id });
        }
        else if (!await budget.HasRoomAsync(ct))
        {
            // The day's spend cap is reached: the plain list, like a model outage, and a line for the runbook (EC-AI-06).
            logger.LogWarning("AI daily budget reached; loop summary served as the plain list (runbook: ai-budget-reached)");
            record = new LoopSummaryRecord { PatientRef = patientRef, Status = SummaryStatus.Fallback, Lines = LoopSummaryGuard.PlainList(input), Model = options.LoopSummary, GuidelineRefs = refs, CreatedAt = now };
            db.AiEvents.Add(new AiEvent { At = now, UseCase = "loop-summary", Model = options.LoopSummary, Provider = options.Provider, Region = options.InferenceGeo, LoopTokens = tokens, Decision = "over-budget", SummaryId = record.Id });
        }
        else
        {
            try
            {
                var result = await model.SummariseAsync(input, ct);
                var (lines, dropped) = LoopSummaryGuard.Filter(result.Text, input);
                record = new LoopSummaryRecord { PatientRef = patientRef, Status = SummaryStatus.Draft, Lines = lines, DroppedLines = dropped, Model = result.Model, GuidelineRefs = refs, CreatedAt = now };
                db.AiEvents.Add(budget.Record("loop-summary", result, tokens, "drafted", record.Id));
            }
            catch (ModelUnavailableException e)
            {
                // The panel still shows the plain list (EC-OPS-03).
                logger.LogWarning("Loop summary model unavailable ({Reason}); serving the plain list", e.Message);
                record = new LoopSummaryRecord { PatientRef = patientRef, Status = SummaryStatus.Fallback, Lines = LoopSummaryGuard.PlainList(input), Model = options.LoopSummary, GuidelineRefs = refs, CreatedAt = now };
                db.AiEvents.Add(new AiEvent { At = now, UseCase = "loop-summary", Model = options.LoopSummary, Provider = options.Provider, Region = options.InferenceGeo, LoopTokens = tokens, Decision = "unavailable", SummaryId = record.Id });
            }
        }

        db.Summaries.Add(record);
        await db.SaveChangesAsync(ct);
        return Results.Ok(new SummaryView(record.Id, record.Status.ToString(), record.Model, record.Lines, record.DroppedLines, record.CreatedAt, input.Passages ?? []));
    }

    private static async Task<IReadOnlyList<SummaryPassage>> RetrieveAsync(GuidelineRetriever retriever, KnowledgeOptions knowledge, IReadOnlyList<SummaryInputLoop> loops, ILogger logger, CancellationToken ct)
    {
        try
        {
            return await retriever.ForLoopsAsync(loops, knowledge.MinScore, ct);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or InvalidOperationException)
        {
            // Qdrant or the embedder being down costs the citations, never the summary (EC-AI-05).
            logger.LogWarning("Guideline retrieval unavailable ({Reason}); the summary carries no guideline citations", e.GetType().Name);
            return [];
        }
    }

    /// <summary>The retrieval step on its own, for the panel and the demo: the passages nearest a question, with their scores and sources.</summary>
    private static async Task<IResult> Guidelines(string q, int? k, GuidelineRetriever retriever, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(q) || q.Length > 200) return Results.BadRequest(new { reason = "q is required, at most 200 characters" });
        IReadOnlyList<GuidelineHit> hits;
        try
        {
            hits = await retriever.SearchAsync(q, Math.Clamp(k ?? 3, 1, 10), ct);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            return Results.Json(new { reason = "guideline index unavailable", cause = e.GetType().Name }, statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        return Results.Ok(new { collection = retriever.Collection, embedder = retriever.Embedder.Model, index = retriever.Index.Kind, hits = hits.Select(h => new { h.Passage.Id, h.Passage.Title, h.Passage.Text, h.Passage.Source, score = MathF.Round(h.Score, 3) }) });
    }

    public sealed record Decision(string By);

    private static async Task<IResult> Decide(Guid id, Decision d, SummaryStatus status, LoopsDb db, TimeProvider clock, CancellationToken ct)
    {
        var record = await db.Summaries.SingleOrDefaultAsync(s => s.Id == id, ct);
        if (record is null) return Results.NotFound();
        if (record.Status != SummaryStatus.Draft) throw new DomainRuleViolation("summary-decided", "Only a draft can be approved or discarded.");
        record.Status = status;
        record.DecidedAt = clock.GetUtcNow();
        record.DecidedBy = d.By;
        db.AiEvents.Add(new AiEvent { At = record.DecidedAt.Value, UseCase = "loop-summary", Model = record.Model, Provider = "anthropic", Region = "us", LoopTokens = string.Join(',', record.Lines.Select(l => l.LoopToken).Distinct()), Decision = status.ToString().ToLowerInvariant(), SummaryId = record.Id });
        await db.SaveChangesAsync(ct);
        return Results.Ok(new SummaryView(record.Id, record.Status.ToString(), record.Model, record.Lines, record.DroppedLines, record.CreatedAt, []));
    }

}
