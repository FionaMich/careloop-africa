using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace CareLoop.Markets;

/// <summary>
/// Everything that differs between countries, loaded from <c>markets/&lt;code&gt;/pack.json</c> (ADR 0004).
/// The core never holds a country value: a test greps for one and fails the build (EC-MKT-04).
/// </summary>
public sealed record MarketPack
{
    public required string Code { get; init; }
    public required string Country { get; init; }
    public required string TimeZone { get; init; }
    public required IReadOnlyList<string> Languages { get; init; }
    public required string DefaultLanguage { get; init; }
    /// <summary>How each language names itself, for screens and prompts; the core never spells a language name (EC-MKT-04).</summary>
    public IReadOnlyDictionary<string, string> LanguageNames { get; init; } = new Dictionary<string, string>();
    public string LanguageName(string code) => LanguageNames.GetValueOrDefault(code, code);
    public string LanguageList() => string.Join(", ", Languages.Select(l => $"{LanguageName(l)} ({l})"));
    public required IReadOnlyList<string> EmergencyNumbers { get; init; }
    public required PhoneRules Phone { get; init; }
    public required IReadOnlyList<string> IdTypes { get; init; }
    public required string Record { get; init; }
    public required string Region { get; init; }
    public required string Law { get; init; }
    public required int AgeOfConsent { get; init; }
    public required string UssdCode { get; init; }
    public required string CommunityWorkerTitle { get; init; }
    public required IReadOnlyDictionary<string, LoopTimer> Timers { get; init; }
    public required Thresholds Thresholds { get; init; }
    public required IReadOnlyDictionary<string, string> Consent { get; init; }
    public required IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Templates { get; init; }
    public required IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Ussd { get; init; }
    /// <summary>Words that would reveal a condition, medicine, clinic type or result. Every template is tested against it (EC-MSG-01).</summary>
    public required IReadOnlyList<string> DenyList { get; init; }
    public required bool TemplatesReviewedBySpeaker { get; init; }

    /// <summary>The spoken greeting before a clinic call is connected, and the text-to-speech voice per language (Africa's Talking Say).</summary>
    public VoiceSettings? Voice { get; init; }

    /// <summary>Airtime and data a clinic may send as thanks, in the market's currency and inside the provider's per-country limits.</summary>
    public RewardRules? Rewards { get; init; }

    /// <summary>The amount as Africa's Talking writes it: currency code, a space, two decimals.</summary>
    public string Money(decimal amount) => $"{Rewards?.Currency ?? "USD"} {amount.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)}";

    public TimeZoneInfo Zone => TimeZoneInfo.FindSystemTimeZoneById(TimeZone);

    public string LanguageOrDefault(string? requested) =>
        requested is not null && Languages.Contains(requested, StringComparer.OrdinalIgnoreCase) ? requested.ToLowerInvariant() : DefaultLanguage;

    /// <summary>Fills <c>{name}</c> placeholders. A missing placeholder is a bug, so it throws rather than sending a broken message.</summary>
    public string Render(string templateKey, string language, IReadOnlyDictionary<string, string>? args = null)
    {
        if (!Templates.TryGetValue(templateKey, out var byLanguage))
        {
            throw new KeyNotFoundException($"No template '{templateKey}' in market {Code}");
        }

        var text = byLanguage[LanguageOrDefault(language)];
        var filled = Regex.Replace(text, @"\{(\w+)\}", m =>
            args is not null && args.TryGetValue(m.Groups[1].Value, out var v) ? v : throw new ArgumentException($"Template '{templateKey}' needs '{m.Groups[1].Value}'"));
        return filled.Normalize(System.Text.NormalizationForm.FormC);
    }

    /// <summary>The first deny-listed word found in a text, or null. Case-insensitive, whole words, marks folded so "Yorùbá" and "Yoruba" match alike.</summary>
    public string? RevealingWord(string text)
    {
        var folded = Fold(text);
        foreach (var word in DenyList)
        {
            if (Regex.IsMatch(folded, $@"(?<![\p{{L}}\p{{N}}]){Regex.Escape(Fold(word))}(?![\p{{L}}\p{{N}}])", RegexOptions.IgnoreCase))
            {
                return word;
            }
        }

        return null;
    }

    // A table, not Normalize(FormD): the repository runs with InvariantGlobalization, where Normalize leaves non-ASCII text unchanged (EC-MKT-05).
    private const string Marked = "àáâãäèéêëìíîïòóôõöùúûüñǹńýÿẹọṣịụṅḿç";
    private const string Plain = "aaaaaeeeeiiiiooooouuuunnnyyeosiunmc";

    /// <summary>Lower-cases and strips tone marks and dots, so "Yorùbá" and "yoruba" compare equal.</summary>
    public static string FoldMarks(string s) =>
        new(s.ToLowerInvariant().Where(c => c is < '\u0300' or > '\u036F').Select(c => Marked.IndexOf(c) is var i and >= 0 ? Plain[i] : c).ToArray());

    private static string Fold(string s) => FoldMarks(s);

    /// <summary>GSM-7 fits 160 characters a segment; any character outside it (Yoruba dots and tones, isiZulu is fine) forces UCS-2 at 70 (EC-MKT-01).</summary>
    public static int SmsSegments(string text)
    {
        var ucs2 = text.Normalize(System.Text.NormalizationForm.FormC).Any(c => !Gsm7.Contains(c));
        var per = ucs2 ? 70 : 160;
        var multi = ucs2 ? 67 : 153;
        return text.Length <= per ? 1 : (int)Math.Ceiling(text.Length / (double)multi);
    }

    private const string Gsm7 = "@£$¥èéùìòÇ\nØø\rÅåΔ_ΦΓΛΩΠΨΣΘΞÆæßÉ !\"#¤%&'()*+,-./0123456789:;<=>?¡ABCDEFGHIJKLMNOPQRSTUVWXYZÄÖÑÜ§¿abcdefghijklmnopqrstuvwxyzäöñüà^{}\\[~]|€";

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        Converters = { new JsonStringEnumConverter() },
    };

    public static MarketPack Load(string code, string? marketsDir = null)
    {
        var dir = marketsDir ?? Environment.GetEnvironmentVariable("MARKETS_DIR") ?? FindMarketsDir();
        var path = Path.Combine(dir, code.ToLowerInvariant(), "pack.json");
        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"No market pack at {path}. Set MARKET to ke, za or ng and MARKETS_DIR to the markets folder.", path);
        }

        return JsonSerializer.Deserialize<MarketPack>(File.ReadAllText(path), Json) ?? throw new InvalidDataException(path);
    }

    /// <summary>The pack named by <c>MARKET</c> (default <c>ke</c>, the first market built).</summary>
    public static MarketPack Current() => Load(Environment.GetEnvironmentVariable("MARKET") ?? "ke");

    public static IEnumerable<string> Codes(string? marketsDir = null) =>
        Directory.GetDirectories(marketsDir ?? Environment.GetEnvironmentVariable("MARKETS_DIR") ?? FindMarketsDir())
            .Where(d => File.Exists(Path.Combine(d, "pack.json")))
            .Select(d => Path.GetFileName(d)!)
            .OrderBy(c => c);

    /// <summary>The markets folder in use: <c>MARKETS_DIR</c>, or the one found above the binary. Country files such as guidelines.md sit beside pack.json.</summary>
    public static string MarketsDir(string? marketsDir = null) => marketsDir ?? Environment.GetEnvironmentVariable("MARKETS_DIR") ?? FindMarketsDir();

    private static string FindMarketsDir()
    {
        // Walks up from the binary (tests, dotnet run) until it finds markets/; containers copy markets/ next to the app.
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "markets");
            if (Directory.Exists(candidate) && Directory.GetDirectories(candidate).Any(d => File.Exists(Path.Combine(d, "pack.json"))))
            {
                return candidate;
            }
        }

        throw new DirectoryNotFoundException("markets/ not found above " + AppContext.BaseDirectory);
    }
}

public sealed record PhoneRules(string CountryCode, string TrunkPrefix, int NationalLength, string MobilePrefixes)
{
    /// <summary>Local forms (0712 345 678, 712345678, +254712345678, 254712345678) to E.164, or null when it is not a number of this country (EC-MKT-02).</summary>
    public string? ToE164(string raw)
    {
        var digits = new string(raw.Where(char.IsDigit).ToArray());
        if (raw.TrimStart().StartsWith('+') || digits.StartsWith(CountryCode) && digits.Length == CountryCode.Length + NationalLength)
        {
            if (!digits.StartsWith(CountryCode)) return null;
            digits = digits[CountryCode.Length..];
        }
        else if (digits.StartsWith(TrunkPrefix) && digits.Length == TrunkPrefix.Length + NationalLength)
        {
            digits = digits[TrunkPrefix.Length..];
        }

        if (digits.Length != NationalLength || !Regex.IsMatch(digits, $"^(?:{MobilePrefixes})"))
        {
            return null;
        }

        return $"+{CountryCode}{digits}";
    }
}

/// <summary>Hours to the first contact attempt, days before escalation to the next owner, days to close with evidence or be counted as lost.</summary>
public sealed record VoiceSettings(IReadOnlyDictionary<string, string> Greeting, IReadOnlyDictionary<string, string> Voices);

public sealed record RewardRules(string Currency, decimal Airtime, decimal AirtimeMin, decimal AirtimeMax, decimal AirtimeDailyCap, int DataMb, string DataValidity);

/// <summary>ActionableDays: how old a reading may be when first read and still open a loop; null for types whose clock starts at a missed date (issue #23).</summary>
public sealed record LoopTimer(int FirstContactHours, int EscalateDays, int CloseDays, string FirstOwner, string EscalateTo, string Source, int? ActionableDays = null);

public sealed record Thresholds(BloodPressure BloodPressure, Glucose Glucose, ViralLoad ViralLoad);

public sealed record BloodPressure(int AbnormalSystolic, int AbnormalDiastolic, int RedFlagSystolic, int RedFlagDiastolic, int ImpossibleSystolicAbove, int ImpossibleSystolicBelow, string Source);

/// <summary>mmol/L. Random glucose at or above Abnormal opens a loop; RedFlagHigh or below RedFlagLow is an emergency.</summary>
public sealed record Glucose(double Abnormal, double RedFlagHigh, double RedFlagLow, double ImpossibleAbove, string Source);

public sealed record ViralLoad(int CopiesPerMl, string Source);
