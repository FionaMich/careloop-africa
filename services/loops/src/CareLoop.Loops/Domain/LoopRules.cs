using CareLoop.Markets;

namespace CareLoop.Loops.Domain;

public sealed record Measurement(string Code, decimal? Value, int? Systolic, int? Diastolic);

public sealed record Candidate(LoopType Type, string ReasonCode, string TriggerValue);

/// <summary>
/// Rules decide every flag; a model never does. Thresholds come from the market pack and can be overridden per facility
/// by a clinician (the rules table). Pure, so property tests can hammer it.
/// </summary>
public sealed class LoopRules(IReadOnlyDictionary<string, decimal> values)
{
    public const string SystolicCode = "8480-6";
    public const string DiastolicCode = "8462-4";
    public const string BloodPressurePanelCode = "85354-9";
    public const string GlucoseCode = "2339-0";
    public const string ViralLoadCode = "25836-8";

    public static IReadOnlyDictionary<string, decimal> DefaultsFrom(MarketPack pack) => new Dictionary<string, decimal>
    {
        ["bp.abnormal.systolic"] = pack.Thresholds.BloodPressure.AbnormalSystolic,
        ["bp.abnormal.diastolic"] = pack.Thresholds.BloodPressure.AbnormalDiastolic,
        ["bp.redflag.systolic"] = pack.Thresholds.BloodPressure.RedFlagSystolic,
        ["bp.redflag.diastolic"] = pack.Thresholds.BloodPressure.RedFlagDiastolic,
        ["bp.impossible.above"] = pack.Thresholds.BloodPressure.ImpossibleSystolicAbove,
        ["bp.impossible.below"] = pack.Thresholds.BloodPressure.ImpossibleSystolicBelow,
        ["glucose.abnormal"] = (decimal)pack.Thresholds.Glucose.Abnormal,
        ["glucose.redflag.high"] = (decimal)pack.Thresholds.Glucose.RedFlagHigh,
        ["glucose.redflag.low"] = (decimal)pack.Thresholds.Glucose.RedFlagLow,
        ["glucose.impossible.above"] = (decimal)pack.Thresholds.Glucose.ImpossibleAbove,
        ["viralload.copies"] = pack.Thresholds.ViralLoad.CopiesPerMl,
    };

    public static IReadOnlyDictionary<string, string> Sources(MarketPack pack) => new Dictionary<string, string>
    {
        ["bp"] = pack.Thresholds.BloodPressure.Source,
        ["glucose"] = pack.Thresholds.Glucose.Source,
        ["viralload"] = pack.Thresholds.ViralLoad.Source,
    };

    private decimal V(string key) => values[key];

    public Candidate? Evaluate(Measurement m)
    {
        switch (m.Code)
        {
            case BloodPressurePanelCode or SystolicCode or DiastolicCode:
            {
                var systolic = m.Systolic ?? (m.Code == SystolicCode ? (int?)m.Value : null);
                var diastolic = m.Diastolic ?? (m.Code == DiastolicCode ? (int?)m.Value : null);
                if (systolic is null && diastolic is null) return null;
                var shown = $"{systolic?.ToString() ?? "?"}/{diastolic?.ToString() ?? "?"}";
                // An impossible value is a record problem for the clinician, never an emergency sent to a patient (EC-LOOP-05).
                if (systolic > V("bp.impossible.above") || systolic < V("bp.impossible.below") || diastolic > systolic || diastolic < 20)
                    return new(LoopType.DataError, "bp-impossible", shown);
                if (systolic >= V("bp.redflag.systolic") || diastolic >= V("bp.redflag.diastolic"))
                    return new(LoopType.RedFlagBp, "bp-severe", shown);
                if (systolic >= V("bp.abnormal.systolic") || diastolic >= V("bp.abnormal.diastolic"))
                    return new(LoopType.AbnormalBp, "bp-above-target", shown);
                return null;
            }
            case GlucoseCode when m.Value is { } g:
                if (g > V("glucose.impossible.above") || g < 0) return new(LoopType.DataError, "glucose-impossible", $"{g} mmol/L");
                if (g >= V("glucose.redflag.high") || g < V("glucose.redflag.low")) return new(LoopType.RedFlagGlucose, g >= V("glucose.redflag.high") ? "glucose-very-high" : "glucose-low", $"{g} mmol/L");
                if (g >= V("glucose.abnormal")) return new(LoopType.AbnormalGlucose, "glucose-above-target", $"{g} mmol/L");
                return null;
            case ViralLoadCode when m.Value is { } vl:
                if (vl < 0 || vl > 100_000_000) return new(LoopType.DataError, "viral-load-impossible", $"{vl} copies/mL");
                return vl >= V("viralload.copies") ? new(LoopType.HighViralLoad, "viral-load-above-threshold", $"{vl} copies/mL") : null;
            default:
                return null;
        }
    }

    /// <summary>Owner and timers for a loop type come from the pack; the owner names are the three core roles.</summary>
    public static (OwnerRole First, OwnerRole Next, TimeSpan FirstContact, TimeSpan Escalate, TimeSpan CloseBy) Timing(MarketPack pack, LoopType type)
    {
        var t = pack.Timers[Key(type)];
        return (Role(t.FirstOwner), Role(t.EscalateTo), TimeSpan.FromHours(t.FirstContactHours), TimeSpan.FromDays(t.EscalateDays), TimeSpan.FromDays(t.CloseDays));
    }

    /// <summary>How old a reading may be on first read and still open a loop; null when the type has no window (issue #23).</summary>
    public static TimeSpan? Window(MarketPack pack, LoopType type) =>
        pack.Timers[Key(type)].ActionableDays is { } days ? TimeSpan.FromDays(days) : null;

    public static string Key(LoopType type) => type switch
    {
        LoopType.AbnormalBp => "abnormal-bp",
        LoopType.RedFlagBp => "red-flag-bp",
        LoopType.RedFlagGlucose => "red-flag-glucose",
        LoopType.AbnormalGlucose => "abnormal-glucose",
        LoopType.HighViralLoad => "high-viral-load",
        LoopType.MissedVisit => "missed-visit",
        LoopType.MissedRefill => "missed-refill",
        LoopType.Referral => "referral",
        _ => "data-error",
    };

    private static OwnerRole Role(string s) => s.ToLowerInvariant() switch
    {
        "nurse" => OwnerRole.Nurse,
        "clinician" => OwnerRole.Clinician,
        _ => OwnerRole.Community,
    };
}
