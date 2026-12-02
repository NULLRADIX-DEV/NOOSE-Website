using System.Security.Claims;
using NOOSE_Website.Models.Recruiting;

namespace NOOSE_Website.Services;

/// <summary>The categories of the application rating sheet.</summary>
public interface IRatingCategoryService
{
    /// <summary>Stored categories, or the seed list when none are stored.</summary>
    Task<IReadOnlyList<RatingCategory>> GetAsync(CancellationToken cancellationToken = default);

    /// <summary>Replace the list; ids stay, removal only by archiving. Administration Division or leadership.</summary>
    Task SaveAsync(IReadOnlyList<RatingCategory> categories, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
}
