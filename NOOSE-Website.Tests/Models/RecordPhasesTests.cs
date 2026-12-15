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

        Assert.Equal(3, started);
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
}
