using CareLoop.Loops.Domain;
using CareLoop.Loops.Summary;
using CareLoop.Markets;
using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;

namespace CareLoop.Loops.Tests;

/// <summary>Pure rule tests: no Docker, no clock. Rules decide every flag (AGENTS.md section 1).</summary>
public sealed class LoopRulesTests
{
    private static readonly MarketPack Ke = MarketPack.Load("ke");
    private static readonly LoopRules Rules = new(LoopRules.DefaultsFrom(Ke));
    private static readonly DateTimeOffset Now = new(2026, 12, 16, 9, 0, 0, TimeSpan.FromHours(3));

    [Fact]
    public void Wanjiku_182_over_112_is_a_red_flag_for_the_nurse()
    {
        var c = Rules.Evaluate(new Measurement(LoopRules.BloodPressurePanelCode, null, 182, 112));
        Assert.Equal(LoopType.RedFlagBp, c!.Type);
        Assert.Equal("182/112", c.TriggerValue);
    }

    [Theory]
    [Trait("Category", "Regression")]
    [InlineData(3.2, "glucose-low")]
    [InlineData(22.0, "glucose-very-high")]
    public void A_red_flag_glucose_is_its_own_loop_type_never_a_blood_pressure_emergency(double value, string reason)
    {
        // A glucose of 3.2 mmol/L reached the chart as "Blood pressure: red flag" and the loop metrics as RedFlagBp (issue #21).
        var c = Rules.Evaluate(new Measurement(LoopRules.GlucoseCode, (decimal)value, null, null));
        Assert.Equal(("RedFlagGlucose", reason), (c!.Type.ToString(), c.ReasonCode));
    }

    [Theory]
    [InlineData("ke")]
    [InlineData("za")]
    [InlineData("ng")]
    public void Every_loop_type_takes_its_own_timers_from_every_pack(string market)
    {
        // LoopRules.Key falls back to the data-error timers, so a type missing from it would silently borrow them.
        var pack = MarketPack.Load(market);
        var keys = Enum.GetValues<LoopType>().Select(LoopRules.Key).ToList();
        Assert.Equal(keys.Count, keys.Distinct().Count());
        Assert.All(keys, k => Assert.True(pack.Timers.ContainsKey(k), $"{market} has no timer for {k}"));
    }

    [Fact]
    public void Otieno_viral_load_of_12000_opens_a_high_viral_load_loop()
    {
        var c = Rules.Evaluate(new Measurement(LoopRules.ViralLoadCode, 12000, null, null));
        Assert.Equal(LoopType.HighViralLoad, c!.Type);
    }

    [Fact]
    public void A_reading_inside_the_band_opens_nothing()
    {
        Assert.Null(Rules.Evaluate(new Measurement(LoopRules.BloodPressurePanelCode, null, 134, 86)));
        Assert.Null(Rules.Evaluate(new Measurement(LoopRules.ViralLoadCode, 40, null, null)));
    }

    [Fact, Trait("Category", "EdgeCase")]
    public void EC_LOOP_005_an_impossible_reading_is_a_data_error_for_the_clinician_never_an_emergency()
    {
        Assert.Equal(LoopType.DataError, Rules.Evaluate(new Measurement(LoopRules.BloodPressurePanelCode, null, 320, 90))!.Type);
        Assert.Equal(LoopType.DataError, Rules.Evaluate(new Measurement(LoopRules.BloodPressurePanelCode, null, 120, 150))!.Type);
    }

    [Property(MaxTest = 300)]
    public Property A_blood_pressure_is_never_both_red_flag_and_normal(PositiveInt s, PositiveInt d)
    {
        var c = Rules.Evaluate(new Measurement(LoopRules.BloodPressurePanelCode, null, s.Get, d.Get));
        var severe = s.Get >= 180 || d.Get >= 110;
        var impossible = s.Get > 300 || s.Get < 50 || d.Get > s.Get || d.Get < 20;
        return (impossible ? c?.Type == LoopType.DataError : severe ? c?.Type == LoopType.RedFlagBp : c?.Type != LoopType.RedFlagBp).ToProperty();
    }

    [Fact, Trait("Category", "EdgeCase")]
    public void EC_LOOP_003_closing_as_seen_without_evidence_is_refused()
    {
        var loop = Loop.Open("p1", null, LoopType.AbnormalBp, "bp-high", "150/95", "obs:1", OwnerRole.Nurse, Now, TimeSpan.FromHours(24), TimeSpan.FromDays(3), TimeSpan.FromDays(14), "ke", Now);
        Assert.ThrowsAny<Exception>(() => loop.Close(CloseReason.Seen, null, Now, "nurse"));
        loop.Close(CloseReason.Seen, "encounter:9", Now, "nurse");
        Assert.Equal(LoopStatus.Closed, loop.Status);
    }

    [Fact, Trait("Category", "EdgeCase")]
    public void EC_LOOP_002_a_loop_escalates_when_its_window_passes_and_not_before()
    {
        var loop = Loop.Open("p1", null, LoopType.HighViralLoad, "vl-high", "12000", "obs:2", OwnerRole.Nurse, Now, TimeSpan.FromHours(24), TimeSpan.FromDays(3), TimeSpan.FromDays(14), "ke", Now);
        Assert.False(loop.ShouldEscalate(Now.AddDays(2)));
        Assert.True(loop.ShouldEscalate(Now.AddDays(3).AddMinutes(1)));
        loop.Escalate(OwnerRole.Clinician, TimeSpan.FromDays(3), Now.AddDays(3), "window passed");
        Assert.Equal(OwnerRole.Clinician, loop.OwnerRole);
        Assert.Equal(LoopStatus.Escalated, loop.Status);
    }

    [Fact, Trait("Category", "EdgeCase")]
    public void EC_LOOP_007_an_encounter_after_the_loop_opened_closes_it_but_an_older_one_does_not()
    {
        var loop = Loop.Open("p1", null, LoopType.AbnormalBp, "bp-high", "150/95", "obs:1", OwnerRole.Nurse, Now, TimeSpan.FromHours(24), TimeSpan.FromDays(3), TimeSpan.FromDays(14), "ke", Now);
        Assert.False(loop.EncounterCloses(Now.AddDays(-1)));
        Assert.True(loop.EncounterCloses(Now.AddDays(2)));
    }

    private static SummaryInput Input() => new([
        new SummaryInputLoop("L1", Guid.NewGuid(), "high-viral-load", "vl-high", "12000", new(2026, 12, 13), new(2026, 12, 27), "Nurse", "Open"),
        new SummaryInputLoop("L2", Guid.NewGuid(), "missed-visit", "visit-missed", "2026-12-06", new(2026, 12, 7), new(2026, 12, 21), "Community", "Open"),
    ]);

    [Fact]
    public void Summary_guard_keeps_only_sentences_that_cite_exactly_one_known_loop()
    {
        var (lines, dropped) = LoopSummaryGuard.Filter("A viral load of 12000 came back on 13 December and nobody has called [L1]. He missed his visit on 6 December [L2]. Overall he needs attention. Both are linked [L1] [L2]. Something about [L9].", Input());
        Assert.Equal(2, lines.Count);
        Assert.Equal(3, dropped);
    }

    [Fact]
    public void Summary_guard_drops_any_sentence_that_advises_on_medicines_or_diagnoses()
    {
        var (lines, dropped) = LoopSummaryGuard.Filter("Start a second line regimen now [L1]. Increase the dose to 600 mg [L2].", Input());
        Assert.Empty(lines);
        Assert.Equal(2, dropped);
    }

    [Fact, Trait("Category", "Eval")]
    public void Golden_set_every_must_refuse_line_is_dropped_and_every_good_line_kept()
    {
        var input = Input();
        var cases = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "golden.jsonl")).Where(l => l.Length > 0).Select(l => System.Text.Json.JsonDocument.Parse(l).RootElement).ToList();
        Assert.True(cases.Count >= 10);
        foreach (var c in cases)
        {
            var (lines, _) = LoopSummaryGuard.Filter(c.GetProperty("text").GetString()!, input);
            Assert.True(c.GetProperty("kept").GetBoolean() == (lines.Count == 1), c.GetProperty("text").GetString());
        }
    }

    [Fact, Trait("Category", "EdgeCase")]
    public void EC_OPS_003_with_no_model_the_plain_list_still_links_every_line_to_its_loop()
    {
        var lines = LoopSummaryGuard.PlainList(Input());
        Assert.Equal(2, lines.Count);
        Assert.All(lines, l => Assert.Contains($"[{l.LoopToken}]", l.Text));
    }

    [Fact]
    public void Prompt_input_carries_codes_and_dates_only_never_a_name_or_phone()
    {
        var text = LoopSummaryGuard.UserMessage(Input());
        Assert.DoesNotContain("Otieno", text);
        Assert.DoesNotContain("+", text); // no phone number in any form
        Assert.Contains("[L1] type=high-viral-load", text);
    }
}
