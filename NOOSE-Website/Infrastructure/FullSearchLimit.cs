namespace NOOSE_Website.Infrastructure;

/// <summary>Caps concurrent full-search provider calls process-wide.</summary>
/// <remarks>Taken before <see cref="DbFanOutGate"/>, never while holding one of its slots; so no gated code may call full search.</remarks>
public sealed class FullSearchLimit(int slots, ILogger? logger = null)
{
    /// <summary>Production slots: half of <see cref="DbFanOutGate.DefaultSlots"/>.</summary>
    public const int DefaultSlots = DbFanOutGate.DefaultSlots / 2;

    private readonly DbFanOutGate _gate = new(slots, logger);

    /// <summary>Runs one full-search provider call inside a slot.</summary>
    public Task<T> RunAsync<T>(Func<Task<T>> call, CancellationToken ct) => _gate.RunAsync(call, ct);
}
