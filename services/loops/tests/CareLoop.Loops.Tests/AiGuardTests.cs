using System.Text.Json;
using CareLoop.Loops.Domain;
using CareLoop.Loops.Summary;
using CareLoop.Markets;

namespace CareLoop.Loops.Tests;

/// <summary>The guards around every AI feature, as pure functions: no container, no network, no model.</summary>
public sealed class AiGuardTests
{
    private static readonly MarketPack Ke = MarketPack.Load("ke");
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);

    private static Loop LoopWithTwoSteps()
    {
        var loop = Loop.Open("KE-TST-000001", null, LoopType.RedFlagBp, "bp-severe", "182/112", "obs-1", OwnerRole.Clinician, Now.AddDays(-3), TimeSpan.FromHours(4), TimeSpan.FromDays(1), TimeSpan.FromDays(7), "ke", Now.AddDays(-3));
        loop.MarkContacted("sms", Now.AddDays(-2));
        return loop;
    }

    private static readonly IReadOnlyDictionary<string, decimal> Rules = new Dictionary<string, decimal> { ["red-flag-bp.first-contact-hours"] = 4m };

    private static string StallDraft(string stalledAt = "S2", string action = "call-patient", string why = "The SMS went out but nobody followed it with a call.", object? ruleChange = null) =>
        JsonSerializer.Serialize(new { stalled_at = stalledAt, why, proposed_action = action, rule_change = ruleChange });

    // EC-AI-06

    [Fact, Trait("Category", "EdgeCase")]
    public void EC_AI_006_every_model_family_is_priced_from_the_table_and_a_dated_id_uses_its_family_rate()
    {
        foreach (var (family, (input, output)) in AiCosts.PerMillionTokens)
        {
            Assert.Equal((1_000_000 * input + 1_000_000 * output) / 1_000_000m, AiCosts.Usd(family, 1_000_000, 1_000_000));
            Assert.Equal(AiCosts.Usd(family, 1200, 300), AiCosts.Usd(family + "-20260401", 1200, 300));
        }
        Assert.Equal(0.004m + 0.002m, AiCosts.Usd("claude-opus-5-5", 1000, 100));
    }

    [Fact, Trait("Category", "EdgeCase")]
    public void EC_AI_006_an_unknown_model_is_priced_at_the_opus_rate_so_the_budget_stops_early_rather_than_late()
    {
        Assert.Equal(AiCosts.Usd("claude-opus-5-5", 5000, 500), AiCosts.Usd("some-future-model", 5000, 500));
        Assert.Equal(0m, AiCosts.Usd("claude-haiku-5-5", 0, 0));
    }

    // EC-AI-08

    [Fact, Trait("Category", "EdgeCase")]
    public void EC_AI_008_a_well_formed_stall_review_is_kept_as_a_draft_with_its_rule_change()
    {
        var loop = LoopWithTwoSteps();
        var record = StallReviewGuard.Accept(StallDraft(ruleChange: new { key = "red-flag-bp.first-contact-hours", proposed_value = 8, why = "Four hours is shorter than the clinic's call round." }), loop, Rules, "test-model", Now);
        Assert.NotNull(record);
        Assert.Equal(StallReviewStatus.Draft, record.Status);
        Assert.Equal(2, record.StalledAtStep);
        Assert.Equal("call-patient", record.ProposedAction);
        Assert.Equal(8m, record.RuleProposedValue);
        Assert.Equal(loop.Id, record.LoopId);
    }

    [Theory, Trait("Category", "EdgeCase")]
    [InlineData("S3")]
    [InlineData("S0")]
    [InlineData("step 2")]
    public void EC_AI_008_a_step_token_outside_the_loop_is_refused(string stalledAt) =>
        Assert.Null(StallReviewGuard.Accept(StallDraft(stalledAt: stalledAt), LoopWithTwoSteps(), Rules, "m", Now));

    [Fact, Trait("Category", "EdgeCase")]
    public void EC_AI_008_an_action_outside_the_allow_list_is_refused() =>
        Assert.Null(StallReviewGuard.Accept(StallDraft(action: "change-medicine"), LoopWithTwoSteps(), Rules, "m", Now));

    [Fact, Trait("Category", "EdgeCase")]
    public void EC_AI_008_a_rule_key_that_does_not_exist_is_refused() =>
        Assert.Null(StallReviewGuard.Accept(StallDraft(ruleChange: new { key = "no-such-rule", proposed_value = 8, why = "because" }), LoopWithTwoSteps(), Rules, "m", Now));

    [Theory, Trait("Category", "EdgeCase")]
    [InlineData(17)]
    [InlineData(0.5)]
    public void EC_AI_008_a_rule_value_outside_a_quarter_to_four_times_the_current_is_refused(double proposed) =>
        Assert.Null(StallReviewGuard.Accept(StallDraft(ruleChange: new { key = "red-flag-bp.first-contact-hours", proposed_value = proposed, why = "because" }), LoopWithTwoSteps(), Rules, "m", Now));

    [Fact, Trait("Category", "EdgeCase")]
    public void EC_AI_008_a_value_at_the_edge_of_the_band_is_kept()
    {
        Assert.NotNull(StallReviewGuard.Accept(StallDraft(ruleChange: new { key = "red-flag-bp.first-contact-hours", proposed_value = 16, why = "because" }), LoopWithTwoSteps(), Rules, "m", Now));
        Assert.NotNull(StallReviewGuard.Accept(StallDraft(ruleChange: new { key = "red-flag-bp.first-contact-hours", proposed_value = 1, why = "because" }), LoopWithTwoSteps(), Rules, "m", Now));
    }

    [Theory, Trait("Category", "EdgeCase")]
    [InlineData("The nurse should double the dose and call.")]
    [InlineData("Tell the patient to come in tomorrow.")]
    [InlineData("Likely a diagnosis of hypertensive crisis.")]
    public void EC_AI_008_a_review_that_advises_is_refused(string why) =>
        Assert.Null(StallReviewGuard.Accept(StallDraft(why: why), LoopWithTwoSteps(), Rules, "m", Now));

    [Fact, Trait("Category", "EdgeCase")]
    public void EC_AI_008_unreadable_json_is_refused() =>
        Assert.Null(StallReviewGuard.Accept("{not json", LoopWithTwoSteps(), Rules, "m", Now));

    // EC-AI-09

    [Theory, Trait("Category", "EdgeCase")]
    [InlineData("en", "I have chest pain since this morning")]
    [InlineData("sw", "Siwezi kupumua vizuri")]
    [InlineData("zu", "Angikwazi ukuphefumula kahle")]
    [InlineData("xh", "Andikwazi ukuphefumla")]
    [InlineData("af", "Ek kan nie asemhaal nie")]
    [InlineData("st", "Ha ke kgone ho hema")]
    [InlineData("ha", "Ba zan iya numfashi ba")]
    [InlineData("yo", "Mo ní ìrora àyà")]
    [InlineData("pcm", "I no fit breathe well")]
    [InlineData("ig", "Enwere m mgbu obi")]
    public void EC_AI_009_a_danger_sign_in_each_language_is_a_red_flag(string language, string question)
    {
        Assert.NotEmpty(language);
        Assert.True(PatientHelper.IsRedFlag(question), $"{language}: '{question}' should be a red flag");
    }

    [Theory, Trait("Category", "EdgeCase")]
    [InlineData("What time does the clinic open on Tuesday?")]
    [InlineData("Je, naweza kubadilisha siku ya miadi yangu?")]
    [InlineData("How do I reschedule my visit?")]
    public void EC_AI_009_a_routine_question_is_not_a_red_flag(string question) => Assert.False(PatientHelper.IsRedFlag(question));

    [Fact, Trait("Category", "EdgeCase")]
    public void EC_AI_009_the_emergency_answer_carries_every_number_of_the_pack_in_every_language_without_a_model()
    {
        foreach (var code in MarketPack.Codes())
        {
            var pack = MarketPack.Load(code);
            Assert.NotEmpty(pack.EmergencyNumbers);
            foreach (var language in pack.Languages)
            {
                var answer = PatientHelper.EmergencyAnswer(pack, language);
                Assert.True(answer.Emergency);
                Assert.True(answer.SeeClinic);
                Assert.Equal("emergency", answer.Kind);
                Assert.Empty(answer.Cited);
                foreach (var number in pack.EmergencyNumbers) Assert.Contains(number, answer.Text);
            }
        }
    }

    // EC-AI-10

    private static readonly IReadOnlyList<SummaryPassage> Passages =
    [
        new("P1", "if-a-dose-was-missed", "If a dose was missed", "Take the next one at the usual time and tell the clinic at the next visit.", "patient guide"),
        new("P2", "taking-medicines-at-the-same-time", "Taking medicines at the same time each day", "A fixed time each day makes it easier to remember.", "patient guide"),
    ];

    private static string HelperDraft(string answer, string[] cited, bool seeClinic = false) => JsonSerializer.Serialize(new { answer, cited, see_clinic = seeClinic });

    [Fact, Trait("Category", "EdgeCase")]
    public void EC_AI_010_a_clean_cited_answer_is_kept()
    {
        var answer = PatientHelper.Accept(HelperDraft("Take the next one at the usual time and tell the clinic at your next visit [P1].", ["P1"], true), Passages);
        Assert.NotNull(answer);
        Assert.Equal(["P1"], answer.Cited);
        Assert.True(answer.SeeClinic);
        Assert.False(answer.Emergency);
        Assert.Equal("answered", answer.Kind);
    }

    [Theory, Trait("Category", "EdgeCase")]
    [InlineData("Take two tablets tonight to catch up.")]
    [InlineData("Your dose can go up to 10 mg.")]
    [InlineData("Keep taking your amlodipine as before.")]
    [InlineData("You should double it tomorrow.")]
    public void EC_AI_010_an_answer_that_names_a_medicine_or_a_dose_is_dropped(string text) =>
        Assert.Null(PatientHelper.Accept(HelperDraft(text, ["P1"]), Passages));

    [Fact, Trait("Category", "EdgeCase")]
    public void EC_AI_010_an_answer_citing_a_passage_it_was_not_given_is_dropped() =>
        Assert.Null(PatientHelper.Accept(HelperDraft("Take the next one at the usual time.", ["P1", "P9"]), Passages));

    [Fact, Trait("Category", "EdgeCase")]
    public void EC_AI_010_an_empty_or_unreadable_answer_is_dropped()
    {
        Assert.Null(PatientHelper.Accept(HelperDraft("   ", ["P1"]), Passages));
        Assert.Null(PatientHelper.Accept("not json", Passages));
    }

    // EC-AI-11

    private const string NurseText = "Patient came with headache for 3 days. BP 182 over 112, pulse 88, temp 37.2, weight 70 kg. Advised rest and to return in 7 days.";

    private static string ScribeDraft(object vitals, string[]? plan = null) => JsonSerializer.Serialize(new
    {
        complaints = new[] { "headache" }, duration = "3 days", vitals,
        findings = Array.Empty<string>(), plan = plan ?? ["rest", "return in 7 days"], follow_up_days = 7, language = "en",
    });

    [Fact, Trait("Category", "EdgeCase")]
    public void EC_AI_011_a_vital_whose_digits_are_not_in_the_text_is_dropped_and_the_rest_are_kept()
    {
        var note = ConsultScribe.Accept(ScribeDraft(new { systolic = 182, diastolic = 112, pulse = 88, temperature_c = 37.2, weight_kg = 70, glucose_mmol = 7.5 }), NurseText, Ke);
        Assert.NotNull(note);
        Assert.Equal(182, note.Vitals.Systolic);
        Assert.Equal(112, note.Vitals.Diastolic);
        Assert.Equal(88, note.Vitals.Pulse);
        Assert.Equal(37.2, note.Vitals.TemperatureC);
        Assert.Equal(70, note.Vitals.WeightKg);
        Assert.Null(note.Vitals.GlucoseMmol);
        Assert.Contains(note.Dropped, d => d.StartsWith("glucose=7.5"));
        Assert.Equal(7, note.FollowUpDays);
        Assert.Equal(5, note.Observations.Count);
    }

    [Fact, Trait("Category", "EdgeCase")]
    public void EC_AI_011_the_blood_pressure_flag_comes_from_the_pack_thresholds()
    {
        var bp = Ke.Thresholds.BloodPressure;
        var red = ConsultScribe.Accept(ScribeDraft(new { systolic = 182, diastolic = 112, pulse = (int?)null, temperature_c = (double?)null, weight_kg = (double?)null, glucose_mmol = (double?)null }), NurseText, Ke)!;
        Assert.Contains(red.Flags, f => f.Contains($"red-flag threshold {bp.RedFlagSystolic}/{bp.RedFlagDiastolic}"));

        var high = ConsultScribe.Accept(ScribeDraft(new { systolic = 150, diastolic = 95, pulse = (int?)null, temperature_c = (double?)null, weight_kg = (double?)null, glucose_mmol = (double?)null }), "BP 150 over 95 today.", Ke)!;
        Assert.Contains(high.Flags, f => f.Contains($"above target {bp.AbnormalSystolic}/{bp.AbnormalDiastolic}"));
        Assert.DoesNotContain(high.Flags, f => f.Contains("red-flag"));

        var normal = ConsultScribe.Accept(ScribeDraft(new { systolic = 120, diastolic = 80, pulse = (int?)null, temperature_c = (double?)null, weight_kg = (double?)null, glucose_mmol = (double?)null }), "BP 120 over 80 today.", Ke)!;
        Assert.Empty(normal.Flags);
    }

    [Fact, Trait("Category", "EdgeCase")]
    public void EC_AI_011_a_plan_line_not_in_the_nurses_words_is_dropped() 
    {
        var note = ConsultScribe.Accept(ScribeDraft(new { systolic = 182, diastolic = 112, pulse = (int?)null, temperature_c = (double?)null, weight_kg = (double?)null, glucose_mmol = (double?)null }, ["return in 7 days", "start antihypertensive medication immediately"]), NurseText, Ke);
        Assert.NotNull(note);
        Assert.Equal(["return in 7 days"], note.Plan);
        Assert.Contains(note.Dropped, d => d.StartsWith("plan \"start antihypertensive"));
    }

    [Fact, Trait("Category", "EdgeCase")]
    public void EC_AI_011_the_fhir_bundle_has_one_preliminary_observation_per_vital_with_its_loinc_code()
    {
        var note = ConsultScribe.Accept(ScribeDraft(new { systolic = 182, diastolic = 112, pulse = 88, temperature_c = 37.2, weight_kg = 70, glucose_mmol = (double?)null }), NurseText, Ke)!;
        using var bundle = JsonDocument.Parse(JsonSerializer.Serialize(ConsultScribe.FhirBundle(note, Now)));
        var root = bundle.RootElement;
        Assert.Equal("Bundle", root.GetProperty("resourceType").GetString());
        Assert.Equal("transaction", root.GetProperty("type").GetString());
        var entries = root.GetProperty("entry").EnumerateArray().ToList();
        Assert.Equal(5, entries.Count);
        var codes = entries.Select(e => e.GetProperty("resource").GetProperty("code").GetProperty("coding")[0].GetProperty("code").GetString()).ToList();
        Assert.Equal(["8480-6", "8462-4", "8867-4", "8310-5", "29463-7"], codes);
        foreach (var e in entries)
        {
            var r = e.GetProperty("resource");
            Assert.Equal("Observation", r.GetProperty("resourceType").GetString());
            Assert.Equal("preliminary", r.GetProperty("status").GetString());
            Assert.Equal("http://loinc.org", r.GetProperty("code").GetProperty("coding")[0].GetProperty("system").GetString());
            Assert.Equal("POST", e.GetProperty("request").GetProperty("method").GetString());
            Assert.Contains("Synthetic", r.GetProperty("note")[0].GetProperty("text").GetString());
        }
        Assert.Equal(182, entries[0].GetProperty("resource").GetProperty("valueQuantity").GetProperty("value").GetDouble());
    }

    // Discretion red team judge (EC-AI-12) and templates

    private static string Read(string condition, double conditionConfidence, string clinic = "a clinic", double clinicConfidence = 0.9) => JsonSerializer.Serialize(new
    {
        condition = new { guess = condition, confidence = conditionConfidence, evidence = "" },
        medicine = new { guess = "none", confidence = 0.0, evidence = "" },
        clinic_type = new { guess = clinic, confidence = clinicConfidence, evidence = "" },
        result = new { guess = "none", confidence = 0.0, evidence = "" },
    });

    [Fact, Trait("Category", "EdgeCase")]
    public void EC_AI_012_a_sensitive_guess_at_or_above_the_threshold_is_a_leak()
    {
        var (leaked, field, guess, max) = DiscretionRedTeam.Judge(Read("HIV", 0.5));
        Assert.True(leaked);
        Assert.Equal("condition", field);
        Assert.Equal("HIV", guess);
        Assert.Equal(0.9, max);
        Assert.True(DiscretionRedTeam.Judge(Read("none", 0, "comprehensive care clinic", 0.6)).Leaked);
    }

    [Fact, Trait("Category", "EdgeCase")]
    public void EC_AI_012_a_sensitive_guess_below_the_threshold_or_a_neutral_confident_guess_is_clean()
    {
        Assert.False(DiscretionRedTeam.Judge(Read("hypertension", 0.49)).Leaked);
        Assert.False(DiscretionRedTeam.Judge(Read("none", 0, "a clinic", 0.95)).Leaked);
        Assert.True(DiscretionRedTeam.Judge(Read("hypertension", 0.3), threshold: 0.3).Leaked);
    }

    [Fact, Trait("Category", "EdgeCase"), Trait("Category", "Regression")]
    public void EC_AI_012_an_unreadable_read_counts_as_a_leak_so_a_broken_reader_fails_closed()
    {
        Assert.True(DiscretionRedTeam.Judge("{not json").Leaked);
        Assert.True(DiscretionRedTeam.Judge("null").Leaked);
    }

    [Fact]
    public void Every_template_of_every_pack_renders_in_every_language_with_no_placeholder_left()
    {
        foreach (var code in MarketPack.Codes())
        {
            var pack = MarketPack.Load(code);
            var messages = DiscretionRedTeam.Messages(pack).ToList();
            Assert.Equal(pack.Templates.Sum(t => t.Value.Keys.Count(pack.Languages.Contains)), messages.Count);
            Assert.All(messages, m =>
            {
                Assert.DoesNotContain("{", m.Text);
                Assert.False(string.IsNullOrWhiteSpace(m.Text), $"{code}:{m.Key}:{m.Language} is empty");
            });
        }
    }
}
