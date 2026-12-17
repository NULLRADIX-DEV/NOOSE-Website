namespace NOOSE_Website.Services;

/// <summary>Concurrency cap for the parallel steps of opening a record.</summary>
public sealed record RecordOpenOptions(int MaxConcurrency = 3);

/// <summary>Head of an opened record, the viewer's previous visit and the passed visibility check.</summary>
public sealed record RecordOpenResult<THead>(THead? Head, DateTime? PreviousVisit, VisibilityProof? Proof = null) where THead : class;

/// <summary>Opens a record: loads its head and writes the access log row in parallel.</summary>
public interface IRecordOpenService
{
    /// <summary>Returns no head, and logs nothing, when the record is invisible or missing.</summary>
    Task<RecordOpenResult<THead>> OpenAsync<THead>(
        string entityType, string entityId, ViewerScope scope,
        Func<CancellationToken, Task<THead?>> loadHead, CancellationToken cancellationToken = default)
        where THead : class;
}
