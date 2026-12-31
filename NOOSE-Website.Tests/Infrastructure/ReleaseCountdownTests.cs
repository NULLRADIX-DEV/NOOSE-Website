using NOOSE_Website.Infrastructure;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>The release notice runs on New Year's Eve until shortly after midnight, Berlin time.</summary>
public sealed class ReleaseCountdownTests
{
    [Fact]
    public void Starts_at_noon_and_ends_at_midnight_in_Berlin()
    {
        var berlin = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");

        Assert.Equal(new DateTime(2026, 12, 31, 12, 0, 0), TimeZoneInfo.ConvertTime(ReleaseCountdown.ShowFrom, berlin).DateTime);
        Assert.Equal(new DateTime(2027, 1, 1, 0, 0, 0), TimeZoneInfo.ConvertTime(ReleaseCountdown.ReleaseAt, berlin).DateTime);
    }

    [Fact]
    public void Stays_on_the_page_until_the_rollout_had_its_time()
    {
        Assert.False(ReleaseCountdown.IsOver(ReleaseCountdown.ShowFrom.AddDays(-1)));
        Assert.False(ReleaseCountdown.IsOver(ReleaseCountdown.ReleaseAt));
        Assert.False(ReleaseCountdown.IsOver(ReleaseCountdown.HideFrom.AddSeconds(-1)));
        Assert.True(ReleaseCountdown.IsOver(ReleaseCountdown.HideFrom));
    }
}
