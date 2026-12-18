using CareLoop.Loops.Infrastructure;
using CareLoop.Loops.Knowledge;
using CareLoop.Loops.Summary;
using CareLoop.Markets;
using Microsoft.AspNetCore.Mvc;

namespace CareLoop.Loops.Api;

public sealed record AskRequest(string Question, string? Language);
public sealed record AskResponse(string Answer, string Language, string Kind, bool SeeClinic, bool Emergency, IReadOnlyList<SummaryPassage> Passages, IReadOnlyList<string> Cited, string Model, int LatencyMs);

public sealed record ScribeRequest(string Text);
public sealed record ScribeResponse(ConsultScribe.Note Note, object FhirBundle, string Model, int LatencyMs, IReadOnlyList<string> Dropped);

/// <summary>The patient helper and the consult scribe. Both answer from the request only; neither stores what was written.</summary>
public static class HelperApi
{
    public static RouteGroupBuilder MapHelperApi(this RouteGroupBuilder v1)
    {
        v1.MapPost("/helper/ask", Ask);
        v1.MapPost("/scribe/draft", DraftNote);
        return v1;
    }

    private static async Task<IResult> Ask([FromBody] AskRequest request, LoopsDb db, IJsonModel model, SummaryModelOptions options, GuidelineRetriever retriever, KnowledgeOptions knowledge, AiBudget budget, MarketPack pack, TimeProvider clock, ILogger<AiEvent> logger, CancellationToken ct)
    {
        var question = (request.Question ?? "").Trim();
        if (question.Length is 0 or > 500) return Results.BadRequest(new { reason = "question is required, at most 500 characters" });
        var language = pack.LanguageOrDefault(request.Language);
        var now = clock.GetUtcNow();
        if (PatientHelper.IsRedFlag(question))
        {
            // Red flags skip the model and take the emergency path (AGENTS.md section 9). Logged as a decision, never with the text.
            var e = PatientHelper.EmergencyAnswer(pack, language);
            db.AiEvents.Add(new AiEvent { At = now, UseCase = "patient-helper", Model = "none", Provider = "rules", Region = "local", LoopTokens = language, Decision = "emergency" });
            await db.SaveChangesAsync(ct);
            return Results.Ok(new AskResponse(e.Text, language, e.Kind, true, true, [], [], "rules", 0));
        }

        IReadOnlyList<SummaryPassage> passages = [];
        try
        {
            var hits = await retriever.SearchAsync(retriever.GuideCollection, question, 4, ct);
            passages = hits.Select((h, i) => new SummaryPassage($"P{i + 1}", h.Passage.Id, h.Passage.Title, h.Passage.Text, h.Passage.Source)).ToList();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException)
        {
            logger.LogWarning("Patient guide retrieval unavailable ({Reason})", ex.GetType().Name);
        }

        var modelName = options.ModelFor("patient-helper");
        if (!model.IsConfigured || passages.Count == 0 || !await budget.HasRoomAsync(ct))
        {
            var why = !model.IsConfigured ? "unavailable" : passages.Count == 0 ? "no-passage" : "over-budget";
            if (why == "over-budget") logger.LogWarning("AI daily budget reached; patient helper served its fallback (runbook: ai-budget-reached)");
            var f = PatientHelper.Fallback(language);
            db.AiEvents.Add(new AiEvent { At = now, UseCase = "patient-helper", Model = modelName, Provider = options.Provider, Region = options.InferenceGeo, LoopTokens = language, Decision = why });
            await db.SaveChangesAsync(ct);
            return Results.Ok(new AskResponse(f.Text, language, f.Kind, true, false, passages, [], "none", 0));
        }

        try
        {
            var result = await model.CompleteAsync(modelName, PatientHelper.System, PatientHelper.UserMessage(pack, question, language, passages), PatientHelper.Schema, 400, ct);
            var answer = PatientHelper.Accept(result.Text, passages);
            db.AiEvents.Add(budget.Record("patient-helper", result, language, answer is null ? "rejected" : "answered"));
            await db.SaveChangesAsync(ct);
            var a = answer ?? PatientHelper.Fallback(language);
            return Results.Ok(new AskResponse(a.Text, language, a.Kind, a.SeeClinic, false, passages, a.Cited, result.Model, result.LatencyMs));
        }
        catch (ModelUnavailableException e)
        {
            logger.LogWarning("Patient helper model unavailable ({Reason})", e.Message);
            db.AiEvents.Add(new AiEvent { At = now, UseCase = "patient-helper", Model = modelName, Provider = options.Provider, Region = options.InferenceGeo, LoopTokens = language, Decision = "unavailable" });
            await db.SaveChangesAsync(ct);
            var f = PatientHelper.Fallback(language);
            return Results.Ok(new AskResponse(f.Text, language, f.Kind, true, false, passages, [], "none", 0));
        }
    }

    private static async Task<IResult> DraftNote([FromBody] ScribeRequest request, LoopsDb db, IJsonModel model, SummaryModelOptions options, AiBudget budget, MarketPack pack, TimeProvider clock, ILogger<AiEvent> logger, CancellationToken ct)
    {
        var text = (request.Text ?? "").Trim();
        if (text.Length is < 10 or > 4000) return Results.BadRequest(new { reason = "text is required, between 10 and 4000 characters" });
        if (!model.IsConfigured) return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
        var modelName = options.ModelFor("consult-scribe");
        if (!await budget.HasRoomAsync(ct))
        {
            logger.LogWarning("AI daily budget reached; consult scribe refused (runbook: ai-budget-reached)");
            db.AiEvents.Add(new AiEvent { At = clock.GetUtcNow(), UseCase = "consult-scribe", Model = modelName, Provider = options.Provider, Region = options.InferenceGeo, LoopTokens = "", Decision = "over-budget" });
            await db.SaveChangesAsync(ct);
            return Results.StatusCode(StatusCodes.Status429TooManyRequests);
        }
        try
        {
            var result = await model.CompleteAsync(modelName, ConsultScribe.System, $"The clinic's languages: {pack.LanguageList()}.\nNurse's account of the visit:\n" + text, ConsultScribe.Schema, 800, ct);
            var note = ConsultScribe.Accept(result.Text, text, pack);
            db.AiEvents.Add(budget.Record("consult-scribe", result, "", note is null ? "rejected" : note.Dropped.Count > 0 ? "drafted-trimmed" : "drafted"));
            await db.SaveChangesAsync(ct);
            if (note is null) return Results.UnprocessableEntity(new { reason = "The draft could not be read; try again or type the note" });
            return Results.Ok(new ScribeResponse(note, ConsultScribe.FhirBundle(note, clock.GetUtcNow()), result.Model, result.LatencyMs, note.Dropped));
        }
        catch (ModelUnavailableException e)
        {
            logger.LogWarning("Consult scribe model unavailable ({Reason})", e.Message);
            db.AiEvents.Add(new AiEvent { At = clock.GetUtcNow(), UseCase = "consult-scribe", Model = modelName, Provider = options.Provider, Region = options.InferenceGeo, LoopTokens = "", Decision = "unavailable" });
            await db.SaveChangesAsync(ct);
            return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
        }
    }
}
