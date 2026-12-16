namespace NOOSE_Website.Infrastructure;

/// <summary>Caps full-search provider calls process-wide, so heavy searches never take the whole shared gate.</summary>
/// <remarks>Taken before <see cref="DbFanOutGate"/>, never while holding one of its slots; the order stays acyclic.</remarks>
public sealed class FullSearchLimit(int slots)
{
    /// <summary>Production slots: half of <see cref="DbFanOutGate.DefaultSlots"/>.</summary>
    public const int DefaultSlots = DbFanOutGate.DefaultSlots / 2;

    /// <summary>Process-wide instance for callers that do not inject one.</summary>
    public static FullSearchLimit Shared { get; } = new(DefaultSlots);

    /// <summary>Runs one full-search provider call inside a slot.</summary>
    public Task<T> RunAsync<T>(Func<Task<T>> call, CancellationToken ct) => _gate.RunAsync(call, ct);

    private readonly DbFanOutGate _gate = new(slots);
}
