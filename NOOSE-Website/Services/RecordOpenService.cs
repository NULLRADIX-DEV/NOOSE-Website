using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;

namespace NOOSE_Website.Services;

public sealed class RecordOpenService(
    IAccessLogService accessLog, IDbContextFactory<AppDbContext> dbFactory, RecordOpenOptions options) : IRecordOpenService
{
    private readonly SemaphoreSlim _gate = new(Math.Max(1, options.MaxConcurrency));

    public async Task<RecordOpenResult<THead>> OpenAsync<THead>(
        string entityType, string entityId, ViewerScope scope,
        Func<CancellationToken, Task<THead?>> loadHead, CancellationToken cancellationToken = default)
        where THead : class
    {
        var head = Gated(() => loadHead(cancellationToken), cancellationToken);
        var previous = Gated(() => accessLog.PreviousVisitAsync(entityType, entityId, cancellationToken), cancellationToken);
        var log = Gated(() => LogIfVisibleAsync(entityType, entityId, scope, cancellationToken), cancellationToken);
        await Task.WhenAll(head, previous, log);
        return await log is { } proof
            ? new RecordOpenResult<THead>(await head, await previous, proof)
            : new RecordOpenResult<THead>(null, null);
    }

    private async Task<T> Gated<T>(Func<Task<T>> step, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            return await step();
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<VisibilityProof?> LogIfVisibleAsync(string entityType, string entityId, ViewerScope scope, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (await VisibilityProof.CheckAsync(db, entityType, entityId, scope, cancellationToken) is not { } proof)
        {
            return null;
        }
        await accessLog.LogViewAsync(entityType, entityId, cancellationToken);
        return proof;
    }
}
