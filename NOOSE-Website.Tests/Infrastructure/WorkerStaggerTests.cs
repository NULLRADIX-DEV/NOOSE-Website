using NOOSE_Website.Infrastructure;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>The first delay of a periodic worker is deterministic and spread over 5 to 10 minutes.</summary>
public sealed class WorkerStaggerTests
{
    private static readonly string[] Names =
    [
        "MeetingReminderWorker", "FollowupDueWorker", "JobDueSoonWorker", "PingDigestWorker", "FindingWatchWorker",
        "AgentTestWorker", "SavedSearchWatchWorker", "PartnerShareExpiryWorker", "TicketFollowupWorker",
        "AcknowledgmentReminderWorker", "BewerbungTestExpiryWorker", "ProbationReminderWorker",
    ];

    [Fact]
    public void Stagger_is_deterministic_and_within_five_to_ten_minutes_above_the_base()
    {
        foreach (var name in Names)
        {
            var baseDelay = TimeSpan.FromSeconds(30);
            var delay = WorkerStagger.FirstDelay(name, baseDelay);

            Assert.Equal(delay, WorkerStagger.FirstDelay(name, baseDelay));
            Assert.InRange(delay - baseDelay, TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(10));
        }
    }

    [Fact]
    public void Stagger_differs_between_workers()
    {
        var delays = Names.Select(n => WorkerStagger.FirstDelay(n, TimeSpan.FromSeconds(30))).ToHashSet();

        Assert.True(delays.Count >= Names.Length - 1, $"only {delays.Count} distinct delays");
    }

    [Fact]
    public void Stagger_never_goes_below_the_base()
        => Assert.True(WorkerStagger.FirstDelay("X", TimeSpan.FromSeconds(120)) >= TimeSpan.FromSeconds(120) + TimeSpan.FromMinutes(5));
}
