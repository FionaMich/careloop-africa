using CareLoop.Loops.Api;

namespace CareLoop.Loops.Tests;

/// <summary>The worklist's dates must not mislead: a reading from last year once showed as "opened 20 Dec", the day after today.</summary>
public sealed class WorklistDatesTests
{
    private static readonly TimeZoneInfo Zone = TimeZoneInfo.CreateCustomTimeZone("utc+3", TimeSpan.FromHours(3), "utc+3", "utc+3");
    private static readonly DateTimeOffset Now = new(2026, 12, 19, 13, 0, 0, TimeSpan.Zero);

    [Fact]
    public void A_moment_from_another_year_shows_its_year_and_one_from_this_year_does_not()
    {
        Assert.Equal("20 Dec 2025 13:19", WorklistPage.Stamp(new DateTimeOffset(2025, 12, 20, 10, 19, 0, TimeSpan.Zero), Now, Zone));
        Assert.Equal("18 Dec 13:19", WorklistPage.Stamp(new DateTimeOffset(2026, 12, 18, 10, 19, 0, TimeSpan.Zero), Now, Zone));
    }

    [Fact]
    public void A_deadline_within_six_days_is_a_weekday_and_one_further_off_is_a_date()
    {
        Assert.Equal("Sun 13:19", WorklistPage.Deadline(new DateTimeOffset(2026, 12, 20, 10, 19, 0, TimeSpan.Zero), Now, Zone));
        Assert.Equal("21 Dec 2025 13:19", WorklistPage.Deadline(new DateTimeOffset(2025, 12, 21, 10, 19, 0, TimeSpan.Zero), Now, Zone));
    }
}
