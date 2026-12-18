using CareLoop.Loops.Summary;
using CareLoop.Markets;

namespace CareLoop.Loops.Knowledge;

/// <summary>Reads <c>markets/&lt;code&gt;/guidelines.md</c>: one passage per <c>##</c> heading, the heading's slug as its id.</summary>
public static class GuidelineStore
{
    public static IReadOnlyList<GuidelinePassage> Load(MarketPack pack, string? marketsDir = null)
    {
        var path = Path.Combine(MarketPack.MarketsDir(marketsDir), pack.Code, "guidelines.md");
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
            var text = string.Join(' ', lines.Where(l => !l.StartsWith("Source:", StringComparison.Ordinal)));
            if (text.Length > 0) passages.Add(new GuidelinePassage(Slug(title), market, title, text, source));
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
    public IEmbedder Embedder => embedder;
    public IVectorIndex Index => index;

    public async Task<int> IndexAsync(IReadOnlyList<GuidelinePassage> passages, CancellationToken ct)
    {
        await index.EnsureCollectionAsync(Collection, embedder.Dimensions, ct);
        if (passages.Count == 0) return 0;
        var vectors = await embedder.EmbedAsync(passages.Select(p => $"{p.Title}. {p.Text}").ToList(), ct);
        await index.UpsertAsync(Collection, passages.Zip(vectors).Select(z => (z.First, z.Second)).ToList(), ct);
        return passages.Count;
    }

    public async Task<IReadOnlyList<GuidelineHit>> SearchAsync(string query, int limit, CancellationToken ct)
    {
        var vector = (await embedder.EmbedAsync([query], ct))[0];
        return await index.SearchAsync(Collection, vector, limit, ct);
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
        var passages = GuidelineStore.Load(pack);
        for (var attempt = 1; attempt <= 6 && !ct.IsCancellationRequested; attempt++)
        {
            try
            {
                var n = await retriever.IndexAsync(passages, ct);
                logger.LogInformation("Guideline index {Collection}: {Count} passages in {Kind} with {Model}", retriever.Collection, n, retriever.Index.Kind, retriever.Embedder.Model);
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
