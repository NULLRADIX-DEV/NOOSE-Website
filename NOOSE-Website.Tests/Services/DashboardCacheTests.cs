using Microsoft.Extensions.Caching.Memory;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Services;

/// <summary>Dashboard cache sharing, failure and expiry.</summary>
public sealed class DashboardCacheTests
{
    private sealed class ManualClock(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset _now = now;
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan by) => _now += by;
    }

    private static readonly DashboardAudience Lead = new(true, TestScopes.Leader.Clearance);
    private static readonly DashboardAudience Other = new(false, TestScopes.Junior.Clearance);

    private static DashboardCache Build(TimeProvider? clock = null)
        => new(new MemoryCache(new MemoryCacheOptions()), clock ?? TimeProvider.System);

    [Fact]
    public async Task Concurrent_first_requests_share_one_load()
    {
        var cache = Build();
        var loads = 0;
        var gate = new TaskCompletionSource<int>();
        Task<int> Load(CancellationToken _)
        {
            Interlocked.Increment(ref loads);
            return gate.Task;
        }

        var a = cache.GetOrAddAsync("part", Lead, Load, default);
        var b = cache.GetOrAddAsync("part", Lead, Load, default);
        gate.SetResult(7);

        Assert.Equal(new[] { 7, 7 }, await Task.WhenAll(a, b));
        Assert.Equal(1, loads);
    }

    [Fact]
    public async Task First_requests_on_different_threads_share_one_load()
    {
        var cache = Build();
        var loads = 0;
        var gate = new TaskCompletionSource<int>();
        using var start = new ManualResetEventSlim();
        using var entered = new CountdownEvent(8);
        Task<int> Load(CancellationToken _)
        {
            Interlocked.Increment(ref loads);
            return gate.Task;
        }

        var callers = Enumerable.Range(0, 8).Select(_ => Task.Run(() =>
        {
            start.Wait();
            var pending = cache.GetOrAddAsync("part", Lead, Load, default);
            entered.Signal();
            return pending;
        })).ToArray();
        start.Set();
        Assert.True(entered.Wait(TimeSpan.FromSeconds(30)));
        Assert.All(callers, c => Assert.False(c.IsCompleted));
        gate.SetResult(3);

        Assert.All(await Task.WhenAll(callers), v => Assert.Equal(3, v));
        Assert.Equal(1, loads);
    }

    [Fact]
    public async Task A_failed_load_is_not_cached()
    {
        var cache = Build();
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            cache.GetOrAddAsync<int>("part", Lead, _ => throw new InvalidOperationException(), default));

        Assert.Equal(5, await cache.GetOrAddAsync("part", Lead, _ => Task.FromResult(5), default));
    }

    [Fact]
    public async Task Audiences_do_not_share_entries()
    {
        var cache = Build();
        await cache.GetOrAddAsync("part", Lead, _ => Task.FromResult(1), default);

        Assert.Equal(2, await cache.GetOrAddAsync("part", Other, _ => Task.FromResult(2), default));
        Assert.Equal(1, await cache.GetOrAddAsync("part", Lead, _ => Task.FromResult(3), default));
    }

    [Fact]
    public async Task Entries_expire_after_thirty_seconds()
    {
        var clock = new ManualClock(new DateTimeOffset(2026, 12, 15, 12, 0, 0, TimeSpan.Zero));
        var cache = Build(clock);
        await cache.GetOrAddAsync("part", Lead, _ => Task.FromResult(1), default);

        clock.Advance(TimeSpan.FromSeconds(29));
        Assert.Equal(1, await cache.GetOrAddAsync("part", Lead, _ => Task.FromResult(2), default));
        clock.Advance(TimeSpan.FromSeconds(2));
        Assert.Equal(2, await cache.GetOrAddAsync("part", Lead, _ => Task.FromResult(2), default));
    }

    [Fact]
    public async Task Clear_drops_every_entry()
    {
        var cache = Build();
        await cache.GetOrAddAsync("a", Lead, _ => Task.FromResult(1), default);
        await cache.GetOrAddAsync("b", Other, _ => Task.FromResult(1), default);

        cache.Clear();

        Assert.Equal(2, await cache.GetOrAddAsync("a", Lead, _ => Task.FromResult(2), default));
        Assert.Equal(2, await cache.GetOrAddAsync("b", Other, _ => Task.FromResult(2), default));
    }

    [Fact]
    public async Task Clear_beside_readers_never_touches_a_disposed_generation()
    {
        var cache = Build();
        var stop = false;
        var readers = Enumerable.Range(0, 4).Select(_ => Task.Run(async () =>
        {
            while (!Volatile.Read(ref stop))
            {
                await cache.GetOrAddAsync("part", Lead, _ => Task.FromResult(1), default);
            }
        })).ToArray();

        for (var i = 0; i < 2_000; i++)
        {
            cache.Clear();
        }
        Volatile.Write(ref stop, true);

        await Task.WhenAll(readers);
    }

    [Fact]
    public async Task A_cancelled_caller_does_not_fail_the_shared_load()
    {
        var cache = Build();
        var gate = new TaskCompletionSource<int>();
        using var cts = new CancellationTokenSource();
        var first = cache.GetOrAddAsync("part", Lead, _ => gate.Task, cts.Token);
        var second = cache.GetOrAddAsync("part", Lead, _ => gate.Task, default);

        cts.Cancel();
        gate.SetResult(9);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first);
        Assert.Equal(9, await second);
    }
}
