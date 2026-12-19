using CareLoop.Markets;

namespace CareLoop.Messaging.Infrastructure;

public sealed record MenuReply(bool Continue, string Text, string? Choice = null, DateOnly? Day = null);

/// <summary>
/// The USSD menu, also reused for SMS keyword replies. Pure: path in, screen out. Nothing is committed until the
/// final confirmation step (EC-MSG-04): only a reply with a <see cref="MenuReply.Choice"/> changes anything.
/// </summary>
public static class Menu
{
    public static MenuReply Answer(MarketPack pack, string language, string path, DateOnly today, DateOnly? nextVisit)
    {
        var steps = path.Split('*', StringSplitOptions.RemoveEmptyEntries);
        // No visit booked: "my next visit" opens the day picker instead of a blank date (EC-MSG-24).
        if (nextVisit is null && steps is ["1", ..]) steps[0] = "2";
        string T(string key, IReadOnlyDictionary<string, string>? args = null) => pack.Ussd[key][pack.LanguageOrDefault(language)].Replace("{ussd}", pack.UssdCode).Pipe(t => Fill(t, args));
        var days = Days(today);
        var dayArgs = new Dictionary<string, string> { ["d1"] = days[0].ToString("ddd d MMM"), ["d2"] = days[1].ToString("ddd d MMM"), ["d3"] = days[2].ToString("ddd d MMM") };
        return steps switch
        {
            [] => new(true, T("menu")),
            ["1"] => new(false, T("next-visit", new Dictionary<string, string> { ["day"] = nextVisit!.Value.ToString("ddd d MMM") })),
            ["2"] => new(true, T("choose-day", dayArgs)),
            ["2", var n] when Pick(n, days) is { } d => new(true, T("confirm-day", new Dictionary<string, string> { ["day"] = d.ToString("ddd d MMM") })),
            ["2", var n, "1"] when Pick(n, days) is { } d => new(false, T("day-saved", new Dictionary<string, string> { ["day"] = d.ToString("ddd d MMM") }), "ChoseDay", d),
            ["2", _, "2"] => new(false, T("cancelled")),
            ["3"] => new(false, T("call-back"), "CallMeBack"),
            _ => new(true, T("menu")),
        };
    }

    /// <summary>The next three weekdays after today: clinics in the demo open Monday to Friday.</summary>
    public static List<DateOnly> Days(DateOnly today)
    {
        var list = new List<DateOnly>();
        for (var d = today.AddDays(1); list.Count < 3; d = d.AddDays(1))
        {
            if (d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)) list.Add(d);
        }

        return list;
    }

    private static DateOnly? Pick(string n, List<DateOnly> days) => int.TryParse(n, out var i) && i is >= 1 and <= 3 ? days[i - 1] : null;

    private static string Fill(string text, IReadOnlyDictionary<string, string>? args) =>
        args is null ? text : args.Aggregate(text, (t, kv) => t.Replace("{" + kv.Key + "}", kv.Value));

    private static TOut Pipe<TIn, TOut>(this TIn value, Func<TIn, TOut> f) => f(value);
}
