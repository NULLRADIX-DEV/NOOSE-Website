using System.Security.Claims;

namespace NOOSE_Website.Services;

/// <summary>Editor draft of a new record, preset to the level it will start on.</summary>
public interface IClearanceDefaults
{
    Task<ClearanceDraft> ForNewAsync(string entityType, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
}
