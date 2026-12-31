using System.Security.Claims;
using NOOSE_Website.Data.Entities.Recruiting;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Recruiting;

namespace NOOSE_Website.Services;

/// <summary>Job postings: what is open outside, and their upkeep by the Administration Division.</summary>
public interface IJobPostingService
{
    /// <summary>Open postings in their order; empty while the career module is off.</summary>
    Task<IReadOnlyList<PublicJobPosting>> GetOpenAsync(CancellationToken cancellationToken = default);

    /// <summary>One open posting, or null for every miss.</summary>
    Task<PublicJobPosting?> GetOpenAsync(string? slug, CancellationToken cancellationToken = default);

    /// <summary>All postings with their number of applications.</summary>
    Task<IReadOnlyList<(JobPosting Posting, int Applications)>> ListAsync(ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    Task<JobPosting?> GetAsync(string id, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Creates a draft without an id, else changes the posting; returns its id.</summary>
    Task<string> SaveAsync(string? id, JobPostingInput input, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    Task SetStatusAsync(string id, JobPostingStatus status, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Copies a posting into a new draft; returns the new id.</summary>
    Task<string> CopyAsync(string id, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    Task MoveAsync(string id, int step, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Removes a posting that is not published; its applications keep the title.</summary>
    Task RemoveAsync(string id, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
}
