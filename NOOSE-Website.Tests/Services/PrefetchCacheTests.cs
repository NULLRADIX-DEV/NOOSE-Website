using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Prefetch;

namespace NOOSE_Website.Tests.Services;

/// <summary>The per-circuit prefetch store: taken once, short-lived, bounded and bound to its viewer.</summary>
public sealed class PrefetchCacheTests
{
    private static readonly ViewerScope Viewer =
        ViewerScope.From(ClaimsPrincipalBuilder.Agent("a1").WithRank(Rank.SpecialAgent).Build());

    private static (PrefetchCache Cache, ManualTimeProvider Clock, PartnerReleaseGeneration Generation) New()
    {
        var clock = new ManualTimeProvider(new DateTimeOffset(2026, 12, 16, 12, 0, 0, TimeSpan.Zero));
        var generation = new PartnerReleaseGeneration();
        return (new PrefetchCache(generation, clock), clock, generation);
    }

    [Fact]
    public async Task Take_returns_the_warmed_task_once()
    {
        var (cache, _, _) = New();
        cache.Put("k", Viewer, () => Task.FromResult(42));

        Assert.True(cache.TryTake<int>("k", Viewer, out var first));
        Assert.Equal(42, await first);
        Assert.False(cache.TryTake<int>("k", Viewer, out _));
    }

    [Fact]
    public void Entry_expires_after_the_lifetime()
    {
        var (cache, clock, _) = New();
        cache.Put("fresh", Viewer, () => Task.FromResult(1));
        cache.Put("stale", Viewer, () => Task.FromResult(2));

        clock.Advance(PrefetchCache.Lifetime - TimeSpan.FromMilliseconds(1));
        Assert.True(cache.TryTake<int>("fresh", Viewer, out _));
        clock.Advance(TimeSpan.FromMilliseconds(2));
        Assert.False(cache.TryTake<int>("stale", Viewer, out _));
    }

    [Fact]
    public void Capacity_drops_the_oldest()
    {
        var (cache, _, _) = New();
        for (var i = 0; i <= PrefetchCache.Capacity; i++)
        {
            var value = i;
            cache.Put($"k{i}", Viewer, () => Task.FromResult(value));
        }

        Assert.False(cache.TryTake<int>("k0", Viewer, out _));
        for (var i = 1; i <= PrefetchCache.Capacity; i++)
        {
            Assert.True(cache.TryTake<int>($"k{i}", Viewer, out _));
        }
    }

    [Fact]
    public void Failed_task_is_not_kept()
    {
        var (cache, _, _) = New();
        cache.Put<int>("now", Viewer, () => Task.FromException<int>(new InvalidOperationException()));
        var later = new TaskCompletionSource<int>();
        cache.Put("later", Viewer, () => later.Task);
        var cancelled = new TaskCompletionSource<int>();
        cache.Put("cancelled", Viewer, () => cancelled.Task);

        later.SetException(new InvalidOperationException());
        cancelled.SetCanceled();

        Assert.Equal(0, cache.Count);
        Assert.False(cache.TryTake<int>("now", Viewer, out _));
        Assert.False(cache.TryTake<int>("later", Viewer, out _));
        Assert.False(cache.TryTake<int>("cancelled", Viewer, out _));
    }

    [Fact]
    public void Throwing_load_leaves_nothing_and_does_not_throw()
    {
        var (cache, _, _) = New();

        cache.Put<int>("k", Viewer, () => throw new InvalidOperationException());

        Assert.False(cache.TryTake<int>("k", Viewer, out _));
    }

    [Fact]
    public void Cache_is_per_circuit_instance()
    {
        var (one, _, _) = New();
        var (two, _, _) = New();
        one.Put("k", Viewer, () => Task.FromResult(1));

        Assert.False(two.TryTake<int>("k", Viewer, out _));
        Assert.True(one.TryTake<int>("k", Viewer, out _));
    }

    [Fact]
    public void Partner_release_change_drops_the_entry()
    {
        var (cache, _, generation) = New();
        cache.Put("k", Viewer, () => Task.FromResult(1));

        generation.Bump();

        Assert.False(cache.TryTake<int>("k", Viewer, out _));
    }

    [Fact]
    public void Release_bumped_during_the_load_drops_the_entry()
    {
        var (cache, _, generation) = New();

        // bump mid-load
        cache.Put("k", Viewer, () =>
        {
            generation.Bump();
            return Task.FromResult(1);
        });

        Assert.False(cache.TryTake<int>("k", Viewer, out _));
    }

    [Fact]
    public void Another_viewer_does_not_take_the_entry()
    {
        var (cache, _, _) = New();
        var other = ViewerScope.From(ClaimsPrincipalBuilder.Agent("a2").WithRank(Rank.SpecialAgent).Build());
        var promoted = ViewerScope.From(ClaimsPrincipalBuilder.Agent("a1").WithRank(Rank.Director).Build());
        cache.Put("k", Viewer, () => Task.FromResult(1));
        cache.Put("p", Viewer, () => Task.FromResult(2));

        Assert.False(cache.TryTake<int>("k", other, out _));
        Assert.False(cache.TryTake<int>("k", Viewer, out _));
        Assert.False(cache.TryTake<int>("p", promoted, out _));
    }

    [Fact]
    public void Another_result_type_is_a_miss()
    {
        var (cache, _, _) = New();
        cache.Put("k", Viewer, () => Task.FromResult(1));

        Assert.False(cache.TryTake<string>("k", Viewer, out _));
    }

    [Fact]
    public void Clear_and_dispose_keep_nothing()
    {
        var (cache, _, _) = New();
        cache.Put("k", Viewer, () => Task.FromResult(1));
        cache.Clear();
        Assert.False(cache.TryTake<int>("k", Viewer, out _));

        var loads = 0;
        cache.Dispose();
        cache.Put("k", Viewer, () => Task.FromResult(++loads));
        Assert.False(cache.TryTake<int>("k", Viewer, out _));
        Assert.Equal(0, loads);
    }

    [Fact]
    public void Warm_runs_once_per_path_within_the_lifetime()
    {
        var (cache, clock, _) = New();

        Assert.True(cache.TryBeginWarm("/personen"));
        Assert.False(cache.TryBeginWarm("/personen"));
        Assert.True(cache.TryBeginWarm("/vorgaenge"));
        clock.Advance(PrefetchCache.Lifetime);
        Assert.True(cache.TryBeginWarm("/personen"));
    }

    [Fact]
    public void Warm_paths_are_bounded()
    {
        var (cache, _, _) = New();
        var started = Enumerable.Range(0, 100).Count(i => cache.TryBeginWarm($"/personen/{i}"));

        Assert.Equal(PrefetchCache.MaxWarmPaths, started);
    }

    [Fact]
    public void Code_navigation_clears_and_a_link_click_keeps()
    {
        var (cache, _, _) = New();
        cache.Put("k", Viewer, () => Task.FromResult(1));

        cache.Navigating(linkClick: true);
        Assert.Equal(1, cache.Count);

        cache.Navigating(linkClick: false);
        Assert.Equal(0, cache.Count);
        Assert.False(cache.TryTake<int>("k", Viewer, out _));
    }

    [Fact]
    public void Code_navigation_keeps_the_warm_limit()
    {
        var (cache, _, _) = New();
        Assert.True(cache.TryBeginWarm("/personen"));

        cache.Navigating(linkClick: false);

        Assert.False(cache.TryBeginWarm("/personen"));
    }

    [Theory]
    [InlineData("/personen", true)]
    [InlineData("/personen/abc-1", true)]
    [InlineData("/personen?archiv=Only", false)]
    [InlineData("/personen#x", false)]
    [InlineData("//evil.example/personen", false)]
    [InlineData("https://evil.example/personen", false)]
    [InlineData("personen", false)]
    [InlineData("/Personen", false)]
    [InlineData("/personen/..%2fadmin", false)]
    [InlineData("/personen\\x", false)]
    [InlineData("/personen\n", false)]
    [InlineData("/", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Only_plain_relative_paths_are_accepted(string? path, bool expected)
        => Assert.Equal(expected, PrefetchCache.IsPlainPath(path));

    [Fact]
    public void Overlong_path_is_refused()
        => Assert.False(PrefetchCache.IsPlainPath("/" + new string('a', 200)));

    [Fact]
    public async Task Take_or_load_falls_back_when_the_warmed_task_fails()
    {
        var (cache, _, _) = New();
        var warm = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        cache.Put("k", Viewer, () => warm.Task);

        var result = cache.TakeOrLoadAsync("k", Viewer, _ => Task.FromResult(7), CancellationToken.None);
        warm.SetException(new InvalidOperationException());

        Assert.Equal(7, await result);
    }

    [Fact]
    public async Task Take_or_load_takes_the_warmed_value()
    {
        var (cache, _, _) = New();
        cache.Put("k", Viewer, () => Task.FromResult(5));
        var loads = 0;

        var first = await cache.TakeOrLoadAsync("k", Viewer, _ => Task.FromResult(++loads), CancellationToken.None);
        var second = await cache.TakeOrLoadAsync("k", Viewer, _ => Task.FromResult(++loads), CancellationToken.None);
        var noKey = await cache.TakeOrLoadAsync(null, Viewer, _ => Task.FromResult(++loads), CancellationToken.None);

        Assert.Equal(5, first);
        Assert.Equal(1, second);
        Assert.Equal(2, noKey);
    }
}
