using NOOSE_Website.Infrastructure;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>The fan-out gate holds no more than its slots and always gives them back.</summary>
public sealed class DbFanOutGateTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task Never_holds_more_than_its_slots()
    {
        var gate = new DbFanOutGate(3);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var running = 0;
        var queries = Enumerable.Range(0, 10).Select(i => gate.RunAsync(async () =>
        {
            Interlocked.Increment(ref running);
            await release.Task;
            return i;
        }, CancellationToken.None)).ToList();

        var until = DateTime.UtcNow + Limit;
        while (Volatile.Read(ref running) < 3)
        {
            Assert.True(DateTime.UtcNow < until, "three slots not taken in time");
            await Task.Delay(10);
        }
        await Task.Delay(50);
        Assert.Equal(3, Volatile.Read(ref running));

        release.SetResult();
        Assert.Equal(Enumerable.Range(0, 10), await Task.WhenAll(queries).WaitAsync(Limit));
        Assert.Equal(3, gate.Peak);
        Assert.Equal(10, gate.Entered);
    }

    [Fact]
    public async Task A_failed_query_gives_its_slot_back()
    {
        var gate = new DbFanOutGate(1);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            gate.RunAsync<int>(() => throw new InvalidOperationException("boom"), CancellationToken.None));

        Assert.Equal(7, await gate.RunAsync(() => Task.FromResult(7), CancellationToken.None).WaitAsync(Limit));
    }

    [Fact]
    public async Task A_cancelled_wait_takes_no_slot()
    {
        var gate = new DbFanOutGate(1);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var holder = gate.RunAsync(async () => { await release.Task; return 1; }, CancellationToken.None);
        using var cancel = new CancellationTokenSource();

        var waiting = gate.RunAsync(() => Task.FromResult(2), cancel.Token);
        cancel.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting);

        release.SetResult();
        await holder.WaitAsync(Limit);
        Assert.Equal(3, await gate.RunAsync(() => Task.FromResult(3), CancellationToken.None).WaitAsync(Limit));
        Assert.Equal(2, gate.Entered);
    }

    [Fact]
    public void Zero_slots_are_refused()
        => Assert.Throws<ArgumentOutOfRangeException>(() => new DbFanOutGate(0));
}
