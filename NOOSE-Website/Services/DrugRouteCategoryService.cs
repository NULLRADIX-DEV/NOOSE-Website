using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.DrugRoutes;
using NOOSE_Website.Models.DrugRoutes;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Services;

/// <inheritdoc cref="IDrugRouteCategoryService" />
public class DrugRouteCategoryService(IDbContextFactory<AppDbContext> dbFactory) : IDrugRouteCategoryService
{
    public async Task<DrugRouteCategoryList> GetAsync(ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var categories = await db.DrugRouteCategories.AsNoTracking()
            .OrderBy(c => c.Sorting).ThenBy(c => c.Name)
            .Select(c => new { c.Id, c.Name })
            .ToListAsync(cancellationToken);
        var counts = await CountQuery(db, scope).ToListAsync(cancellationToken);
        int Count(string? id, bool archived) => counts.Where(c => c.CategoryId == id && c.Archived == archived).Sum(c => c.Count);

        var rows = categories.Select(c => new DrugRouteCategoryRow(c.Id, c.Name, Count(c.Id, false), Count(c.Id, true)))
            // a name alone would tell a partner what else there is
            .Where(r => !scope.IsPartner || r.Routes + r.Archived > 0)
            .ToList();
        return new DrugRouteCategoryList(rows, Count(null, false));
    }

    public sealed record CategoryCount(string? CategoryId, bool Archived, int Count);

    /// <summary>Visible routes per category, stock and archive apart.</summary>
    public static IQueryable<CategoryCount> CountQuery(AppDbContext db, ViewerScope scope)
        => DrugRouteService.VisibleRoutes(db, scope)
            .GroupBy(r => new { r.CategoryId, r.IsArchived })
            .Select(g => new CategoryCount(g.Key.CategoryId, g.Key.IsArchived, g.Count()));

    public async Task<string> AddAsync(string name, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        RequireKeeper(actor);
        var text = DrugRouteCategoryRules.RequireName(name);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var all = await LoadAsync(db, cancellationToken);
        RequireFree(all, text, null);
        var category = new DrugRouteCategory { Name = text, Sorting = all.Count };
        Number(all);
        db.DrugRouteCategories.Add(category);
        await db.SaveChangesAsync(cancellationToken);
        return category.Id;
    }

    public async Task RenameAsync(string id, string name, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        RequireKeeper(actor);
        var text = DrugRouteCategoryRules.RequireName(name);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var all = await LoadAsync(db, cancellationToken);
        var category = Find(all, id);
        RequireFree(all, text, id);
        category.Name = text;
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task MoveAsync(string id, int step, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        RequireKeeper(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var all = await LoadAsync(db, cancellationToken);
        var at = all.IndexOf(Find(all, id));
        var to = at + Math.Sign(step);
        if (to == at || to < 0 || to >= all.Count)
        {
            return;
        }
        (all[at], all[to]) = (all[to], all[at]);
        Number(all);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task RemoveAsync(string id, string? targetId, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        RequireKeeper(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var all = await LoadAsync(db, cancellationToken);
        var category = Find(all, id);
        var target = string.IsNullOrEmpty(targetId) ? null : Find(all, targetId);
        if (target == category)
        {
            throw new InvalidOperationException("Die Routen können nicht in der Kategorie bleiben, die du entfernst.");
        }

        var targetKey = target?.Id;
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        // trash included, and no change stamp: nobody worked on the routes
        var moved = await db.DrugRoutes.IgnoreQueryFilters().Where(r => r.CategoryId == id)
            .Select(r => r.Id).ToListAsync(cancellationToken);
        await db.DrugRoutes.IgnoreQueryFilters().Where(r => r.CategoryId == id)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.CategoryId, targetKey), cancellationToken);
        foreach (var routeId in moved)
        {
            db.AuditLogs.Add(ManualAudit.Row(nameof(DrugRoute), routeId, AuditAction.Modified, actor,
                ManualAudit.Change(nameof(DrugRoute.Category), category.Name, target?.Name)));
        }
        db.DrugRouteCategories.Remove(category);
        all.Remove(category);
        Number(all);
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
    }

    private static void RequireKeeper(ClaimsPrincipal actor)
    {
        Permission.RequireWriteAccess(actor);
        Permission.RequireLeadership(actor);
    }

    private static Task<List<DrugRouteCategory>> LoadAsync(AppDbContext db, CancellationToken cancellationToken)
        => db.DrugRouteCategories.OrderBy(c => c.Sorting).ThenBy(c => c.Name).ToListAsync(cancellationToken);

    private static DrugRouteCategory Find(List<DrugRouteCategory> all, string id)
        => all.FirstOrDefault(c => c.Id == id) ?? throw new InvalidOperationException("Diese Kategorie gibt es nicht mehr.");

    private static void RequireFree(List<DrugRouteCategory> all, string name, string? ownId)
    {
        if (all.Any(c => c.Id != ownId && string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException($"Die Kategorie „{name}“ gibt es schon.");
        }
    }

    // without gaps
    private static void Number(List<DrugRouteCategory> all)
    {
        for (var i = 0; i < all.Count; i++)
        {
            all[i].Sorting = i;
        }
    }
}
