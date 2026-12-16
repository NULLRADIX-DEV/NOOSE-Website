using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Services;

/// <summary>Wake-up delays of the death countdown.</summary>
public sealed class CountdownRulesTests
{
    private static readonly DateTime Now = new(2026, 12, 16, 20, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Alive_has_no_timer()
    {
        Assert.Null(CountdownRules.NextDelay(LifeStatus.Alive, Now.AddMinutes(10), Now, visible: true));
        Assert.Null(CountdownRules.NextDelay(LifeStatus.Alive, null, Now, visible: false));
    }

    [Fact]
    public void Visible_ticks_every_thirty_seconds()
    {
        Assert.Equal(TimeSpan.FromSeconds(30), CountdownRules.NextDelay(LifeStatus.Dead, Now.AddMinutes(12), Now, visible: true));
    }

    [Fact]
    public void Visible_ticks_to_the_expiry_when_closer()
    {
        Assert.Equal(TimeSpan.FromSeconds(11), CountdownRules.NextDelay(LifeStatus.Dead, Now.AddSeconds(10), Now, visible: true));
    }

    [Fact]
    public void Hidden_waits_for_the_expiry_only()
    {
        Assert.Equal(TimeSpan.FromMinutes(12) + TimeSpan.FromSeconds(1),
            CountdownRules.NextDelay(LifeStatus.Dead, Now.AddMinutes(12), Now, visible: false));
    }

    [Fact]
    public void Past_expiry_has_no_timer()
    {
        Assert.Null(CountdownRules.NextDelay(LifeStatus.Dead, Now, Now, visible: true));
        Assert.Null(CountdownRules.NextDelay(LifeStatus.Dead, Now.AddMinutes(-1), Now, visible: false));
        Assert.Null(CountdownRules.NextDelay(LifeStatus.Dead, null, Now, visible: true));
    }
}
