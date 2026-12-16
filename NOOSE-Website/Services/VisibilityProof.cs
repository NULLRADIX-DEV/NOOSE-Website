using NOOSE_Website.Data;

namespace NOOSE_Website.Services;

/// <summary>A passed visibility check, reused by the parts of one record open.</summary>
public sealed class VisibilityProof
{
    /// <summary>Upper bound even if a caller forgets to end it.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(10);

    private static readonly AsyncLocal<VisibilityProof?> Current = new();

    private readonly string _entityType;
    private readonly string _entityId;
    private readonly ViewerScope _scope;
    private readonly long _until;
    private volatile bool _ended;

    private VisibilityProof(string entityType, string entityId, ViewerScope scope, TimeSpan lifetime)
    {
        _entityType = entityType;
        _entityId = entityId;
        _scope = scope;
        _until = Environment.TickCount64 + (long)lifetime.TotalMilliseconds;
    }

    /// <summary>Checks once; null when the viewer may not see the record.</summary>
    public static Task<VisibilityProof?> CheckAsync(
        AppDbContext db, string entityType, string entityId, ViewerScope scope, CancellationToken cancellationToken = default)
        => CheckAsync(db, entityType, entityId, scope, Lifetime, cancellationToken);

    internal static async Task<VisibilityProof?> CheckAsync(
        AppDbContext db, string entityType, string entityId, ViewerScope scope, TimeSpan lifetime, CancellationToken cancellationToken)
        => await Visibility.IsRecordVisibleAsync(db, entityType, entityId, scope, cancellationToken)
            ? new VisibilityProof(entityType, entityId, scope, lifetime)
            : null;

    /// <summary>Same record and viewer pass without a query until the result is disposed.</summary>
    public IDisposable Enter()
    {
        var previous = Current.Value;
        Current.Value = this;
        return new Scope(this, previous);
    }

    /// <summary>True inside an entered, live proof for exactly this record and viewer.</summary>
    internal static bool Covers(string entityType, string entityId, ViewerScope scope)
        => Current.Value is { _ended: false } proof
            && Environment.TickCount64 < proof._until
            && string.Equals(proof._entityType, entityType, StringComparison.Ordinal)
            && string.Equals(proof._entityId, entityId, StringComparison.Ordinal)
            && proof._scope == scope;

    private sealed class Scope(VisibilityProof proof, VisibilityProof? previous) : IDisposable
    {
        public void Dispose()
        {
            // captured contexts too
            proof._ended = true;
            Current.Value = previous;
        }
    }
}
