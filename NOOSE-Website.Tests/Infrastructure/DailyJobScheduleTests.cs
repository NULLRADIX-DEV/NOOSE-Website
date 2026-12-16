using NOOSE_Website.Infrastructure;
using NOOSE_Website.Models.Common;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>Fixed Berlin night time with a stamp: once per Berlin day, DST-safe, catch-up after a miss.</summary>
public sealed class DailyJobScheduleTests
{
    private static readonly TimeSpan Night = new(3, 10, 0);

    private static DateTime Utc(string iso) => DateTime.Parse(iso, null, System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal);

    [Theory]
    [InlineData("2026-01-15T00:30:00Z", "2026-01-14T02:10:00Z", "2026-01-15T02:10:00Z")] // winter
    [InlineData("2026-07-15T00:30:00Z", "2026-07-14T01:10:00Z", "2026-07-15T01:10:00Z")] // summer
    [InlineData("2026-03-28T23:30:00Z", "2026-03-28T02:10:00Z", "2026-03-29T01:10:00Z")] // DST start
    [InlineData("2026-10-24T22:30:00Z", "2026-10-24T01:10:00Z", "2026-10-25T02:10:00Z")] // DST end
    public void Next_run_is_tonight_when_not_yet_run_today(string now, string last, string expected)
        => Assert.Equal(Utc(expected), DailyJobSchedule.NextRunUtc(Utc(now), Utc(last), Night));

    [Theory]
    [InlineData("2026-01-15T10:00:00Z", "2026-01-15T02:10:00Z", "2026-01-16T02:10:00Z")]
    [InlineData("2026-07-15T10:00:00Z", "2026-07-15T01:10:00Z", "2026-07-16T01:10:00Z")]
    [InlineData("2026-03-29T02:00:00Z", "2026-03-29T01:10:00Z", "2026-03-30T01:10:00Z")]
    [InlineData("2026-10-25T03:00:00Z", "2026-10-25T02:10:00Z", "2026-10-26T02:10:00Z")]
    public void Next_run_is_tomorrow_after_a_run_today(string now, string last, string expected)
        => Assert.Equal(Utc(expected), DailyJobSchedule.NextRunUtc(Utc(now), Utc(last), Night));

    [Fact]
    public void A_restart_at_noon_does_not_trigger_a_run()
        => Assert.False(DailyJobSchedule.IsDue(Utc("2026-06-10T10:00:00Z"), Utc("2026-06-10T01:10:00Z"), Night));

    [Fact]
    public void A_missed_night_run_is_caught_up_once()
    {
        var noon = Utc("2026-06-10T10:00:00Z");

        Assert.True(DailyJobSchedule.IsDue(noon, Utc("2026-06-09T01:10:00Z"), Night));
        Assert.False(DailyJobSchedule.IsDue(noon.AddMinutes(5), noon, Night)); // stamped by catch-up
        Assert.True(DailyJobSchedule.IsDue(noon, null, Night)); // never run
    }

    [Fact]
    public void Before_the_night_time_nothing_is_due_yet()
        => Assert.False(DailyJobSchedule.IsDue(Utc("2026-06-10T00:30:00Z"), Utc("2026-06-09T01:10:00Z"), Night));

    [Fact]
    public void A_stamp_after_local_midnight_counts_for_that_berlin_day()
        => Assert.False(DailyJobSchedule.IsDue(Utc("2026-06-10T10:00:00Z"), Utc("2026-06-09T22:30:00Z"), Night));

    [Fact]
    public void Night_run_happens_exactly_once_on_the_switch_to_winter_time()
    {
        // hour repeats
        var stamp = (DateTime?)Utc("2026-10-24T01:10:00Z");
        Assert.False(DailyJobSchedule.IsDue(Utc("2026-10-25T00:30:00Z"), stamp, Night)); // 02:30 CEST
        Assert.False(DailyJobSchedule.IsDue(Utc("2026-10-25T01:30:00Z"), stamp, Night)); // 02:30 CET
        Assert.False(DailyJobSchedule.IsDue(Utc("2026-10-25T02:09:00Z"), stamp, Night));
        Assert.True(DailyJobSchedule.IsDue(Utc("2026-10-25T02:10:00Z"), stamp, Night));
        Assert.False(DailyJobSchedule.IsDue(Utc("2026-10-25T02:11:00Z"), Utc("2026-10-25T02:10:00Z"), Night));
    }

    [Fact]
    public void Night_run_happens_exactly_once_on_the_switch_to_summer_time()
    {
        // hour skipped
        var stamp = (DateTime?)Utc("2026-03-28T02:10:00Z");
        Assert.False(DailyJobSchedule.IsDue(Utc("2026-03-29T00:59:00Z"), stamp, Night));
        Assert.True(DailyJobSchedule.IsDue(Utc("2026-03-29T01:10:00Z"), stamp, Night));
        Assert.False(DailyJobSchedule.IsDue(Utc("2026-03-29T01:11:00Z"), Utc("2026-03-29T01:10:00Z"), Night));
    }

    [Fact]
    public void A_target_inside_the_skipped_hour_moves_one_hour_on()
        => Assert.Equal(Utc("2026-03-29T01:30:00Z"),
            DailyJobSchedule.NextRunUtc(Utc("2026-03-28T23:30:00Z"), Utc("2026-03-28T01:30:00Z"), new TimeSpan(2, 30, 0)));

    [Fact]
    public void A_target_inside_the_repeated_hour_takes_the_first_pass()
        => Assert.Equal(Utc("2026-10-25T00:30:00Z"),
            DailyJobSchedule.NextRunUtc(Utc("2026-10-24T22:30:00Z"), Utc("2026-10-24T00:30:00Z"), new TimeSpan(2, 30, 0)));

    private sealed class Store
    {
        public DateTime? Stamp;
        public int Runs;
        public List<string> Order { get; } = [];
        public bool StampFails;
        public bool RetractFails;
        public int StampFailures;
        public CancellationToken RetractToken = new(true);
    }

    private static Task<bool> TickAsync(Store store, DateTime now, bool runWithoutStamp = false, Exception? fail = null,
        Func<Task>? during = null)
        => DailyJobRunner.TickAsync(now, Night, runWithoutStamp,
            _ => Task.FromResult(store.Stamp),
            (at, token) =>
            {
                var retract = at != now;
                if (retract)
                {
                    store.RetractToken = token;
                }
                if (retract ? store.RetractFails : store.StampFails)
                {
                    return Task.FromException(new InvalidOperationException("db down"));
                }
                store.Order.Add(retract ? "retract" : "stamp");
                store.Stamp = at;
                return Task.CompletedTask;
            },
            async _ =>
            {
                store.Order.Add("job");
                store.Runs++;
                if (during is not null)
                {
                    await during();
                }
                if (fail is not null)
                {
                    throw fail;
                }
            },
            _ => store.StampFailures++,
            CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(10));

    [Fact]
    public async Task The_day_is_stamped_before_the_job_runs()
    {
        var store = new Store { Stamp = Utc("2026-06-09T01:10:00Z") };

        Assert.True(await TickAsync(store, Utc("2026-06-10T01:15:00Z")));

        Assert.Equal(["stamp", "job"], store.Order);
        Assert.Equal(Utc("2026-06-10T01:15:00Z"), store.Stamp);
        Assert.False(await TickAsync(store, Utc("2026-06-10T01:20:00Z")));
        Assert.Equal(1, store.Runs);
    }

    [Fact]
    public async Task A_restart_during_a_stamped_run_does_not_start_a_second_run()
    {
        var store = new Store { Stamp = Utc("2026-06-09T01:10:00Z") };
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var first = TickAsync(store, Utc("2026-06-10T01:15:00Z"), during: () => release.Task);

        var afterRestart = await TickAsync(store, Utc("2026-06-10T01:16:00Z"));
        release.SetResult();

        Assert.False(afterRestart);
        Assert.True(await first);
        Assert.Equal(1, store.Runs);
    }

    [Fact]
    public async Task A_failed_job_gives_the_old_stamp_back_and_is_due_again()
    {
        var store = new Store { Stamp = Utc("2026-06-09T01:10:00Z") };

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => TickAsync(store, Utc("2026-06-10T01:15:00Z"), fail: new InvalidOperationException("boom")));

        Assert.Equal(["stamp", "job", "retract"], store.Order);
        Assert.Equal(Utc("2026-06-09T01:10:00Z"), store.Stamp);
        Assert.False(store.RetractToken.CanBeCanceled);
        Assert.True(await TickAsync(store, Utc("2026-06-10T02:15:00Z")));
    }

    [Fact]
    public async Task A_failed_first_run_removes_the_stamp()
    {
        var store = new Store();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => TickAsync(store, Utc("2026-06-10T10:00:00Z"), runWithoutStamp: true, fail: new InvalidOperationException("boom")));

        Assert.Null(store.Stamp);
        Assert.True(await TickAsync(store, Utc("2026-06-10T11:00:00Z"), runWithoutStamp: true));
    }

    [Fact]
    public async Task A_shutdown_during_the_job_gives_the_stamp_back_so_the_restart_runs_it()
    {
        var store = new Store { Stamp = Utc("2026-06-09T01:10:00Z") };

        await Assert.ThrowsAsync<OperationCanceledException>(
            () => TickAsync(store, Utc("2026-06-10T01:15:00Z"), fail: new OperationCanceledException()));

        Assert.Equal(Utc("2026-06-09T01:10:00Z"), store.Stamp);
    }

    [Fact]
    public async Task A_failing_retract_is_reported_and_the_job_error_still_surfaces()
    {
        var store = new Store { Stamp = Utc("2026-06-09T01:10:00Z"), RetractFails = true };

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => TickAsync(store, Utc("2026-06-10T01:15:00Z"), fail: new InvalidOperationException("boom")));

        Assert.Equal(1, store.StampFailures);
        // the night counts as done, so no rerun per restart
        Assert.False(await TickAsync(store, Utc("2026-06-10T02:15:00Z")));
    }

    [Fact]
    public async Task A_failing_stamp_keeps_the_job_from_running()
    {
        var store = new Store { Stamp = Utc("2026-06-09T01:10:00Z"), StampFails = true };

        await Assert.ThrowsAsync<InvalidOperationException>(() => TickAsync(store, Utc("2026-06-10T01:15:00Z")));

        Assert.Equal(0, store.Runs);
    }

    [Fact]
    public async Task A_failed_run_retries_in_an_hour_then_succeeds_and_stays_done()
    {
        var store = new Store { Stamp = Utc("2026-06-09T01:10:00Z") };
        var first = Utc("2026-06-10T01:15:00Z");

        await Assert.ThrowsAsync<InvalidOperationException>(() => TickAsync(store, first, fail: new InvalidOperationException("boom")));
        Assert.Equal(first.AddHours(1), DailyJobRunner.NextAttemptUtc(first, 1, Night));
        Assert.True(await TickAsync(store, first.AddHours(1)));

        Assert.Equal(first.AddHours(1), store.Stamp);
        Assert.False(await TickAsync(store, first.AddHours(2)));
        Assert.Equal(2, store.Runs);
    }

    [Fact]
    public void Three_failures_wait_for_the_next_night_target()
    {
        var noon = Utc("2026-06-10T10:00:00Z");

        Assert.Equal(noon.AddHours(1), DailyJobRunner.NextAttemptUtc(noon, 1, Night));
        Assert.Equal(noon.AddHours(1), DailyJobRunner.NextAttemptUtc(noon, 2, Night));
        Assert.Equal(Utc("2026-06-11T01:10:00Z"), DailyJobRunner.NextAttemptUtc(noon, 3, Night));
        // same night
        Assert.Equal(Utc("2026-06-10T01:10:00Z"), DailyJobRunner.NextAttemptUtc(Utc("2026-06-09T22:30:00Z"), 3, Night));
    }

    [Fact]
    public void A_clean_check_resets_the_failure_count_and_waits_for_the_next_night()
    {
        var now = Utc("2026-06-10T01:15:00Z");

        var (after, wait) = DailyJobRunner.AfterCheck(now, Night, now);

        Assert.Equal(0, after.Failures);
        Assert.Equal(TimeSpan.FromHours(1), wait);
        Assert.Equal(TimeSpan.FromMinutes(1), DailyJobRunner.AfterCheck(Utc("2026-06-10T03:00:00Z"), Night, null).Wait);
    }

    [Fact]
    public void Failures_count_up_and_restart_after_the_third()
    {
        var now = Utc("2026-06-10T10:00:00Z");
        var state = new DailyJobRunner.LoopState();

        (state, var first) = DailyJobRunner.AfterFailure(state, now, Night);
        (state, var second) = DailyJobRunner.AfterFailure(state, now, Night);
        Assert.Equal(2, state.Failures);
        (state, var third) = DailyJobRunner.AfterFailure(state, now, Night);

        Assert.Equal(TimeSpan.FromHours(1), first);
        Assert.Equal(TimeSpan.FromHours(1), second);
        Assert.Equal(Utc("2026-06-11T01:10:00Z") - now, third);
        Assert.Equal(0, state.Failures);
    }

    [Fact]
    public async Task First_start_runs_even_before_the_night_time_when_asked()
    {
        var early = Utc("2026-06-10T00:30:00Z");

        Assert.False(await TickAsync(new Store(), early));
        var store = new Store();
        Assert.True(await TickAsync(store, early, runWithoutStamp: true));
        Assert.False(await TickAsync(store, early.AddMinutes(1), runWithoutStamp: true));
    }

    [Fact]
    public async Task The_stamp_round_trips_through_system_settings()
    {
        using var ctx = new SqliteTestContext();
        var at = Utc("2026-06-10T01:15:00Z");

        Assert.Null(await DailyJobRunner.ReadStampAsync(ctx.Factory, "W", default));
        await DailyJobRunner.WriteStampAsync(ctx.Factory, "W", at, default);
        await DailyJobRunner.WriteStampAsync(ctx.Factory, "W", at.AddDays(1), default);

        Assert.Equal(at.AddDays(1), await DailyJobRunner.ReadStampAsync(ctx.Factory, "W", default));
        using (var db = ctx.NewContext())
        {
            Assert.Single(db.SystemSettings, s => s.Key == SystemSettingKeys.DailyJobLastRunPrefix + "W");
        }

        await DailyJobRunner.WriteStampAsync(ctx.Factory, "W", null, default);

        Assert.Null(await DailyJobRunner.ReadStampAsync(ctx.Factory, "W", default));
    }
}
