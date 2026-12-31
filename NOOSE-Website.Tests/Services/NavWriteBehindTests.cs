using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using NOOSE_Website.Data;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Infrastructure.CurrentUser;
using NOOSE_Website.Models.Navigation;
using NOOSE_Website.Services;
using NOOSE_Website.Tests.Infrastructure;

namespace NOOSE_Website.Tests.Services;

/// <summary>The write buffer behind "recently visited" and the onboarding marks.</summary>
public sealed class NavWriteBehindTests : IDisposable
{
    private readonly SqliteTestContext _ctx = new();
    private readonly CountingCommandInterceptor _commands = new();
    private readonly IMemoryCache _cache = new MemoryCache(new MemoryCacheOptions());
    private readonly CountingDbContextFactory _factory;
    private readonly NavWriteBehind _buffer;
    private readonly NavPreferencesService _service;

    public NavWriteBehindTests()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>(_ctx.Options).AddInterceptors(_commands).Options;
        _factory = new CountingDbContextFactory(_ctx, options);
        _buffer = new NavWriteBehind(_factory, _cache, NullLogger<NavWriteBehind>.Instance);
        _service = new NavPreferencesService(_factory, _cache, _buffer);
    }

    public void Dispose() => _ctx.Dispose();

    private void SeedAgent(string id)
    {
        using var db = _ctx.NewContext();
        db.Users.Add(Seed.Agent(id));
        db.SaveChanges();
    }

    private NavPreferences Stored(string id)
    {
        using var db = _ctx.NewContext();
        return NavPreferences.FromJson(db.Users.AsNoTracking().Where(a => a.Id == id)
            .Select(a => a.NavPreferencesJson).FirstOrDefault());
    }

    private static RecentItem Page(int i)
        => new($"/r{i}", $"L{i}", "i", null, null, new DateTime(2026, 7, 1, 0, 0, 0, DateTimeKind.Utc));

    private int Updates() => _commands.Commands.Count(c => c.Contains("UPDATE", StringComparison.OrdinalIgnoreCase));

    [Fact]
    public async Task Navigation_burst_costs_one_write()
    {
        SeedAgent("a1");
        await _service.GetAsync("a1");
        _commands.Commands.Clear();

        for (var i = 0; i < 10; i++)
        {
            await _service.PushRecentAsync("a1", Page(i));
        }
        await _buffer.FlushAsync(CancellationToken.None);

        Assert.Equal(1, Updates());
        var stored = Stored("a1").Recents;
        Assert.Equal(10, stored.Count);
        Assert.Equal("/r9", stored[0].Route);
    }

    [Fact]
    public async Task The_cap_of_fifteen_holds_through_the_buffer()
    {
        SeedAgent("a1");
        for (var i = 0; i < 20; i++)
        {
            await _service.PushRecentAsync("a1", Page(i));
        }
        await _buffer.FlushAsync(CancellationToken.None);

        var stored = Stored("a1").Recents;
        Assert.Equal(15, stored.Count);
        Assert.Equal("/r19", stored[0].Route);
        Assert.Equal("/r5", stored[^1].Route);
    }

    [Fact]
    public async Task Click_path_touches_the_database_zero_times()
    {
        SeedAgent("a1");
        await _service.GetAsync("a1");
        _commands.Commands.Clear();
        var saves = _factory.Saves;

        await _service.PushRecentAsync("a1", Page(1));
        await _service.MarkOnboardingStepAsync("a1", Onboarding.StepRecord);
        var read = await _service.GetAsync("a1");

        Assert.Empty(_commands.Commands);
        Assert.Equal(saves, _factory.Saves);
        Assert.Single(read.Recents);
        Assert.Contains(Onboarding.StepRecord, read.OnboardingDone);
    }

    [Fact]
    public async Task Two_tabs_see_the_same_recents_before_the_flush()
    {
        SeedAgent("a1");
        var tabTwo = new NavPreferencesService(_factory, _cache, _buffer);

        await _service.PushRecentAsync("a1", Page(1));
        await tabTwo.PushRecentAsync("a1", Page(2));

        Assert.Equal(["/r2", "/r1"], (await _service.GetAsync("a1")).Recents.Select(r => r.Route));
        Assert.Equal(["/r2", "/r1"], (await tabTwo.GetAsync("a1")).Recents.Select(r => r.Route));
    }

    [Fact]
    public async Task Cache_expiry_between_flushes_keeps_pending_recents()
    {
        SeedAgent("a1");
        await _service.PushRecentAsync("a1", Page(1));
        await _service.MarkOnboardingStepAsync("a1", Onboarding.StepSearch);
        _cache.Remove("nav:a1");

        var read = await _service.GetAsync("a1");

        Assert.Equal("/r1", Assert.Single(read.Recents).Route);
        Assert.Contains(Onboarding.StepSearch, read.OnboardingDone);
    }

    [Fact]
    public async Task Done_onboarding_step_queues_nothing()
    {
        SeedAgent("a1");
        await _service.MarkOnboardingStepAsync("a1", Onboarding.StepProfile);
        await _buffer.FlushAsync(CancellationToken.None);
        _commands.Commands.Clear();

        await _service.MarkOnboardingStepAsync("a1", Onboarding.StepProfile);
        await _buffer.FlushAsync(CancellationToken.None);

        Assert.Empty(_buffer.PendingFor("a1"));
        Assert.Empty(_commands.Commands);
    }

    [Fact]
    public async Task Open_onboarding_step_is_written_once()
    {
        SeedAgent("a1");
        await _service.GetAsync("a1");
        _commands.Commands.Clear();

        await _service.MarkOnboardingStepAsync("a1", Onboarding.StepHandbook);
        await _service.MarkOnboardingStepAsync("a1", Onboarding.StepHandbook);
        Assert.Single(_buffer.PendingFor("a1"));
        await _buffer.FlushAsync(CancellationToken.None);

        Assert.Equal(1, Updates());
        Assert.Contains(Onboarding.StepHandbook, Stored("a1").OnboardingDone);
    }

    [Fact]
    public async Task StopAsync_flushes_pending_writes()
    {
        SeedAgent("a1");
        await _buffer.StartAsync(CancellationToken.None);
        await _service.PushRecentAsync("a1", Page(1));

        await _buffer.StopAsync(CancellationToken.None);

        var fresh = new NavPreferencesService(_factory, new MemoryCache(new MemoryCacheOptions()));
        Assert.Equal("/r1", Assert.Single((await fresh.GetAsync("a1")).Recents).Route);
    }

    [Fact]
    public async Task Concurrent_flush_and_push_lose_nothing()
    {
        SeedAgent("a1");

        var pushes = Enumerable.Range(0, 100).Select(i => Task.Run(() => _service.PushRecentAsync("a1", Page(i))));
        var flushes = Enumerable.Range(0, 5).Select(_ => Task.Run(() => _buffer.FlushAsync(CancellationToken.None)));
        await Task.WhenAll(pushes.Concat(flushes));
        await _buffer.FlushAsync(CancellationToken.None);

        var live = (await _service.GetAsync("a1")).Recents.Select(r => r.Route).ToList();
        var stored = Stored("a1").Recents.Select(r => r.Route).ToList();
        Assert.Equal(15, stored.Count);
        Assert.Equal(15, stored.Distinct().Count());
        Assert.Equal(live, stored);
    }

    [Fact]
    public async Task Other_mutations_do_not_overwrite_pending_recents()
    {
        SeedAgent("a1");
        await _service.PushRecentAsync("a1", Page(1));

        await _service.SetUsageStatsOptOutAsync("a1", optOut: true);
        Assert.Single((await _service.GetAsync("a1")).Recents);
        await _buffer.FlushAsync(CancellationToken.None);

        var stored = Stored("a1");
        Assert.True(stored.UsageStatsOptOut);
        Assert.Single(stored.Recents);
    }

    [Fact]
    public async Task A_stamp_and_a_push_flushed_together_both_reach_the_database()
    {
        SeedAgent("a1");
        await _service.MarkOnboardingStepAsync("a1", Onboarding.StepProfile);
        await _service.PushRecentAsync("a1", Page(1));

        await _buffer.FlushAsync(CancellationToken.None);

        var fresh = new NavPreferencesService(_factory, new MemoryCache(new MemoryCacheOptions()));
        var read = await fresh.GetAsync("a1");
        Assert.Contains(Onboarding.StepProfile, read.OnboardingDone);
        Assert.Single(read.Recents);
    }

    [Fact]
    public async Task A_direct_mutation_racing_the_flush_loses_neither_side()
    {
        SeedAgent("a1");
        var start = new DateTime(2026, 7, 1, 0, 0, 0, DateTimeKind.Utc);
        for (var round = 0; round < 20; round++)
        {
            await _service.MarkOnboardingStepAsync("a1", $"step-{round}");
            await _service.PushRecentAsync("a1", Page(round));
            await Task.WhenAll(
                Task.Run(() => _buffer.FlushAsync(CancellationToken.None)),
                Task.Run(() => _service.SetUsageStatsOptOutAsync("a1", optOut: round % 2 == 1)),
                Task.Run(() => _service.SetChronikLastSeenAsync("a1", start.AddMinutes(round))));
        }
        await _buffer.FlushAsync(CancellationToken.None);

        var fresh = new NavPreferencesService(_factory, new MemoryCache(new MemoryCacheOptions()));
        var read = await fresh.GetAsync("a1");
        Assert.Equal(20, read.OnboardingDone.Count);
        Assert.Equal(15, read.Recents.Count);
        Assert.Equal("/r19", read.Recents[0].Route);
        Assert.Equal(start.AddMinutes(19), read.ChronikLastSeenUtc);
        Assert.True(read.UsageStatsOptOut);
    }

    [Fact]
    public async Task Shared_demo_account_never_buffers()
    {
        await _service.PushRecentAsync(DemoIdentity.AgentId, Page(1));
        await _service.MarkOnboardingStepAsync(DemoIdentity.AgentId, Onboarding.StepSearch);

        Assert.Empty(_buffer.PendingFor(DemoIdentity.AgentId));
        var read = await _service.GetAsync(DemoIdentity.AgentId);
        Assert.Single(read.Recents);
        Assert.Contains(Onboarding.StepSearch, read.OnboardingDone);
    }

    [Fact]
    public async Task Operations_of_one_agent_never_reach_another_agents_row()
    {
        SeedAgent("a1");
        SeedAgent("a2");
        await _service.PushRecentAsync("a1", Page(1));
        await _service.PushRecentAsync("a2", Page(2));
        await _service.MarkOnboardingStepAsync("a2", Onboarding.StepSearch);

        await _buffer.FlushAsync(CancellationToken.None);

        Assert.Equal("/r1", Assert.Single(Stored("a1").Recents).Route);
        Assert.Empty(Stored("a1").OnboardingDone);
        Assert.Equal("/r2", Assert.Single(Stored("a2").Recents).Route);
    }

    [Fact]
    public async Task A_deleted_agent_is_not_brought_back_by_the_flush()
    {
        SeedAgent("a1");
        await _service.PushRecentAsync("a1", Page(1));
        using (var db = _ctx.NewContext())
        {
            await db.Users.Where(a => a.Id == "a1").ExecuteDeleteAsync();
        }

        await _buffer.FlushAsync(CancellationToken.None);

        using var check = _ctx.NewContext();
        Assert.False(await check.Users.IgnoreQueryFilters().AnyAsync(a => a.Id == "a1"));
        Assert.Empty(_buffer.PendingFor("a1"));
    }

    private sealed class FlakyFactory(IDbContextFactory<AppDbContext> inner) : IDbContextFactory<AppDbContext>
    {
        public volatile bool Down;

        public AppDbContext CreateDbContext()
            => Down ? throw new InvalidOperationException("database down") : inner.CreateDbContext();
    }

    private (NavWriteBehind Buffer, NavPreferencesService Service, FlakyFactory Db) Flaky()
    {
        var db = new FlakyFactory(_factory);
        var buffer = new NavWriteBehind(db, _cache, NullLogger<NavWriteBehind>.Instance);
        return (buffer, new NavPreferencesService(db, _cache, buffer), db);
    }

    [Fact]
    public async Task The_queue_stays_bounded_while_flushes_fail()
    {
        SeedAgent("a1");
        var (buffer, service, db) = Flaky();
        await service.GetAsync("a1");
        db.Down = true;

        for (var i = 0; i < 1000; i++)
        {
            await service.PushRecentAsync("a1", Page(i));
            await service.MarkOnboardingStepAsync("a1", $"s{i % 3}");
            if (i % 300 == 299)
            {
                await buffer.FlushAsync(CancellationToken.None);
            }
        }

        Assert.True(buffer.PendingFor("a1").Count <= NavWriteBehind.MaxPendingPerAgent);
        db.Down = false;
        await buffer.FlushAsync(CancellationToken.None);
        var stored = Stored("a1");
        Assert.Equal(Enumerable.Range(985, 15).Reverse().Select(i => $"/r{i}"), stored.Recents.Select(r => r.Route));
        Assert.Equal(3, stored.OnboardingDone.Count);
    }

    [Fact]
    public async Task After_repeated_failures_the_agents_writes_are_dropped()
    {
        SeedAgent("a1");
        var (buffer, service, db) = Flaky();
        await service.GetAsync("a1");
        db.Down = true;
        await service.PushRecentAsync("a1", Page(1));

        for (var i = 0; i < NavWriteBehind.MaxFailedFlushes; i++)
        {
            Assert.NotEmpty(buffer.PendingFor("a1"));
            await buffer.FlushAsync(CancellationToken.None);
        }

        Assert.Empty(buffer.PendingFor("a1"));
        db.Down = false;
        await buffer.FlushAsync(CancellationToken.None);
        Assert.Empty(Stored("a1").Recents);
    }

    [Fact]
    public async Task Requeued_writes_land_in_order_once_a_corrupt_row_is_repaired()
    {
        SeedAgent("a1");
        using (var db = _ctx.NewContext())
        {
            await db.Users.Where(a => a.Id == "a1")
                .ExecuteUpdateAsync(s => s.SetProperty(a => a.NavPreferencesJson, "{not json"));
        }
        await _service.PushRecentAsync("a1", Page(1));
        await _service.PushRecentAsync("a1", Page(2));
        await _buffer.FlushAsync(CancellationToken.None);
        Assert.Equal(2, _buffer.PendingFor("a1").Count);
        await _service.PushRecentAsync("a1", Page(3));

        using (var db = _ctx.NewContext())
        {
            await db.Users.Where(a => a.Id == "a1")
                .ExecuteUpdateAsync(s => s.SetProperty(a => a.NavPreferencesJson, "{}"));
        }
        await _buffer.FlushAsync(CancellationToken.None);

        Assert.Equal(["/r3", "/r2", "/r1"], Stored("a1").Recents.Select(r => r.Route));
        Assert.Empty(_buffer.PendingFor("a1"));
    }

    [Fact]
    public async Task A_cancelled_shutdown_flush_keeps_the_writes_queued()
    {
        SeedAgent("a1");
        await _service.PushRecentAsync("a1", Page(1));
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await _buffer.FlushAsync(cts.Token);

        Assert.Single(_buffer.PendingFor("a1"));
    }

    [Fact]
    public async Task A_failing_agent_does_not_hold_back_the_others()
    {
        SeedAgent("a1");
        SeedAgent("a2");
        await _service.PushRecentAsync("a1", Page(1));
        await _service.PushRecentAsync("a2", Page(2));
        _buffer.Queue("a1", _ => throw new InvalidOperationException("boom"));

        await _buffer.FlushAsync(CancellationToken.None);

        Assert.Equal("/r2", Assert.Single(Stored("a2").Recents).Route);
        Assert.Equal(2, _buffer.PendingFor("a1").Count);
        await _buffer.StopAsync(CancellationToken.None);
    }

    /// <summary>The write is an ExecuteUpdate, so the barrier and the audit trail never see it, flushed or not.</summary>
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task Flush_under_the_production_chain_writes_like_a_direct_write(bool onlyReader, bool partner)
    {
        SeedAgent("a1");
        var user = new AuditChain.FixedUser(new CurrentUserInfo("a1", "Owl", onlyReader, partner, false));
        var options = AuditChain.Options(_ctx, user);
        var factory = new CountingDbContextFactory(_ctx, options);
        var buffer = new NavWriteBehind(factory, new MemoryCache(new MemoryCacheOptions()), NullLogger<NavWriteBehind>.Instance);
        var service = new NavPreferencesService(factory, new MemoryCache(new MemoryCacheOptions()), buffer);

        await service.PushRecentAsync("a1", Page(1));
        await buffer.FlushAsync(CancellationToken.None);

        Assert.Single(Stored("a1").Recents);
        using var db = _ctx.NewContext();
        Assert.Empty(await db.AuditLogs.ToListAsync());
    }
}
