using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Personnel;
using NOOSE_Website.Data.Entities.Recruiting;
using NOOSE_Website.Infrastructure.Chat;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;
using NSubstitute;

namespace NOOSE_Website.Tests.Services;

/// <summary>The circuit's test lock: a click reads memory, events, the deadline and a stale click re-read it.</summary>
public sealed class TestLockStateTests : IDisposable
{
    private static readonly DateTime Ts = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private readonly SqliteTestContext _ctx = new();
    private readonly CountingCommandInterceptor _commands = new();
    private readonly ManualTimeProvider _clock = new(DateTimeOffset.UtcNow);
    private readonly AgentTestBroadcaster _broadcaster = new();
    private readonly IDbContextFactory<AppDbContext> _factory;

    public TestLockStateTests()
    {
        _factory = new TestDbContextFactory(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_ctx.Connection)
            .AddInterceptors(_commands)
            .Options);
        using var db = _ctx.NewContext();
        db.Users.AddRange(Seed.Agent("a1", Rank.SpecialAgent), Seed.Agent("a2", Rank.SpecialAgent));
        db.SaveChanges();
    }

    public void Dispose() => _ctx.Dispose();

    private DateTime Now => _clock.GetUtcNow().UtcDateTime;

    private void SeedAttempt(string blocked = "dienstverordnung", DateTime? deadlineAt = null, string agentId = "a1")
    {
        using var db = _ctx.NewContext();
        db.BewerbungTests.Add(new BewerbungTest
        {
            Id = "t1", Title = "DVO-Test", Usage = TestUsage.Intern, BlockedPages = blocked, CreatedAt = Ts,
        });
        db.AgentTestAssignments.Add(new AgentTestAssignment
        {
            Id = "z1", AgentId = agentId, TestId = "t1", CreatedAt = Ts,
            StartedAt = Now.AddMinutes(-5), DeadlineAt = deadlineAt,
        });
        db.SaveChanges();
    }

    private TestLockState State(ITestLockService? locks = null)
        => new(locks ?? new TestLockService(_factory, _clock), _broadcaster, _clock);

    /// <summary>Completes with the next Changed; a background refresh runs off the caller's thread.</summary>
    private static Task NextChange(TestLockState state)
    {
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void Handler()
        {
            state.Changed -= Handler;
            done.TrySetResult();
        }
        state.Changed += Handler;
        return done.Task.WaitAsync(TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task Click_reads_no_database()
    {
        SeedAttempt();
        using var state = State();
        await state.InitializeAsync("a1");
        _commands.Commands.Clear();

        for (var i = 0; i < 2; i++)
        {
            Assert.True(state.Current!.Blocks("/dienstverordnung"));
            state.Navigated();
        }

        Assert.Empty(_commands.Commands);
    }

    [Fact]
    public async Task Broadcaster_event_of_own_agent_refreshes()
    {
        using var state = State();
        await state.InitializeAsync("a1");
        Assert.Null(state.Current);

        SeedAttempt();
        var changed = NextChange(state);
        _broadcaster.Report("z1", "a1");
        await changed;

        Assert.Equal("z1", state.Current?.AssignmentId);
    }

    [Fact]
    public async Task Event_of_another_agent_is_ignored()
    {
        using var state = State();
        await state.InitializeAsync("a1");
        SeedAttempt(agentId: "a2");
        _commands.Commands.Clear();

        _broadcaster.Report("z1", "a2");

        Assert.Empty(_commands.Commands);
        Assert.Null(state.Current);
    }

    [Fact]
    public async Task Deadline_passing_releases_the_lock_without_an_event()
    {
        SeedAttempt(deadlineAt: Now.AddMinutes(10));
        using var state = State();
        await state.InitializeAsync("a1");
        Assert.NotNull(state.Current);

        // grace still counts
        _clock.Advance(TimeSpan.FromMinutes(12) - TimeSpan.FromSeconds(1));
        Assert.NotNull(state.Current);

        var changed = NextChange(state);
        _clock.Advance(TimeSpan.FromSeconds(2));
        await changed;

        Assert.Null(state.Current);
        Assert.Equal(0, _clock.PendingTimers);
    }

    [Fact]
    public async Task Extended_deadline_keeps_the_lock_when_the_old_one_passes()
    {
        SeedAttempt(deadlineAt: Now.AddMinutes(10));
        using var state = State();
        await state.InitializeAsync("a1");
        using (var db = _ctx.NewContext())
        {
            db.AgentTestAssignments.Single().DeadlineAt = Now.AddMinutes(30);
            db.SaveChanges();
        }
        _commands.Commands.Clear();

        _clock.Advance(TimeSpan.FromMinutes(13));
        await Until(() => _clock.PendingTimers == 1 && _commands.Commands.Count > 0);

        Assert.NotNull(state.Current);
    }

    [Fact]
    public async Task Far_deadline_arms_a_timer_within_a_day()
    {
        SeedAttempt(deadlineAt: Now.AddDays(100));
        using var state = State();
        await state.InitializeAsync("a1");
        Assert.NotNull(state.Current);
        Assert.Equal(1, _clock.PendingTimers);
        _commands.Commands.Clear();

        _clock.Advance(TimeSpan.FromDays(1));
        await Until(() => _clock.PendingTimers == 1 && _commands.Commands.Count > 0);

        Assert.NotNull(state.Current);
    }

    /// <summary>Waits for a condition a background refresh brings about.</summary>
    private static async Task Until(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < deadline, "condition not reached");
            await Task.Delay(10);
        }
    }

    [Fact]
    public async Task Edited_blocked_pages_are_picked_up_after_thirty_seconds_on_next_click()
    {
        SeedAttempt();
        using var state = State();
        await state.InitializeAsync("a1");
        using (var db = _ctx.NewContext())
        {
            db.BewerbungTests.Single().BlockedPages = TestLockRules.Serialize(["dienstverordnung", "gesetze"]);
            db.SaveChanges();
        }
        _commands.Commands.Clear();

        _clock.Advance(TimeSpan.FromSeconds(20));
        state.Navigated();
        Assert.Empty(_commands.Commands);
        Assert.False(state.Current!.Blocks("/gesetze"));

        _clock.Advance(TimeSpan.FromSeconds(11));
        var changed = NextChange(state);
        state.Navigated();
        await changed;

        Assert.True(state.Current!.Blocks("/gesetze"));
    }

    [Fact]
    public async Task Lock_decision_is_made_on_known_state_before_refresh()
    {
        var known = new TestLock("z1", "DVO-Test", ["dienstverordnung"]);
        var pending = new TaskCompletionSource<TestLock?>();
        var locks = Substitute.For<ITestLockService>();
        locks.GetActiveForAgentAsync("a1", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<TestLock?>(known), pending.Task);
        using var state = State(locks);
        await state.InitializeAsync("a1");
        _clock.Advance(TimeSpan.FromSeconds(31));

        var decided = state.Current;
        state.Navigated();

        Assert.Same(known, decided);
        Assert.Same(known, state.Current);
        var changed = NextChange(state);
        pending.SetResult(null);
        await changed;
        Assert.Null(state.Current);
    }

    [Fact]
    public async Task Dispose_unsubscribes()
    {
        SeedAttempt(deadlineAt: Now.AddMinutes(10));
        var state = State();
        await state.InitializeAsync("a1");
        Assert.Equal(1, _clock.PendingTimers);

        state.Dispose();
        _commands.Commands.Clear();
        _broadcaster.Report("z1", "a1");
        _clock.Advance(TimeSpan.FromMinutes(13));

        Assert.Equal(0, _clock.PendingTimers);
        Assert.Empty(_commands.Commands);
    }
}
