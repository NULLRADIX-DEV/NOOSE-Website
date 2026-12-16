using System.Runtime.CompilerServices;
using System.Threading.Channels;

namespace NOOSE_Website.Infrastructure.Threat;

/// <summary>Hands person ids to the background score worker.</summary>
public interface IThreatScoreQueue
{
    /// <summary>Queues a recalculation; never throws and never waits.</summary>
    void Enqueue(string personId);
}

/// <summary>Process-wide queue holding each id at most once.</summary>
public sealed class ThreatScoreQueue : IThreatScoreQueue
{
    private readonly Channel<string> _channel = Channel.CreateUnbounded<string>(
        new UnboundedChannelOptions { SingleReader = true });
    private readonly HashSet<string> _pending = [];

    public void Enqueue(string personId)
    {
        lock (_pending)
        {
            if (!_pending.Add(personId))
            {
                return;
            }
            if (!_channel.Writer.TryWrite(personId))
            {
                _pending.Remove(personId);
            }
        }
    }

    /// <summary>Reads ids until completed; yielding frees the id for requeueing.</summary>
    public async IAsyncEnumerable<string> ReadAllAsync([EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await foreach (var id in _channel.Reader.ReadAllAsync(cancellationToken))
        {
            lock (_pending)
            {
                _pending.Remove(id);
            }
            yield return id;
        }
    }

    public void Complete() => _channel.Writer.TryComplete();
}
