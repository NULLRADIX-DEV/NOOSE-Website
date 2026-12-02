using System.Security.Claims;
using NOOSE_Website.Models.Recruiting;

namespace NOOSE_Website.Services;

/// <summary>Interview rating sheets on applications. Administration Division and leadership.</summary>
public interface IApplicationRatingService
{
    /// <summary>The viewer's sheet and, once they rated, averages and every sheet.</summary>
    Task<ApplicationRatingView> GetAsync(string bewerbungId, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Create or replace the actor's sheet while the application is open.</summary>
    Task SaveAsync(string bewerbungId, IReadOnlyDictionary<string, int> scores, ClaimsPrincipal actor,
        CancellationToken cancellationToken = default);

    /// <summary>Per application with sheets: count, and the total where the viewer already rated.</summary>
    Task<IReadOnlyDictionary<string, ApplicationScoreCell>> ScoresAsync(ClaimsPrincipal actor, CancellationToken cancellationToken = default);
}
