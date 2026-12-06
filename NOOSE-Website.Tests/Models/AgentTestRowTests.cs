using NOOSE_Website.Models.Tests;

namespace NOOSE_Website.Tests.Models;

/// <summary>When a list row of an internal test shows the countdown of a running attempt.</summary>
public sealed class AgentTestRowTests
{
    private static readonly DateTime Now = new(2026, 12, 6, 12, 0, 0, DateTimeKind.Utc);

    private static AgentTestRow Row(DateTime? startedAt, DateTime? deadlineAt, DateTime? completedAt = null,
        DateTime? gradedAt = null)
        => new("as1", "a1", "Alpha", "t1", "Funkverfahren", Now.AddDays(-1), null, null, startedAt, deadlineAt,
            completedAt, false, 30, gradedAt, null, null, null);

    [Fact]
    public void A_running_attempt_with_a_deadline_has_a_clock()
        => Assert.True(Row(Now.AddMinutes(-5), Now.AddMinutes(25)).HasClock);

    [Fact]
    public void A_running_attempt_past_its_deadline_keeps_the_clock_until_it_is_handed_in()
        => Assert.True(Row(Now.AddMinutes(-40), Now.AddMinutes(-10)).HasClock);

    [Fact]
    public void An_attempt_without_a_limit_has_no_clock()
        => Assert.False(Row(Now.AddMinutes(-5), null).HasClock);

    [Fact]
    public void Neither_an_unstarted_nor_a_handed_in_attempt_has_a_clock()
    {
        Assert.False(Row(null, null).HasClock);
        Assert.False(Row(Now.AddMinutes(-20), Now.AddMinutes(10), completedAt: Now.AddMinutes(-1)).HasClock);
        Assert.False(Row(Now.AddMinutes(-20), Now.AddMinutes(10), Now.AddMinutes(-2), Now.AddMinutes(-1)).HasClock);
    }
}
