using CareLoop.Markets;
using CareLoop.Messaging.Infrastructure;

namespace CareLoop.Messaging.Tests;

/// <summary>Pure tests of the USSD menu and the discreet-message rule. No Docker.</summary>
public sealed class MenuAndDiscretionTests
{
    private static readonly MarketPack Ke = MarketPack.Load("ke");
    private static readonly DateOnly Wednesday = new(2026, 12, 16);

    [Fact]
    public void The_menu_offers_next_visit_reschedule_and_call_me_back_in_kiswahili()
    {
        var r = Menu.Answer(Ke, "sw", "", Wednesday, null);
        Assert.True(r.Continue);
        Assert.Contains("1", r.Text);
        Assert.Contains("3", r.Text);
    }

    [Fact, Trait("Category", "EdgeCase")]
    public void EC_MSG_004_nothing_is_chosen_until_the_patient_confirms_the_day()
    {
        Assert.Null(Menu.Answer(Ke, "en", "2", Wednesday, null).Choice);
        Assert.Null(Menu.Answer(Ke, "en", "2*1", Wednesday, null).Choice);
        var saved = Menu.Answer(Ke, "en", "2*1*1", Wednesday, null);
        Assert.Equal("ChoseDay", saved.Choice);
        Assert.Equal(new DateOnly(2026, 12, 17), saved.Day);
        Assert.False(saved.Continue);
    }

    [Fact]
    public void Offered_days_skip_the_weekend()
    {
        var friday = new DateOnly(2026, 12, 18);
        Assert.Equal([new(2026, 12, 21), new(2026, 12, 22), new(2026, 12, 23)], Menu.Days(friday));
    }

    [Fact]
    public void Call_me_back_ends_the_session_with_a_choice()
    {
        var r = Menu.Answer(Ke, "en", "3", Wednesday, null);
        Assert.Equal("CallMeBack", r.Choice);
        Assert.False(r.Continue);
    }

    [Theory, Trait("Category", "EdgeCase")]
    [InlineData("ke"), InlineData("za"), InlineData("ng")]
    public void EC_MSG_001_no_template_or_menu_screen_in_any_language_names_a_condition_medicine_clinic_type_or_result(string market)
    {
        var pack = MarketPack.Load(market);
        foreach (var (key, byLang) in pack.Templates.Concat(pack.Ussd))
        {
            foreach (var (lang, text) in byLang)
            {
                Assert.True(pack.RevealingWord(text) is null, $"{market} {key} {lang} reveals '{pack.RevealingWord(text)}'");
            }
        }
    }
}
