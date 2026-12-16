using System.Security.Claims;

namespace NOOSE_Website.Services.Prefetch;

/// <summary>Warms what a link opens, as its viewer, into the circuit's <see cref="PrefetchCache"/>.</summary>
public interface IPrefetcher
{
    /// <summary>Whether this prefetcher knows the relative path.</summary>
    bool Matches(string relativePath);

    /// <summary>Starts the load for the path; never throws and writes no log row.</summary>
    Task WarmAsync(string relativePath, ClaimsPrincipal user, PrefetchCache cache, CancellationToken ct);
}
