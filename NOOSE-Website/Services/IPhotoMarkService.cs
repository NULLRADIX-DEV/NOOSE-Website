using System.Security.Claims;
using NOOSE_Website.Models.Nr;

namespace NOOSE_Website.Services;

/// <summary>Stores the marks on record photos; the picture file is never touched.</summary>
public interface IPhotoMarkService
{
    /// <summary>Replaces the marks of one photo; throws when the actor may not change it or somebody was faster.</summary>
    /// <param name="photo">Kind and id, as PhotoMarkKeys writes them.</param>
    /// <param name="stamp">State the actor started from.</param>
    /// <returns>The stored text, null without a mark.</returns>
    Task<string?> SaveAsync(string photo, string? stamp, double ratio, IReadOnlyList<PhotoMarkInput> marks, ClaimsPrincipal actor,
        CancellationToken cancellationToken = default);
}
