using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NOOSE_Website.Data;
using NOOSE_Website.Infrastructure.Threat;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.People;
using NOOSE_Website.Models.Threat;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Public;
using NOOSE_Website.Tests.Infrastructure;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Threat;

/// <summary>The score queue, its worker and the catch-up of scores that went stale while the app was down.</summary>
public sealed class ThreatScoreQueueTests
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);

    private static PersonService BuildPeople(SqliteTestContext ctx, IThreatScoreQueue queue)
        => new(ctx.Factory, Substitute.For<NOOSE_Website.Infrastructure.Storage.IFileStorageService>(),
            Substitute.For<IProfileSuggestionService>(), Substitute.For<ICaseNumberService>(),
            Substitute.For<IThreatScoreService>(), Substitute.For<INotificationService>(),
            Substitute.For<IPublicWantedService>(), Substitute.For<IRecencyService>(), queue);

    private static ThreatScoreWorker BuildWorker(ThreatScoreQueue queue, IThreatScoreService threat,
        ILogger<ThreatScoreWorker>? logger = null)
    {
        var services = new ServiceCollection().AddScoped(_ => threat).BuildServiceProvider();
        return new ThreatScoreWorker(queue, services.GetRequiredService<IServiceScopeFactory>(),
            logger ?? NullLogger<ThreatScoreWorker>.Instance);
    }

    private static async Task<string> TakeAsync(ThreatScoreQueue queue)
    {
        using var cts = new CancellationTokenSource(Wait);
        await foreach (var id in queue.ReadAllAsync(cts.Token))
        {
            return id;
        }
        throw new InvalidOperationException("queue completed");
    }

    private static PersonInput Input(string name = "Neu Person") => new() { Name = name };

    private static System.Security.Claims.ClaimsPrincipal Leader()
        => ClaimsPrincipalBuilder.Agent("lead").WithRank(Rank.Director).Build();

    [Fact]
    public async Task Refresh_returns_without_waiting_for_the_score()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.People.Add(Seed.Person("p1"));
            db.SaveChanges();
        }
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var threat = Substitute.For<IThreatScoreService>();
        threat.NewCalculatePersonScoreAsync("p1", Arg.Any<CancellationToken>()).Returns(async _ =>
        {
            started.TrySetResult();
            await release.Task;
        });
        var queue = new ThreatScoreQueue();
        var worker = BuildWorker(queue, threat);
        await worker.StartAsync(CancellationToken.None);
        try
        {
            // the score is held back until the finally block, so a refresh that waits for it can only time out here
            await BuildPeople(ctx, queue).RefreshAsync("p1", Input(), Leader()).WaitAsync(Wait);

            await started.Task.WaitAsync(Wait);
            await threat.Received(1).NewCalculatePersonScoreAsync("p1", Arg.Any<CancellationToken>());
        }
        finally
        {
            release.TrySetResult();
            await worker.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task Refresh_enqueues_the_person_exactly_once()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.People.Add(Seed.Person("p1"));
            db.SaveChanges();
        }
        var queue = Substitute.For<IThreatScoreQueue>();

        await BuildPeople(ctx, queue).RefreshAsync("p1", Input(), Leader());

        queue.Received(1).Enqueue("p1");
    }

    [Fact]
    public async Task Queue_coalesces_the_same_person()
    {
        var queue = new ThreatScoreQueue();
        queue.Enqueue("p1");
        queue.Enqueue("p1");
        queue.Enqueue("p1");
        queue.Enqueue("p2");

        Assert.Equal("p1", await TakeAsync(queue));
        Assert.Equal("p2", await TakeAsync(queue));

        queue.Enqueue("p1");
        Assert.Equal("p1", await TakeAsync(queue));
        queue.Complete();
        using var cts = new CancellationTokenSource(Wait);
        Assert.Empty(await queue.ReadAllAsync(cts.Token).ToListAsync(cts.Token));
    }

    [Fact]
    public async Task Edit_during_a_running_calculation_queues_a_fresh_run()
    {
        var queue = new ThreatScoreQueue();
        queue.Enqueue("p1");
        Assert.Equal("p1", await TakeAsync(queue));

        queue.Enqueue("p1");

        Assert.Equal("p1", await TakeAsync(queue));
    }

    [Fact]
    public async Task Refresh_still_succeeds_when_the_queue_is_full_or_stopped()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.People.Add(Seed.Person("p1"));
            db.SaveChanges();
        }
        var queue = new ThreatScoreQueue();
        queue.Complete();

        await BuildPeople(ctx, queue).RefreshAsync("p1", Input("Geändert"), Leader());

        using var check = ctx.NewContext();
        Assert.Equal("Geändert", (await check.People.SingleAsync(p => p.Id == "p1")).Name);
    }

    [Fact]
    public async Task Worker_survives_a_failing_calculation()
    {
        var logger = Substitute.For<ILogger<ThreatScoreWorker>>();
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var threat = Substitute.For<IThreatScoreService>();
        threat.NewCalculatePersonScoreAsync("bad", Arg.Any<CancellationToken>())
            .Returns<Task>(_ => throw new InvalidOperationException("boom"));
        threat.NewCalculatePersonScoreAsync("good", Arg.Any<CancellationToken>()).Returns(_ =>
        {
            done.TrySetResult();
            return Task.CompletedTask;
        });
        var queue = new ThreatScoreQueue();
        var worker = BuildWorker(queue, threat, logger);
        await worker.StartAsync(CancellationToken.None);
        try
        {
            queue.Enqueue("bad");
            queue.Enqueue("good");

            await done.Task.WaitAsync(Wait);
        }
        finally
        {
            await worker.StopAsync(CancellationToken.None);
        }

        // the failure is logged once, as a warning, and does not stop the loop
        Assert.Single(logger.ReceivedCalls(), c => c.GetMethodInfo().Name == nameof(ILogger.Log)
            && (LogLevel)c.GetArguments()[0]! == LogLevel.Warning);
    }

    [Fact]
    public async Task Sweep_worker_recalculates_people_changed_after_their_score_before_sweeping()
    {
        using var ctx = new SqliteTestContext();
        var scored = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
        using (var db = ctx.NewContext())
        {
            db.People.AddRange(
                Seed.Person("stale", configure: p => { p.ScoreCalculatedAt = scored; p.ModifiedAt = scored.AddHours(1); }),
                Seed.Person("unscored", configure: p => p.ModifiedAt = scored),
                Seed.Person("fresh", configure: p => { p.ScoreCalculatedAt = scored; p.ModifiedAt = scored.AddHours(-1); }),
                Seed.Person("untouched", configure: p => p.ScoreCalculatedAt = scored),
                Seed.Person("new"),
                Seed.Person("archived", configure: p => { p.IsArchived = true; p.ModifiedAt = scored; }));
            db.SaveChanges();
        }
        var seen = new List<string>();
        var both = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var threat = Substitute.For<IThreatScoreService>();
        threat.NewCalculatePersonScoreAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            lock (seen)
            {
                seen.Add(call.Arg<string>());
                if (seen.Count == 2)
                {
                    both.TrySetResult();
                }
            }
            return Task.CompletedTask;
        });
        var services = new ServiceCollection().AddScoped(_ => threat)
            .AddSingleton<IDbContextFactory<AppDbContext>>(ctx.Factory).BuildServiceProvider();
        var worker = new ThreatScoreSweepWorker(services.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<ThreatScoreSweepWorker>.Instance);

        await worker.StartAsync(CancellationToken.None);
        try
        {
            await both.Task.WaitAsync(Wait);
        }
        finally
        {
            await worker.StopAsync(CancellationToken.None);
        }

        // only what changed after its score, not every person on every boot; asserted on the set itself as well,
        // because a stray extra id could still be queued behind the two awaited ones
        using (var db = ctx.NewContext())
        {
            Assert.Equal(["stale", "unscored"], ThreatScoreSweepWorker.StaleScoreIds(db).ToList().Order().ToArray());
        }
        lock (seen)
        {
            Assert.Equal(["stale", "unscored"], seen.Order().ToArray());
        }
    }

    [Fact]
    public async Task Sweep_worker_ends_cleanly_when_stopping_whatever_the_exception()
    {
        // a host that is shutting down can fail the catch-up with something other than a cancellation
        using var stopping = new CancellationTokenSource();
        var scopes = Substitute.For<IServiceScopeFactory>();
        scopes.CreateScope().Returns(_ =>
        {
            stopping.Cancel();
            throw new ObjectDisposedException("services");
        });
        var worker = new ThreatScoreSweepWorker(scopes, NullLogger<ThreatScoreSweepWorker>.Instance);

        await worker.StartAsync(stopping.Token);
        await worker.ExecuteTask!.WaitAsync(Wait);

        Assert.True(worker.ExecuteTask.IsCompletedSuccessfully);
    }

    [Fact]
    public async Task Sweep_worker_logs_a_warning_not_an_error_when_the_sweep_fails_while_stopping()
    {
        using var stopping = new CancellationTokenSource();
        var calls = 0;
        var scopes = Substitute.For<IServiceScopeFactory>();
        scopes.CreateScope().Returns(_ =>
        {
            // the first scope belongs to the catch-up, the second to the sweep
            if (++calls == 1)
            {
                throw new InvalidOperationException("catch-up");
            }
            stopping.Cancel();
            throw new ObjectDisposedException("services");
        });
        var logger = new LevelLogger();
        var worker = new ThreatScoreSweepWorker(scopes, logger, new ImmediateTimeProvider());

        await worker.StartAsync(stopping.Token);
        await worker.ExecuteTask!.WaitAsync(Wait);

        Assert.True(worker.ExecuteTask.IsCompletedSuccessfully);
        Assert.DoesNotContain(LogLevel.Error, logger.Levels);
        Assert.Contains(LogLevel.Warning, logger.Levels);
    }

    private sealed class LevelLogger : ILogger<ThreatScoreSweepWorker>
    {
        public List<LogLevel> Levels { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            lock (Levels)
            {
                Levels.Add(logLevel);
            }
        }
    }

    /// <summary>Every timer fires at once, so the 60 s start-up delay and the first interval tick take no time.</summary>
    private sealed class ImmediateTimeProvider : TimeProvider
    {
        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            callback(state);
            return new NoTimer();
        }

        private sealed class NoTimer : ITimer
        {
            public bool Change(TimeSpan dueTime, TimeSpan period) => true;

            public void Dispose()
            {
            }

            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }

    [Fact]
    public async Task Calculation_reports_the_person_once()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.People.Add(Seed.Person("p1", configure: p => p.Classification = Classification.SuspicionCase));
            db.SaveChanges();
        }
        var config = Substitute.For<IThreatScoreConfigService>();
        config.GetAsync(Arg.Any<CancellationToken>()).Returns(ThreatScoreConfiguration.Default());
        var broadcaster = new PersonScoreBroadcaster();
        var reported = new List<string>();
        int? scoreSeenOnReport = null;
        broadcaster.Changed += id =>
        {
            reported.Add(id);
            using var db = ctx.NewContext();
            scoreSeenOnReport = db.People.Single(p => p.Id == id).ThreatScore;
        };
        var svc = new ThreatScoreService(ctx.Factory, config, Substitute.For<INotificationService>(),
            broadcaster: broadcaster);

        await svc.NewCalculatePersonScoreAsync("p1");

        Assert.Equal(new[] { "p1" }, reported);
        Assert.NotNull(scoreSeenOnReport);
    }

    [Fact]
    public async Task Failed_calculation_reports_nothing()
    {
        using var ctx = new SqliteTestContext();
        var config = Substitute.For<IThreatScoreConfigService>();
        config.GetAsync(Arg.Any<CancellationToken>()).Returns<ThreatScoreConfiguration>(_ => throw new InvalidOperationException("boom"));
        var broadcaster = new PersonScoreBroadcaster();
        var reported = new List<string>();
        broadcaster.Changed += reported.Add;
        var svc = new ThreatScoreService(ctx.Factory, config, Substitute.For<INotificationService>(),
            broadcaster: broadcaster);

        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.NewCalculatePersonScoreAsync("p1"));

        Assert.Empty(reported);
    }
}
