using NOOSE_Website.Components.Common.Shared;

namespace NOOSE_Website.Tests.Components;

/// <summary>Serialised loads with a follow-up and a stale flag.</summary>
public class SerialLoadTests
{
    private sealed class Loads
    {
        public int Count;
        public int Running;
        public int Max;
        public Func<int, Task> Body = _ => Task.CompletedTask;

        public async Task RunAsync()
        {
            var n = Interlocked.Increment(ref Count);
            Max = Math.Max(Max, Interlocked.Increment(ref Running));
            try
            {
                await Body(n);
            }
            finally
            {
                Interlocked.Decrement(ref Running);
            }
        }
    }

    [Fact]
    public async Task Caller_during_a_load_waits_for_the_follow_up()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var loads = new Loads { Body = n => n == 1 ? gate.Task : Task.CompletedTask };
        var serial = new SerialLoad(loads.RunAsync);

        var first = serial.RunAsync();
        Assert.True(serial.Loading);
        var queued = serial.RunAsync();
        Assert.False(queued.IsCompleted);

        gate.SetResult();

        Assert.True(await first);
        Assert.False(await queued);
        Assert.Equal(2, loads.Count);
        Assert.Equal(1, loads.Max);
        Assert.False(serial.Loading);
    }

    [Fact]
    public async Task Queued_requests_fold_into_one_follow_up()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var loads = new Loads { Body = n => n == 1 ? gate.Task : Task.CompletedTask };
        var serial = new SerialLoad(loads.RunAsync);

        var first = serial.RunAsync();
        Assert.True(serial.QueueFollowUp());
        var queued = serial.RunAsync();
        gate.SetResult();
        await first;
        await queued;

        Assert.Equal(2, loads.Count);
    }

    [Fact]
    public async Task Failure_without_a_follow_up_throws_and_marks_stale()
    {
        var loads = new Loads { Body = _ => throw new InvalidOperationException("boom") };
        var serial = new SerialLoad(loads.RunAsync);

        await Assert.ThrowsAsync<InvalidOperationException>(serial.RunAsync);

        Assert.True(serial.Stale);
        Assert.False(serial.Loading);
    }

    [Fact]
    public async Task Failure_with_a_follow_up_retries_and_clears_stale()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var loads = new Loads
        {
            Body = async n =>
            {
                if (n == 1)
                {
                    await gate.Task;
                    throw new InvalidOperationException("boom");
                }
            }
        };
        var serial = new SerialLoad(loads.RunAsync);

        var first = serial.RunAsync();
        Assert.True(serial.QueueFollowUp());
        gate.SetResult();

        Assert.True(await first);
        Assert.Equal(2, loads.Count);
        Assert.False(serial.Stale);
    }

    [Fact]
    public async Task Stop_ends_the_follow_up()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var loads = new Loads { Body = n => n == 1 ? gate.Task : Task.CompletedTask };
        var serial = new SerialLoad(loads.RunAsync);

        var first = serial.RunAsync();
        serial.QueueFollowUp();
        serial.Stop();
        gate.SetResult();
        await first;

        Assert.Equal(1, loads.Count);
    }

    [Fact]
    public void Follow_up_is_refused_while_idle()
        => Assert.False(new SerialLoad(() => Task.CompletedTask).QueueFollowUp());
}
