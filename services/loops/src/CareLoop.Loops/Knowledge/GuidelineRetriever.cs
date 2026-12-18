using CareLoop.Loops.Summary;
using CareLoop.Markets;

namespace CareLoop.Loops.Knowledge;

/// <summary>Reads <c>markets/&lt;code&gt;/guidelines.md</c>: one passage per <c>##</c> heading, the heading's slug as its id.</summary>
public static class GuidelineStore
{
    public static IReadOnlyList<GuidelinePassage> Load(MarketPack pack, string? marketsDir = null) => LoadFile(pack, "guidelines.md", marketsDir);

    /// <summary>Any passage file of the pack: guidelines.md explains the rules to clinicians, patient-guide.md answers patients.</summary>
    public static IReadOnlyList<GuidelinePassage> LoadFile(MarketPack pack, string file, string? marketsDir = null)
    {
        var path = Path.Combine(MarketPack.MarketsDir(marketsDir), pack.Code, file);
        return File.Exists(path) ? Parse(File.ReadAllText(path), pack.Code) : [];
    }

    public static IReadOnlyList<GuidelinePassage> Parse(string markdown, string market)
    {
        var passages = new List<GuidelinePassage>();
        string? title = null;
        var body = new List<string>();
        void Flush()
        {
            if (title is null) return;
            var lines = body.Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
            var source = lines.FirstOrDefault(l => l.StartsWith("Source:", StringComparison.Ordinal))?["Source:".Length..].Trim() ?? "";
            // Keywords in the pack's other languages are embedded with the passage so a question in a local language finds an English passage; they are never shown.
            var keywords = lines.FirstOrDefault(l => l.StartsWith("Keywords:", StringComparison.Ordinal))?["Keywords:".Length..].Trim() ?? "";
            var text = string.Join(' ', lines.Where(l => !l.StartsWith("Source:", StringComparison.Ordinal) && !l.StartsWith("Keywords:", StringComparison.Ordinal)));
            if (text.Length > 0) passages.Add(new GuidelinePassage(Slug(title), market, title, text, source, keywords));
        }

        foreach (var line in markdown.Split('\n'))
        {
            if (line.StartsWith("## ", StringComparison.Ordinal))
            {
                Flush();
                title = line[3..].Trim();
                body.Clear();
            }
            else if (title is not null)
            {
                body.Add(line);
            }
        }

        Flush();
        return passages;
    }

    private static string Slug(string title) => string.Concat(title.ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '-')).Trim('-');
}

/// <summary>Indexes the market's guideline passages and finds the ones that explain a loop. The query is built from the allow-listed loop fields only.</summary>
public sealed class GuidelineRetriever(IEmbedder embedder, IVectorIndex index, MarketPack pack)
{
    public string Collection => $"guidelines-{pack.Code}";
    /// <summary>The patient guide lives in its own collection so a patient question never retrieves a clinician rule note.</summary>
    public string GuideCollection => $"patient-guide-{pack.Code}";
    public IEmbedder Embedder => embedder;
    public IVectorIndex Index => index;

    public Task<int> IndexAsync(IReadOnlyList<GuidelinePassage> passages, CancellationToken ct) => IndexAsync(Collection, passages, ct);

    public async Task<int> IndexAsync(string collection, IReadOnlyList<GuidelinePassage> passages, CancellationToken ct)
    {
        await index.EnsureCollectionAsync(collection, embedder.Dimensions, ct);
        if (passages.Count == 0) return 0;
        var vectors = await embedder.EmbedAsync(passages.Select(p => $"{p.Title}. {p.Text} {p.Keywords}").ToList(), ct);
        // Batches of twelve: one large upsert on a slow laptop disk can outlast the client timeout (EC-AI-04 keeps it idempotent).
        foreach (var batch in passages.Zip(vectors).Select(z => (z.First, z.Second)).Chunk(12))
        {
            await index.UpsertAsync(collection, batch, ct);
        }
        return passages.Count;
    }

    public Task<IReadOnlyList<GuidelineHit>> SearchAsync(string query, int limit, CancellationToken ct) => SearchAsync(Collection, query, limit, ct);

    public async Task<IReadOnlyList<GuidelineHit>> SearchAsync(string collection, string query, int limit, CancellationToken ct)
    {
        var vector = (await embedder.EmbedAsync([query], ct))[0];
        return await index.SearchAsync(collection, vector, limit, ct);
    }

    /// <summary>What is embedded for a loop: its type, reason and value. Never the patient reference or anything from the record (EC-AI-03).</summary>
    public static string Query(SummaryInputLoop loop) =>
        $"{loop.Type} {loop.Reason} {loop.Value}".Replace('-', ' ').Replace("bp", "blood pressure").Replace("vl", "viral load");

    /// <summary>The best passage per loop, de-duplicated and tokenised G1, G2 ... in loop order, for the summary call.</summary>
    public async Task<IReadOnlyList<SummaryPassage>> ForLoopsAsync(IReadOnlyList<SummaryInputLoop> loops, float minScore, CancellationToken ct)
    {
        var chosen = new List<GuidelinePassage>();
        foreach (var loop in loops)
        {
            var hit = (await SearchAsync(Query(loop), 1, ct)).FirstOrDefault();
            if (hit is not null && hit.Score >= minScore && chosen.All(p => p.Id != hit.Passage.Id)) chosen.Add(hit.Passage);
        }

        return chosen.Select((p, i) => new SummaryPassage($"G{i + 1}", p.Id, p.Title, p.Text, p.Source)).ToList();
    }
}

public sealed class KnowledgeOptions
{
    public const string Section = "Knowledge";
    public string Embedder { get; set; } = "hashed";
    public string? QdrantUrl { get; set; }
    public float MinScore { get; set; } = 0.15f;
}

/// <summary>Indexes the guideline notes after the service starts, retrying while Qdrant is still coming up. Idempotent: the same passages map to the same points (EC-AI-04).</summary>
public sealed class GuidelineIndexer(GuidelineRetriever retriever, MarketPack pack, ILogger<GuidelineIndexer> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        for (var attempt = 1; attempt <= 6 && !ct.IsCancellationRequested; attempt++)
        {
            try
            {
                // Every pack is indexed, the current market first: the other markets' collections cost nothing and a MARKET switch needs no reindex.
                foreach (var code in MarketPack.Codes().OrderBy(c => c == pack.Code ? 0 : 1))
                {
                    var other = code == pack.Code ? pack : MarketPack.Load(code);
                    var n = await retriever.IndexAsync($"guidelines-{code}", GuidelineStore.Load(other), ct);
                    var g = await retriever.IndexAsync($"patient-guide-{code}", GuidelineStore.LoadFile(other, "patient-guide.md"), ct);
                    logger.LogInformation("Guideline index {Market}: {Count} guideline passages, {Guide} patient guide passages, in {Kind} with {Model}", code, n, g, retriever.Index.Kind, retriever.Embedder.Model);
                }
                return;
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
            {
                // The summary still works without passages; the worklist and rules never depended on them (EC-AI-05).
                logger.LogWarning("Guideline index attempt {Attempt} failed ({Reason}); retrying", attempt, e.GetType().Name);
                await Task.Delay(TimeSpan.FromSeconds(5 * attempt), ct);
            }
        }

        logger.LogWarning("Guideline index unavailable; summaries will carry no guideline citations");
    }
}
