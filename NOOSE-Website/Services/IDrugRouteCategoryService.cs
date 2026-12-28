using System.Security.Claims;
using NOOSE_Website.Models.DrugRoutes;

namespace NOOSE_Website.Services;

/// <summary>The categories of routes: everyone reads them, the leadership keeps them.</summary>
public interface IDrugRouteCategoryService
{
    /// <summary>The categories in order, counted over the routes the viewer sees; a partner gets only those of his routes.</summary>
    Task<DrugRouteCategoryList> GetAsync(ViewerScope scope, CancellationToken cancellationToken = default);

    /// <summary>Adds a category at the end and returns its id.</summary>
    Task<string> AddAsync(string name, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    Task RenameAsync(string id, string name, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Moves a category up (-1) or down (1) by one place.</summary>
    Task MoveAsync(string id, int step, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Removes a category; its routes go to <paramref name="targetId"/>, or stay without one when it is null.</summary>
    Task RemoveAsync(string id, string? targetId, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
}
