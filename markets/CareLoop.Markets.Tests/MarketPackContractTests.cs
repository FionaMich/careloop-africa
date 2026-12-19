using System.Text;
using CareLoop.Markets;
using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;

namespace CareLoop.Markets.Tests;

/// <summary>
/// The same contract for every country. <c>make test MARKET=za</c> sets MARKET and this class runs against that pack;
/// <see cref="EveryPack"/> also runs the whole set over all three so CI never depends on the variable.
/// </summary>
public sealed class MarketPackContractTests
{
    public static TheoryData<string> EveryPack => [.. MarketPack.Codes()];

    private static MarketPack Pack(string code) => MarketPack.Load(code);

    [Fact]
    public void The_MARKET_variable_selects_the_pack_and_defaults_to_Kenya()
    {
        var expected = Environment.GetEnvironmentVariable("MARKET") ?? "ke";
        Assert.Equal(expected, MarketPack.Current().Code);
    }

    [Theory]
    [MemberData(nameof(EveryPack))]
    [Trait("Category", "EdgeCase")]
    public void EC_MSG_01_no_template_or_ussd_screen_names_a_condition_medicine_clinic_type_or_result(string code)
    {
        var pack = Pack(code);
        var offenders = new List<string>();
        foreach (var (key, byLanguage) in pack.Templates.Concat(pack.Ussd))
        {
            foreach (var (language, text) in byLanguage)
            {
                if (pack.RevealingWord(text) is { } word)
                {
                    offenders.Add($"{code}/{key}/{language} contains '{word}'");
                }
            }
        }

        Assert.Empty(offenders);
    }

    [Theory]
    [MemberData(nameof(EveryPack))]
    public void The_deny_list_catches_a_revealing_message_in_each_language(string code)
    {
        var pack = Pack(code);
        Assert.Equal("HIV", pack.RevealingWord("Your HIV result is ready"));
        Assert.NotNull(pack.RevealingWord("Please collect your result"));
        Assert.Null(pack.RevealingWord("Your clinic would like to see you"));
    }

    [Theory]
    [MemberData(nameof(EveryPack))]
    public void Every_template_exists_in_every_language_of_the_pack_and_renders(string code)
    {
        var pack = Pack(code);
        var args = new Dictionary<string, string> { ["ussd"] = pack.UssdCode, ["day"] = "Thursday", ["code"] = "123456", ["d1"] = "Mon", ["d2"] = "Tue", ["d3"] = "Wed", ["amount"] = "KES 50.00" };
        foreach (var (key, byLanguage) in pack.Templates)
        {
            Assert.Equal(pack.Languages.Order(), byLanguage.Keys.Order());
            foreach (var language in pack.Languages)
            {
                var text = pack.Render(key, language, args);
                Assert.DoesNotContain("{", text);
                Assert.InRange(MarketPack.SmsSegments(text), 1, 2);
            }
        }
    }

    [Theory]
    [MemberData(nameof(EveryPack))]
    public void A_missing_placeholder_refuses_to_render_rather_than_send_a_broken_message(string code)
    {
        Assert.Throws<ArgumentException>(() => Pack(code).Render("sign-in-code", Pack(code).DefaultLanguage));
    }

    [Theory]
    [MemberData(nameof(EveryPack))]
    [Trait("Category", "EdgeCase")]
    public void EC_MSG_07_an_unknown_or_missing_language_falls_back_to_the_pack_default(string code)
    {
        var pack = Pack(code);
        Assert.Equal(pack.DefaultLanguage, pack.LanguageOrDefault(null));
        Assert.Equal(pack.DefaultLanguage, pack.LanguageOrDefault("xx"));
        Assert.Equal("en", pack.LanguageOrDefault("EN"));
    }

    [Theory]
    [MemberData(nameof(EveryPack))]
    public void Emergency_numbers_time_zone_consent_and_a_timer_for_every_loop_type_are_present(string code)
    {
        var pack = Pack(code);
        Assert.NotEmpty(pack.EmergencyNumbers);
        Assert.All(pack.EmergencyNumbers, n => Assert.Matches("^[0-9]{3,5}$", n));
        Assert.Equal(TimeSpan.Zero, pack.Zone.GetUtcOffset(new DateTime(2026, 7, 1)) - pack.Zone.GetUtcOffset(new DateTime(2026, 1, 1)));
        Assert.Equal(pack.Languages.Order(), pack.Consent.Keys.Order());
        foreach (var type in LoopTypes)
        {
            Assert.True(pack.Timers.ContainsKey(type), $"{code} has no timer for {type}");
            Assert.False(string.IsNullOrWhiteSpace(pack.Timers[type].Source), $"{code}/{type} timer has no source");
        }

        Assert.True(pack.Thresholds.BloodPressure.RedFlagSystolic > pack.Thresholds.BloodPressure.AbnormalSystolic);
        Assert.True(pack.Thresholds.Glucose.RedFlagHigh > pack.Thresholds.Glucose.Abnormal);
    }

    public static readonly string[] LoopTypes = ["abnormal-bp", "red-flag-bp", "abnormal-glucose", "red-flag-glucose", "high-viral-load", "missed-visit", "missed-refill", "referral", "data-error"];

    public static readonly string[] ReadingTypes = ["abnormal-bp", "red-flag-bp", "abnormal-glucose", "red-flag-glucose", "high-viral-load", "data-error"];

    [Theory]
    [MemberData(nameof(EveryPack))]
    [Trait("Category", "Regression")]
    public void Every_reading_timer_has_an_actionable_window_and_the_missed_date_timers_have_none(string code)
    {
        var pack = Pack(code);
        foreach (var type in ReadingTypes)
        {
            Assert.True(pack.Timers[type].ActionableDays > 0, $"{code}/{type} has no actionableDays, so a year-old reading would open a loop (issue #23)");
        }

        foreach (var type in LoopTypes.Except(ReadingTypes))
        {
            Assert.Null(pack.Timers[type].ActionableDays);
        }

        Assert.True(pack.Timers["red-flag-bp"].ActionableDays < pack.Timers["abnormal-bp"].ActionableDays, "an emergency goes stale sooner than a raised reading");
    }

    [Theory]
    [InlineData("ke", "0712 345 678", "+254712345678")]
    [InlineData("ke", "712345678", "+254712345678")]
    [InlineData("ke", "+254 712 345 678", "+254712345678")]
    [InlineData("ke", "254712345678", "+254712345678")]
    [InlineData("ke", "0112345678", "+254112345678")]
    [InlineData("za", "082 123 4567", "+27821234567")]
    [InlineData("za", "+27 82 123 4567", "+27821234567")]
    [InlineData("za", "0612345678", "+27612345678")]
    [InlineData("ng", "0803 123 4567", "+2348031234567")]
    [InlineData("ng", "08031234567", "+2348031234567")]
    [InlineData("ng", "+234 803 123 4567", "+2348031234567")]
    [InlineData("ng", "09012345678", "+2349012345678")]
    [Trait("Category", "EdgeCase")]
    public void EC_MKT_02_a_local_number_is_normalised_to_E164_by_the_country_pack(string code, string raw, string e164) =>
        Assert.Equal(e164, Pack(code).Phone.ToE164(raw));

    [Theory]
    [InlineData("ke", "+27821234567")]
    [InlineData("ke", "0212345678")]
    [InlineData("ke", "07123")]
    [InlineData("za", "+254712345678")]
    [InlineData("ng", "0712345678")]
    public void A_number_from_another_country_or_a_landline_is_refused_not_guessed(string code, string raw) =>
        Assert.Null(Pack(code).Phone.ToE164(raw));

    [Property(MaxTest = 200)]
    public Property Normalisation_never_throws_and_only_ever_returns_E164_of_this_country(NonNull<string> raw)
    {
        var pack = Pack("ke");
        var result = pack.Phone.ToE164(raw.Get);
        return (result is null || (result.StartsWith("+254") && result.Length == 13 && result.Skip(1).All(char.IsDigit))).ToProperty();
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void EC_MKT_01_a_Yoruba_template_keeps_its_dots_and_tone_marks_and_is_counted_as_UCS2()
    {
        var pack = Pack("ng");
        var text = pack.Render("clinic-wants-to-see-you", "yo", new Dictionary<string, string> { ["ussd"] = pack.UssdCode });
        Assert.Contains("ẹ", text);
        Assert.Contains("ọ́", text.Normalize(NormalizationForm.FormD).Normalize(NormalizationForm.FormC));
        Assert.True(text.IsNormalized(NormalizationForm.FormC));
        Assert.Equal(1, MarketPack.SmsSegments(text));
        Assert.Equal(2, MarketPack.SmsSegments(new string('ẹ', 71)));
        Assert.Equal(1, MarketPack.SmsSegments(new string('a', 160)));
    }

    [Fact]
    public void Every_pack_says_whether_a_speaker_has_reviewed_its_templates()
    {
        // Honest status: until a speaker signs each language off, nothing may be sent for real (AGENTS.md section 6).
        foreach (var code in MarketPack.Codes())
        {
            Assert.False(Pack(code).TemplatesReviewedBySpeaker, $"{code}: record the reviewer in the pack comment before setting this true");
        }
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void EC_MKT_05_a_deny_listed_word_is_caught_with_or_without_its_tone_marks()
    {
        // InvariantGlobalization makes string.Normalize a no-op for non-ASCII text, so the fold is a table, not a normalisation.
        var pack = Pack("ng");
        Assert.Equal("àtọ̀gbẹ", pack.RevealingWord("Abajade re: atogbe"));
        Assert.Equal("hawan jini", pack.RevealingWord("Kana da HAWAN JINI"));
        Assert.Equal("yoruba", MarketPack.FoldMarks("Yorùbá"));
        Assert.Null(pack.RevealingWord("Ìwọ ni a ń retí ní ilé ìwòsàn"));
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void EC_MKT_04_no_country_value_is_written_into_the_core()
    {
        var root = RepositoryRoot();
        var core = new[] { "services", "gateway" }.Select(d => Path.Combine(root, d)).Where(Directory.Exists);
        var countryWords = new[] { "Kenya", "Nairobi", "Kiswahili", "+254", "South Africa", "isiZulu", "+27", "Nigeria", "Yoruba", "Hausa", "+234", "\"999\"", "\"112\"", "\"10177\"" };
        var hits = new List<string>();
        foreach (var file in core.SelectMany(d => Directory.EnumerateFiles(d, "*.cs", SearchOption.AllDirectories)))
        {
            if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") || file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}") || file.Contains("Migrations"))
            {
                continue;
            }

            var text = File.ReadAllText(file);
            hits.AddRange(countryWords.Where(w => text.Contains(w, StringComparison.Ordinal)).Select(w => $"{Path.GetRelativePath(root, file)} contains {w}"));
        }

        Assert.Empty(hits);
    }

    /// <summary>Every service keeps its own copy of the events it consumes, so the queue must match them by short name, never by namespace (EC-SVC-03).</summary>
    [Fact, Trait("Category", "EdgeCase")]
    public void EC_SVC_03_every_integration_event_carries_its_short_name_as_message_identity()
    {
        var root = RepositoryRoot();
        var missing = new List<string>();
        foreach (var file in Directory.EnumerateFiles(Path.Combine(root, "services"), "Events.cs", SearchOption.AllDirectories).Where(f => f.Contains("Contracts")))
        {
            var lines = File.ReadAllLines(file);
            for (var i = 0; i < lines.Length; i++)
            {
                var m = System.Text.RegularExpressions.Regex.Match(lines[i], @"public sealed record (\w+)\(.*\) : IntegrationEvent");
                if (m.Success && (i == 0 || lines[i - 1].Trim() != $"[MessageIdentity(\"{m.Groups[1].Value}\")]"))
                {
                    missing.Add($"{Path.GetRelativePath(root, file)}: {m.Groups[1].Value}");
                }
            }
        }

        Assert.Empty(missing);
    }

    private static string RepositoryRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "CareLoopAfrica.slnx")))
            {
                return dir.FullName;
            }
        }

        throw new DirectoryNotFoundException("repository root");
    }

    [Theory, Trait("Category", "EdgeCase")]
    [MemberData(nameof(EveryPack))]
    public void EC_MSG_012_the_call_greeting_and_the_reward_rules_exist_for_every_language_and_stay_inside_the_provider_limits(string code)
    {
        var pack = Pack(code);
        Assert.NotNull(pack.Voice);
        Assert.NotNull(pack.Rewards);
        Assert.Equal(pack.Languages.Order(), pack.Voice!.Greeting.Keys.Order());
        Assert.Equal(pack.Languages.Order(), pack.Voice.Voices.Keys.Order());
        Assert.All(pack.Voice.Greeting.Values, g => Assert.Null(pack.RevealingWord(g)));
        var r = pack.Rewards!;
        Assert.Matches("^[A-Z]{3}$", r.Currency);
        Assert.InRange(r.Airtime, r.AirtimeMin, r.AirtimeMax);
        Assert.True(r.AirtimeDailyCap >= r.Airtime, "the daily cap must allow at least one thank-you");
        Assert.Contains(r.DataValidity, new[] { "Day", "Week", "BiWeek", "Month", "Quarterly" });
        Assert.Equal($"{r.Currency} 50.00", pack.Money(50));
    }
}
