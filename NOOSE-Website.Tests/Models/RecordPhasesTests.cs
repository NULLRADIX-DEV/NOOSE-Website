using NOOSE_Website.Components.Common.Shared;

namespace NOOSE_Website.Tests.Models;

/// <summary>Parallel parts of a record page, with results of superseded runs dropped.</summary>
public sealed class RecordPhasesTests
{
    private static Task Within(Task task) => task.WaitAsync(TimeSpan.FromSeconds(10));

    [Fact]
    public async Task Parts_run_concurrently()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var started = 0;
        RecordPart Part() => RecordPart.Of(async _ =>
        {
            if (Interlocked.Increment(ref started) == 3) gate.SetResult();
            await gate.Task;
            return 1;
        }, _ => { });

        using var phases = new RecordPhases(() => Task.CompletedTask);
        var ct = phases.Begin();

        await Within(phases.RunAsync(ct, Part(), Part(), Part()));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Only_six_parts_load_at_once(bool oneByOne)
    {
        var full = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int running = 0, peak = 0, applied = 0;
        RecordPart Part() => RecordPart.Of(async _ =>
        {
            var now = Interlocked.Increment(ref running);
            InterlockedMax(ref peak, now);
            if (now == 6) full.TrySetResult();
            await release.Task;
            Interlocked.Decrement(ref running);
            return 1;
        }, _ => Interlocked.Increment(ref applied));

        using var phases = new RecordPhases(() => Task.CompletedTask);
        var ct = phases.Begin();
        var parts = Enumerable.Range(0, 20).Select(_ => Part()).ToArray();
        var run = oneByOne
            ? Task.WhenAll(parts.Select((p, i) => phases.RunLatestAsync($"part{i}", ct, p)))
            : phases.RunAsync(ct, parts);

        await Within(full.Task);
        Assert.Equal(6, running);
        release.SetResult();
        await Within(run);

        Assert.Equal(6, peak);
        Assert.Equal(20, applied);
    }

    private static void InterlockedMax(ref int target, int value)
    {
        int seen;
        while ((seen = Volatile.Read(ref target)) < value && Interlocked.CompareExchange(ref target, value, seen) != seen)
        {
        }
    }

    [Fact]
    public async Task A_superseded_part_waiting_for_a_slot_ends_without_loading()
    {
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var started = 0;
        RecordPart Part() => RecordPart.Of(async _ =>
        {
            Interlocked.Increment(ref started);
            await release.Task;
            return 1;
        }, _ => { });

        using var phases = new RecordPhases(() => Task.CompletedTask);
        var run = phases.RunAsync(phases.Begin(), Enumerable.Range(0, 7).Select(_ => Part()).ToArray());
        var next = phases.Begin();
        release.SetResult();
        await Within(run);

        Assert.Equal(6, started);
        await Within(phases.RunAsync(next, Enumerable.Range(0, 6).Select(_ => Part()).ToArray()));
        Assert.Equal(12, started);
    }

    [Fact]
    public async Task A_failed_part_gives_its_slot_back()
    {
        using var phases = new RecordPhases(() => Task.CompletedTask);
        var ct = phases.Begin();
        var failing = Enumerable.Range(0, 6)
            .Select(_ => RecordPart.Of<int>(_ => throw new InvalidOperationException("boom"), _ => { }))
            .ToArray();
        await Assert.ThrowsAsync<InvalidOperationException>(() => Within(phases.RunAsync(ct, failing)));
        var applied = false;

        await Within(phases.RunAsync(ct, RecordPart.Of(_ => Task.FromResult(1), _ => applied = true)));

        Assert.True(applied);
    }

    [Fact]
    public async Task Apply_and_rerender_run_per_finished_part()
    {
        var applied = 0;
        var rendered = 0;
        using var phases = new RecordPhases(() =>
        {
            Interlocked.Increment(ref rendered);
            return Task.CompletedTask;
        });
        var ct = phases.Begin();
        RecordPart Part() => RecordPart.Of(_ => Task.FromResult(7), v =>
        {
            Assert.Equal(7, v);
            Interlocked.Increment(ref applied);
        });

        await Within(phases.RunAsync(ct, Part(), Part()));

        Assert.Equal(2, applied);
        Assert.Equal(2, rendered);
    }

    [Fact]
    public async Task Superseded_run_neither_applies_nor_renders()
    {
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var applied = false;
        var rendered = false;
        using var phases = new RecordPhases(() =>
        {
            rendered = true;
            return Task.CompletedTask;
        });
        var first = phases.Begin();
        var run = phases.RunAsync(first, RecordPart.Of(async _ =>
        {
            await release.Task;
            return 1;
        }, _ => applied = true));

        var second = phases.Begin();
        release.SetResult();
        await Within(run);

        Assert.True(first.IsCancellationRequested);
        Assert.False(second.IsCancellationRequested);
        Assert.False(applied);
        Assert.False(rendered);
    }

    [Fact]
    public async Task Failure_is_rethrown_after_all_parts_finished()
    {
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var slowApplied = false;
        using var phases = new RecordPhases(() => Task.CompletedTask);
        var ct = phases.Begin();

        var run = phases.RunAsync(ct,
            RecordPart.Of<int>(_ => throw new InvalidOperationException("boom"), _ => { }),
            RecordPart.Of(async _ =>
            {
                await release.Task;
                return 1;
            }, _ => slowApplied = true));

        await Task.Yield();
        Assert.False(run.IsCompleted);
        release.SetResult();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => Within(run));
        Assert.Equal("boom", ex.Message);
        Assert.True(slowApplied);
    }

    [Fact]
    public async Task Cancelled_part_is_not_a_failure()
    {
        using var phases = new RecordPhases(() => Task.CompletedTask);
        var ct = phases.Begin();
        var applied = false;

        var run = phases.RunAsync(ct, RecordPart.Of<int>(async token =>
        {
            phases.Begin();
            token.ThrowIfCancellationRequested();
            await Task.Yield();
            return 1;
        }, _ => applied = true));

        await Within(run);

        Assert.False(applied);
    }

    [Fact]
    public void Dispose_cancels_the_running_token()
    {
        var phases = new RecordPhases(() => Task.CompletedTask);
        var ct = phases.Begin();

        phases.Dispose();

        Assert.True(ct.IsCancellationRequested);
    }

    [Fact]
    public async Task Begin_after_dispose_yields_a_cancelled_token_and_drops_the_run()
    {
        var phases = new RecordPhases(() => Task.CompletedTask);
        phases.Dispose();
        var applied = false;

        var ct = phases.Begin();
        await Within(phases.RunAsync(ct, RecordPart.Of(_ => Task.FromResult(1), _ => applied = true)));

        Assert.True(ct.IsCancellationRequested);
        Assert.False(applied);
    }

    [Fact]
    public async Task Cancelled_run_starts_no_part()
    {
        using var phases = new RecordPhases(() => Task.CompletedTask);
        var ct = phases.Begin();
        phases.Begin();
        var started = false;

        await Within(phases.RunAsync(ct, RecordPart.Of(_ =>
        {
            started = true;
            return Task.FromResult(1);
        }, _ => { })));

        Assert.False(started);
    }

    [Fact]
    public async Task Own_cancellation_of_a_part_is_a_failure()
    {
        using var phases = new RecordPhases(() => Task.CompletedTask);
        var ct = phases.Begin();

        await Assert.ThrowsAsync<OperationCanceledException>(() => Within(phases.RunAsync(ct,
            RecordPart.Of<int>(_ => throw new OperationCanceledException(), _ => { }))));
    }

    [Fact]
    public async Task Second_run_applies_after_superseding_the_first()
    {
        using var phases = new RecordPhases(() => Task.CompletedTask);
        var first = phases.Begin();
        var second = phases.Begin();
        var applied = new List<int>();

        await Within(phases.RunAsync(first, RecordPart.Of(_ => Task.FromResult(1), applied.Add)));
        await Within(phases.RunAsync(second, RecordPart.Of(_ => Task.FromResult(2), applied.Add)));

        Assert.Equal([2], applied);
    }

    [Fact]
    public async Task Older_reload_of_the_same_key_never_overwrites_a_newer_one()
    {
        var releaseOld = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var phases = new RecordPhases(() => Task.CompletedTask);
        var ct = phases.Begin();
        var shown = 0;

        var older = phases.RunLatestAsync("header", ct, RecordPart.Of(async _ =>
        {
            await releaseOld.Task;
            return 1;
        }, v => shown = v));
        var newer = phases.RunLatestAsync("header", ct, RecordPart.Of(_ => Task.FromResult(2), v => shown = v));
        await Within(newer);
        releaseOld.SetResult();
        await Within(older);

        Assert.Equal(2, shown);
    }

    [Fact]
    public async Task Reloads_of_different_keys_do_not_drop_each_other()
    {
        var releaseA = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var phases = new RecordPhases(() => Task.CompletedTask);
        var ct = phases.Begin();
        var applied = new List<string>();

        // per-key counter
        var a = phases.RunLatestAsync("a", ct, RecordPart.Of(async _ =>
        {
            await releaseA.Task;
            return 1;
        }, _ => applied.Add("a")));
        await Within(phases.RunLatestAsync("b", ct, RecordPart.Of(_ => Task.FromResult(1), _ => applied.Add("b"))));
        releaseA.SetResult();
        await Within(a);

        Assert.Equal(["b", "a"], applied);
    }

    [Fact]
    public async Task Reload_that_overtakes_the_same_keyed_part_of_a_full_run_wins()
    {
        var releaseOld = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var phases = new RecordPhases(() => Task.CompletedTask);
        var ct = phases.Begin();
        var shown = 0;

        var full = phases.RunAsync(ct, RecordPart.Of(async _ =>
        {
            await releaseOld.Task;
            return 1;
        }, v => shown = v).Keyed("header"));
        await Within(phases.RunLatestAsync("header", ct, RecordPart.Of(_ => Task.FromResult(2), v => shown = v)));
        releaseOld.SetResult();
        await Within(full);

        Assert.Equal(2, shown);
    }

    [Fact]
    public async Task Invalidated_key_drops_an_inflight_part()
    {
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var phases = new RecordPhases(() => Task.CompletedTask);
        var ct = phases.Begin();
        var applied = false;

        var run = phases.RunLatestAsync("threat", ct, RecordPart.Of(async _ =>
        {
            await release.Task;
            return 1;
        }, _ => applied = true));
        phases.Invalidate("threat");
        release.SetResult();
        await Within(run);

        Assert.False(applied);
    }
}
