using System.Security.Claims;
using NOOSE_Website.Models.DrugRoutes;

namespace NOOSE_Website.Services;

/// <summary>The categories of routes: everyone reads them, the leadership keeps them.</summary>
public interface IDrugRouteCategoryService
{
    /// <summary>Categories in order with visible route counts; a partner gets only those of his routes.</summary>
    Task<DrugRouteCategoryList> GetAsync(ViewerScope scope, CancellationToken cancellationToken = default);

    /// <summary>Adds a category at the end and returns its id.</summary>
    Task<string> AddAsync(string name, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    Task RenameAsync(string id, string name, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Moves a category up (-1) or down (1) by one place.</summary>
    Task MoveAsync(string id, int step, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Removes a category and moves its routes to the target, or leaves them without one.</summary>
    Task RemoveAsync(string id, string? targetId, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
}
