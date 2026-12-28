using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.DrugRoutes;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Infrastructure.Audit;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Models.DrugRoutes;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Records;
using NOOSE_Website.Services.Lists;

namespace NOOSE_Website.Services;

/// <inheritdoc cref="IDrugRouteService" />
public class DrugRouteService(
    IDbContextFactory<AppDbContext> dbFactory, ICaseNumberService caseNumber, IPersonService personService,
    IThreatScoreService threat, INotificationService notifications, IDrugRoutePhotoStorageService photoStorage,
    ISapGrantService sapGrants) : IDrugRouteService
{
    public const int MaxPhotosPerRoute = 60;

    // one designation per active route; serialises the check-then-write
    private static readonly SemaphoreSlim DesignationGate = new(1, 1);

    private static string MentionScope(DrugRoute r) => MentionNotify.Scope(r.Description, r.Findings, r.Remarks);

    public async Task<List<DrugRoute>> GetListAsync(ViewerScope scope, ArchiveFilter filter = ArchiveFilter.Active,
        CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var routes = await VisibleRoutes(db, scope)
            .Apply(filter)
            .Include(r => r.Faction)
            .Include(r => r.Category)
            .Include(r => r.Stations)
            .Include(r => r.Photos)
            .AsSplitQuery()
            .OrderByDescending(r => r.ModifiedAt ?? r.CreatedAt)
            .ToListAsync(cancellationToken);
        // a faction the viewer may not open stays unnamed
        var factionIds = routes.Where(r => r.FactionId is not null).Select(r => r.FactionId!).Distinct().ToList();
        var visibleFactions = new HashSet<string>();
        foreach (var fid in factionIds)
        {
            if (await Visibility.IsRecordVisibleAsync(db, nameof(Faction), fid, scope, cancellationToken))
            {
                visibleFactions.Add(fid);
            }
        }
        foreach (var r in routes.Where(r => r.FactionId is not null && !visibleFactions.Contains(r.FactionId)))
        {
            r.Faction = null;
        }
        await PartnerTrimChildrenAsync(db, routes, scope, cancellationToken);
        return routes;
    }

    public async Task<ListPage<DrugRouteListRow>> GetPageAsync(DrugRouteListQuery query, ViewerScope scope,
        CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var blocked = await BlockedAsync(db, scope, cancellationToken);
        var ordered = ListQuery(db, query, scope, blocked);
        var total = await ordered.CountAsync(cancellationToken);
        var rows = await Project(db, ordered.Skip(query.Request.Skip).Take(ListRequest.Clamp(query.Request.PageSize)), scope, blocked)
            .ToListAsync(cancellationToken);
        return new ListPage<DrugRouteListRow>(await ToRowsAsync(db, rows, query, scope, cancellationToken), total);
    }

    public async Task<IReadOnlyList<DrugRouteListRow>> GetExportAsync(DrugRouteListQuery query, ViewerScope scope,
        CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var blocked = await BlockedAsync(db, scope, cancellationToken);
        var rows = await Project(db, ListQuery(db, query, scope, blocked), scope, blocked).ToListAsync(cancellationToken);
        return await ToRowsAsync(db, rows, query, scope, cancellationToken);
    }

    internal static async Task<PartnerContent> BlockedAsync(AppDbContext db, ViewerScope scope, CancellationToken cancellationToken)
        => scope.PartnerAgency is { } agency && (PartnerContentCatalog.ForChildType(nameof(DrugRouteStation)) != PartnerContent.None
            || PartnerContentCatalog.ForChildType(nameof(DrugRoutePhoto)) != PartnerContent.None)
            ? await PartnerVisibility.BlockedContentAsync(db, agency, cancellationToken)
            : PartnerContent.None;

    /// <summary>Visible, filtered, searched and ordered route query of one list request.</summary>
    public static IOrderedQueryable<DrugRoute> ListQuery(AppDbContext db, DrugRouteListQuery q, ViewerScope scope,
        PartnerContent blocked)
    {
        var partner = scope.IsPartner;
        var visibleFactions = db.Factions.OnlyVisible(db, scope);
        var stations = VisibleStations(db, scope, blocked);
        var map = new ListSortMap<DrugRoute>()
            .Add("bezeichnung", r => r.Designation)
            .Add("aktenzeichen", r => r.CaseNumber)
            .Add("substanz", r => r.Substance)
            // none yet stands last
            .Add("kategorie", r => r.Category == null ? int.MaxValue : r.Category.Sorting)
            .Add("kategoriename", r => r.Category!.Name)
            .Add("fraktion", r => partner ? null
                : visibleFactions.Where(f => f.Id == r.FactionId).Select(f => f.Name).FirstOrDefault())
            .Add("stationen", r => stations.Count(s => s.DrugRouteId == r.Id))
            .Add("einstufung", r => r.Classification)
            .Add("verschluss", r => r.SecrecyLevel)
            .Add("zuletzt", r => r.ModifiedAt ?? r.CreatedAt);

        var routes = VisibleRoutes(db, scope).Apply(q.Archive).AsNoTracking();
        if (q.Secrecy is { } secrecy)
        {
            routes = routes.Where(r => r.SecrecyLevel == secrecy);
        }
        if (q.Category is { } category)
        {
            routes = category == DrugRouteCategoryRules.NoneKey
                ? routes.Where(r => r.CategoryId == null)
                : routes.Where(r => r.CategoryId == category);
        }
        if (ListSearch.Pattern(q.Request.Search) is { } pattern)
        {
            routes = routes.Where(r => EF.Functions.Like(r.Designation, pattern, ListSearch.Escape)
                || EF.Functions.Like(r.CaseNumber, pattern, ListSearch.Escape)
                || (r.Substance != null && EF.Functions.Like(r.Substance, pattern, ListSearch.Escape))
                || (r.Category != null && EF.Functions.Like(r.Category.Name, pattern, ListSearch.Escape))
                || (!partner && visibleFactions.Any(f => f.Id == r.FactionId && EF.Functions.Like(f.Name, pattern, ListSearch.Escape))));
        }

        return (IOrderedQueryable<DrugRoute>)map.Apply(routes, q.Request.Sorts, r => r.Id, r => r.ModifiedAt ?? r.CreatedAt);
    }

    /// <summary>Row projection without long text columns.</summary>
    public static IQueryable<DrugRouteListRaw> Project(AppDbContext db, IQueryable<DrugRoute> routes, ViewerScope scope,
        PartnerContent blocked)
    {
        var partner = scope.IsPartner;
        var visibleFactions = db.Factions.OnlyVisible(db, scope);
        var stations = VisibleStations(db, scope, blocked);
        var photos = VisiblePhotos(db, scope, blocked);
        return routes.Select(r => new DrugRouteListRaw(r.Id, r.CaseNumber, r.Designation, r.Substance, r.FactionId,
            partner ? null : visibleFactions.Where(f => f.Id == r.FactionId).Select(f => f.Name).FirstOrDefault(),
            stations.Count(s => s.DrugRouteId == r.Id),
            photos.Where(p => p.DrugRouteId == r.Id && p.IsTitleImage).OrderBy(p => p.CreatedAt).ThenBy(p => p.Id)
                .Select(p => p.Id).FirstOrDefault(),
            r.Classification, r.SecrecyLevel, r.ModifiedAt ?? r.CreatedAt, r.IsArchived, r.Category!.Name));
    }

    /// <summary>Stations the viewer may count.</summary>
    internal static IQueryable<DrugRouteStation> VisibleStations(AppDbContext db, ViewerScope scope, PartnerContent blocked)
    {
        if (scope.PartnerAgency is not { } agency)
        {
            return db.DrugRouteStations;
        }
        if (PartnerContentCatalog.Blocks(blocked, nameof(DrugRouteStation)))
        {
            return db.DrugRouteStations.Where(_ => false);
        }
        var whole = PartnerVisibility.WholeSharedIds(db, agency, scope.MeId, nameof(DrugRoute));
        var rules = PartnerVisibility.WholeRuleScopes(db, agency, scope.MeId, nameof(DrugRoute));
        var shared = PartnerVisibility.SharedIds(db, agency, scope.MeId, nameof(DrugRouteStation));
        return db.DrugRouteStations.Where(s => rules.Any(x => x == PartnerRuleScope.All)
            || whole.Contains(s.DrugRouteId) || shared.Contains(s.Id));
    }

    /// <summary>Photos the viewer may see.</summary>
    internal static IQueryable<DrugRoutePhoto> VisiblePhotos(AppDbContext db, ViewerScope scope, PartnerContent blocked)
    {
        if (scope.PartnerAgency is not { } agency)
        {
            return db.DrugRoutePhotos;
        }
        if (PartnerContentCatalog.Blocks(blocked, nameof(DrugRoutePhoto)))
        {
            return db.DrugRoutePhotos.Where(_ => false);
        }
        var whole = PartnerVisibility.WholeSharedIds(db, agency, scope.MeId, nameof(DrugRoute));
        var rules = PartnerVisibility.WholeRuleScopes(db, agency, scope.MeId, nameof(DrugRoute));
        var shared = PartnerVisibility.SharedIds(db, agency, scope.MeId, nameof(DrugRoutePhoto));
        return db.DrugRoutePhotos.Where(p => rules.Any(x => x == PartnerRuleScope.All)
            || whole.Contains(p.DrugRouteId) || shared.Contains(p.Id));
    }

    private static async Task<List<DrugRouteListRow>> ToRowsAsync(AppDbContext db, List<DrugRouteListRaw> rows,
        DrugRouteListQuery query, ViewerScope scope, CancellationToken cancellationToken)
    {
        if (rows.Count == 0)
        {
            return [];
        }
        // whole-list headings
        var substances = await VisibleRoutes(db, scope).Apply(query.Archive).Select(r => r.Substance).ToListAsync(cancellationToken);
        var group = DrugRouteRules.SubstanceGroups(substances);
        return rows.Select(r => new DrugRouteListRow(r.Id, r.CaseNumber, r.Designation, r.Substance, group(r.Substance),
            r.FactionId, r.FactionName, r.StationCount, r.TitleImagePhotoId, r.Classification, r.SecrecyLevel,
            r.Reference, r.IsArchived, r.Category)).ToList();
    }

    public sealed record DrugRouteListRaw(string Id, string CaseNumber, string Designation, string? Substance,
        string? FactionId, string? FactionName, int StationCount, string? TitleImagePhotoId, Classification Classification,
        DocumentClassification SecrecyLevel, DateTime Reference, bool IsArchived, string? Category);

    public async Task<DrugRoute?> GetDetailAsync(string id, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var route = await db.DrugRoutes
            .Include(r => r.Photos)
            .Include(r => r.Faction)
            .Include(r => r.Category)
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (route is null || !await Visibility.IsRecordVisibleAsync(db, nameof(DrugRoute), id, scope, cancellationToken))
        {
            return null;
        }
        // a faction the viewer may not open stays unnamed
        if (route.FactionId is { } fid && !await Visibility.IsRecordVisibleAsync(db, nameof(Faction), fid, scope, cancellationToken))
        {
            route.Faction = null;
        }
        await PartnerTrimChildrenAsync(db, [route], scope, cancellationToken);
        return route;
    }

    public async Task<DrugRoute?> GetHeadAsync(string id, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await Visibility.IsRecordVisibleAsync(db, nameof(DrugRoute), id, scope, cancellationToken))
        {
            return null;
        }
        var route = await HeadProjection(db.DrugRoutes.Where(r => r.Id == id)).FirstOrDefaultAsync(cancellationToken);
        if (route is null)
        {
            return null;
        }
        // hidden faction unnamed
        if (route.FactionId is { } fid && !await Visibility.IsRecordVisibleAsync(db, nameof(Faction), fid, scope, cancellationToken))
        {
            route.Faction = null;
        }
        await PartnerTrimChildrenAsync(db, [route], scope, cancellationToken);
        return route;
    }

    /// <summary>Head columns, faction name and photos of a drug route; no long text.</summary>
    public static IQueryable<DrugRoute> HeadProjection(IQueryable<DrugRoute> routes) => routes.AsNoTracking()
        .Select(r => new DrugRoute
        {
            Id = r.Id,
            CaseNumber = r.CaseNumber,
            Designation = r.Designation,
            Substance = r.Substance,
            FactionId = r.FactionId,
            Faction = r.Faction == null ? null : new Faction { Id = r.Faction.Id, Name = r.Faction.Name },
            CategoryId = r.CategoryId,
            Category = r.Category == null ? null : new DrugRouteCategory { Id = r.Category.Id, Name = r.Category.Name },
            Classification = r.Classification,
            SecrecyLevel = r.SecrecyLevel,
            AgingDisabled = r.AgingDisabled,
            CreatedAt = r.CreatedAt,
            CreatedById = r.CreatedById,
            ModifiedAt = r.ModifiedAt,
            ModifiedById = r.ModifiedById,
            IsDeleted = r.IsDeleted,
            DeletedAt = r.DeletedAt,
            DeletedById = r.DeletedById,
            IsArchived = r.IsArchived,
            ArchivedAt = r.ArchivedAt,
            ArchivedById = r.ArchivedById,
            ArchiveReason = r.ArchiveReason,
            Photos = r.Photos.Select(p => new DrugRoutePhoto
            {
                Id = p.Id, DrugRouteId = p.DrugRouteId, StationId = p.StationId, Caption = p.Caption,
                FileNameSaved = p.FileNameSaved, OriginalName = p.OriginalName, ContentType = p.ContentType,
                SizeBytes = p.SizeBytes, IsTitleImage = p.IsTitleImage, CreatedAt = p.CreatedAt, CreatedById = p.CreatedById,
                ModifiedAt = p.ModifiedAt, ModifiedById = p.ModifiedById, IsDeleted = p.IsDeleted, DeletedAt = p.DeletedAt,
                DeletedById = p.DeletedById,
            }).ToList(),
        }).AsSplitQuery();

    public async Task<DrugRouteBody?> GetBodyAsync(string id, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await Visibility.IsRecordVisibleAsync(db, nameof(DrugRoute), id, scope, cancellationToken))
        {
            return null;
        }
        return await BodyProjection(db.DrugRoutes.Where(r => r.Id == id)).FirstOrDefaultAsync(cancellationToken);
    }

    /// <summary>Description, findings and remarks of a drug route.</summary>
    public static IQueryable<DrugRouteBody> BodyProjection(IQueryable<DrugRoute> routes) => routes.AsNoTracking()
        .Select(r => new DrugRouteBody(r.Description, r.Findings, r.Remarks));

    public async Task<List<DrugRoute>> GetTrashAsync(ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.DrugRoutes.IgnoreQueryFilters()
            .Where(r => r.IsDeleted)
            .OnlyVisible(db, scope)
            .OrderByDescending(r => r.DeletedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<DrugRoute>> SearchAsync(string? searchText, ViewerScope scope, int max = 20, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var query = db.DrugRoutes.OnlyActive().OnlyVisible(db, scope);
        var s = searchText?.Trim();
        if (!string.IsNullOrEmpty(s))
        {
            query = query.Where(r => r.Designation.Contains(s) || r.CaseNumber.Contains(s));
        }
        return await query.OrderBy(r => r.Designation).Take(max).ToListAsync(cancellationToken);
    }

    public async Task<List<DrugRoute>> GetForFactionAsync(string factionId, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var routes = await VisibleRoutes(db, scope)
            .Where(r => r.FactionId == factionId)
            .Include(r => r.Category)
            .Include(r => r.Stations)
            .OrderBy(r => r.IsArchived)
            .ThenBy(r => r.Designation)
            .ToListAsync(cancellationToken);
        await PartnerTrimChildrenAsync(db, routes, scope, cancellationToken);
        return routes;
    }

    public async Task<List<DrugRoute>> GetForPersonAsync(string personId, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var ids = db.DrugRoutePeople.Where(p => p.PersonId == personId).Select(p => p.DrugRouteId);
        return await VisibleRoutes(db, scope)
            .Where(r => ids.Contains(r.Id))
            .Include(r => r.Category)
            .OrderBy(r => r.IsArchived)
            .ThenBy(r => r.Designation)
            .ToListAsync(cancellationToken);
    }

    public async Task<DrugRoute> CreateAsync(DrugRouteInput input, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);
        ClassificationHelper.CheckRankGate(input.Classification, actor);
        Permission.RequireMayAssignClassification(actor, input.SecrecyLevel);
        var designation = RequireDesignation(input.Designation);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var factionId = await RequireVisibleFactionAsync(db, input.FactionId, actor, cancellationToken);
        var category = await RequireCategoryAsync(db, input.CategoryId, cancellationToken);

        DrugRoute route;
        await DesignationGate.WaitAsync(cancellationToken);
        try
        {
            await RequireFreeDesignationAsync(db, designation, null, actor, cancellationToken);
            await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
            route = new DrugRoute
            {
                CaseNumber = await caseNumber.NextAsync(db, "DR", cancellationToken),
                Designation = designation,
                Substance = input.Substance.TrimToNull(),
                Description = input.Description.TrimToNull(),
                Findings = input.Findings.TrimToNull(),
                Remarks = input.Remarks.TrimToNull(),
                FactionId = factionId,
                CategoryId = category?.Id,
                Classification = input.Classification,
                SecrecyLevel = input.SecrecyLevel
                ?? await DefaultClearance.ForNewAsync(db, nameof(DrugRoute), actor, cancellationToken: cancellationToken),
            };
            if (input.Classification != Classification.Unknown)
            {
                db.ClassificationHistory.Add(ClassificationHelper.Entry(nameof(DrugRoute), route.Id, input.Classification, input.ClassificationJustification, actor));
            }
            db.DrugRoutes.Add(route);
            if (factionId is not null)
            {
                await NoteFactionChangeAsync(db, route, null, factionId, actor, cancellationToken);
            }
            await sapGrants.SetInSaveAsync(db, nameof(DrugRoute), route.Id, route.SecrecyLevel, input.SapAgentIds, actor, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
        }
        finally
        {
            DesignationGate.Release();
        }

        await FactionsTouchedAsync(db, [factionId], cancellationToken);
        await MentionNotify.DeltaAsync(notifications, null, MentionScope(route), "einer Routenakte",
            nameof(DrugRoute), route.Id, actor, cancellationToken);
        return route;
    }

    public async Task RefreshAsync(string id, DrugRouteInput input, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await ApplyAsync(db, await LoadWritableAsync(db, id, actor, cancellationToken), input, actor, cancellationToken);
    }

    public async Task<FieldPatchResult<DrugRouteField>> RefreshAsync(string id, DrugRouteInput input, DrugRouteInput loaded, ClaimsPrincipal actor,
        CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);

        var patches = FieldPatches.Diff(DrugRouteFieldFormat.All, f => DrugRouteFieldFormat.Of(f, loaded), f => DrugRouteFieldFormat.Of(f, input));
        // untouched list stays
        var sapAgentIds = FieldPatches.ChangedSapList(input.SapAgentIds, loaded.SapAgentIds);
        FieldPatches.CarryLevel(patches, DrugRouteField.SecrecyLevel, DrugRouteFieldFormat.Of(DrugRouteField.SecrecyLevel, input), sapAgentIds);
        return patches.Count == 0
            ? FieldPatchResult<DrugRouteField>.Ok
            : await ApplyChangesAsync(id, patches, input.SecrecyReason, sapAgentIds, actor, cancellationToken);
    }

    public Task<FieldPatchResult<DrugRouteField>> PatchFieldAsync(string id, FieldPatch<DrugRouteField> patch, string? secrecyReason,
        ClaimsPrincipal actor, IReadOnlyList<string>? sapAgentIds = null, CancellationToken cancellationToken = default)
        => ApplyChangesAsync(id, [patch], secrecyReason, sapAgentIds, actor, cancellationToken);

    // all or nothing
    private async Task<FieldPatchResult<DrugRouteField>> ApplyChangesAsync(string id, IReadOnlyList<FieldPatch<DrugRouteField>> patches,
        string? secrecyReason, IReadOnlyList<string>? sapAgentIds, ClaimsPrincipal actor, CancellationToken cancellationToken)
    {
        Permission.RequireWriteAccess(actor);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var route = await LoadWritableAsync(db, id, actor, cancellationToken);
        var input = DrugRouteInput.From(route);
        var conflicts = FieldPatches.Conflicts(patches, f => DrugRouteFieldFormat.Of(f, input));
        if (conflicts.Count > 0)
        {
            return new FieldPatchResult<DrugRouteField>(conflicts);
        }
        FieldPatches.RequireLengths(patches, DrugRouteFieldFormat.MaxLength, DrugRouteFieldDisplay.Label);
        foreach (var patch in patches)
        {
            DrugRouteFieldFormat.Set(input, patch.Field, patch.Value);
        }
        input.SecrecyReason = secrecyReason;
        input.SapAgentIds = sapAgentIds;
        await ApplyAsync(db, route, input, actor, cancellationToken);
        return FieldPatchResult<DrugRouteField>.Ok;
    }

    private static async Task<DrugRouteCategory?> RequireCategoryAsync(AppDbContext db, string? id, CancellationToken cancellationToken)
        => string.IsNullOrWhiteSpace(id)
            ? null
            : await db.DrugRouteCategories.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
              ?? throw new InvalidOperationException("Diese Kategorie gibt es nicht mehr.");

    private static async Task<DrugRoute> LoadWritableAsync(AppDbContext db, string id, ClaimsPrincipal actor, CancellationToken cancellationToken)
    {
        var route = await db.DrugRoutes.FirstOrDefaultAsync(r => r.Id == id, cancellationToken)
            ?? throw new InvalidOperationException($"Route '{id}' nicht gefunden.");

        await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(DrugRoute), route.Id, route.SecrecyLevel, cancellationToken);
        return route;
    }

    private async Task ApplyAsync(AppDbContext db, DrugRoute route, DrugRouteInput input, ClaimsPrincipal actor, CancellationToken cancellationToken)
    {
        var designation = RequireDesignation(input.Designation);
        var id = route.Id;
        var level = input.SecrecyLevel ?? route.SecrecyLevel;
        Permission.RequireMayAssignClassification(actor, route.SecrecyLevel, level);

        // an unchanged faction may stay even if the actor cannot open it
        var factionId = input.FactionId == route.FactionId
            ? route.FactionId
            : await RequireVisibleFactionAsync(db, input.FactionId, actor, cancellationToken);
        var oldFactionId = route.FactionId;
        var oldMentions = MentionScope(route);
        var categoryId = input.CategoryId.TrimToNull();
        if (categoryId != route.CategoryId)
        {
            var category = await RequireCategoryAsync(db, categoryId, cancellationToken);
            var before = await db.DrugRouteCategories.Where(c => c.Id == route.CategoryId).Select(c => c.Name)
                .FirstOrDefaultAsync(cancellationToken);
            route.CategoryId = categoryId;
            // the interceptor knows the id only
            db.AuditLogs.Add(ManualAudit.Row(nameof(DrugRoute), id, AuditAction.Modified, actor,
                ManualAudit.Change(nameof(DrugRoute.Category), before, category?.Name)));
        }

        await DesignationGate.WaitAsync(cancellationToken);
        try
        {
            if (DrugRouteRules.Key(designation) != DrugRouteRules.Key(route.Designation) && !route.IsArchived)
            {
                await RequireFreeDesignationAsync(db, designation, id, actor, cancellationToken);
            }
            route.Designation = designation;
            route.Substance = input.Substance.TrimToNull();
            route.Description = input.Description.TrimToNull();
            route.Findings = input.Findings.TrimToNull();
            route.Remarks = input.Remarks.TrimToNull();
            CriticalChange.NoteSecrecy(db, nameof(DrugRoute), id, route.SecrecyLevel, level, input.SecrecyReason, actor);
            route.SecrecyLevel = level;
            if (factionId != oldFactionId)
            {
                route.FactionId = factionId;
                await NoteFactionChangeAsync(db, route, oldFactionId, factionId, actor, cancellationToken);
            }
            await sapGrants.SetInSaveAsync(db, nameof(DrugRoute), id, level, input.SapAgentIds, actor, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
        }
        finally
        {
            DesignationGate.Release();
        }

        if (factionId != oldFactionId)
        {
            await FactionsTouchedAsync(db, [oldFactionId, factionId], cancellationToken);
        }
        await MentionNotify.DeltaAsync(notifications, oldMentions, MentionScope(route), "einer Routenakte",
            nameof(DrugRoute), id, actor, cancellationToken);
    }

    public async Task DeleteAsync(string id, string reason, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);
        Permission.RequireLeadership(actor);
        var note = CriticalChange.RequireDeletionReason(reason);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var route = await db.DrugRoutes.FirstOrDefaultAsync(r => r.Id == id, cancellationToken)
            ?? throw new InvalidOperationException($"Route '{id}' nicht gefunden.");
        await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(DrugRoute), route.Id, route.SecrecyLevel, cancellationToken);
        db.DrugRoutes.Remove(route);
        CriticalChange.NoteDeletion(db, nameof(DrugRoute), id, note, actor);
        await db.SaveChangesAsync(cancellationToken);
        await FactionsTouchedAsync(db, [route.FactionId], cancellationToken);
    }

    public async Task RestoreAsync(string id, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);
        Permission.RequireLeadership(actor);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var route = await db.DrugRoutes.IgnoreQueryFilters()
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken)
            ?? throw new InvalidOperationException($"Route '{id}' nicht gefunden.");
        await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(DrugRoute), route.Id, route.SecrecyLevel, cancellationToken);

        await DesignationGate.WaitAsync(cancellationToken);
        try
        {
            if (!route.IsArchived)
            {
                await RequireFreeDesignationAsync(db, route.Designation, id, actor, cancellationToken);
            }
            route.IsDeleted = false;
            route.DeletedAt = null;
            route.DeletedById = null;
            await db.SaveChangesAsync(cancellationToken);
        }
        finally
        {
            DesignationGate.Release();
        }
        await FactionsTouchedAsync(db, [route.FactionId], cancellationToken);
    }

    public Task ArchiveAsync(string id, string? reason, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
        => SetArchivedAsync(id, true, reason, actor, cancellationToken);

    public Task UnarchiveAsync(string id, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
        => SetArchivedAsync(id, false, null, actor, cancellationToken);

    private async Task SetArchivedAsync(string id, bool archived, string? reason, ClaimsPrincipal actor, CancellationToken cancellationToken)
    {
        Permission.RequireWriteAccess(actor);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await Visibility.IsRecordVisibleAsync(db, nameof(DrugRoute), id, ViewerScope.From(actor), cancellationToken))
        {
            throw new UnauthorizedAccessException("Diese Akte ist für dich nicht zugänglich.");
        }
        string? factionId;
        await DesignationGate.WaitAsync(cancellationToken);
        try
        {
            var route = await db.DrugRoutes.AsNoTracking().FirstOrDefaultAsync(r => r.Id == id, cancellationToken)
                ?? throw new InvalidOperationException($"Route '{id}' nicht gefunden.");
            factionId = route.FactionId;
            if (!archived && route.IsArchived)
            {
                await RequireFreeDesignationAsync(db, route.Designation, id, actor, cancellationToken);
            }
            if (!await RecordArchive.SetArchivedAsync<DrugRoute>(db, id, archived, reason, actor, cancellationToken))
            {
                return;
            }
        }
        finally
        {
            DesignationGate.Release();
        }
        // ExecuteUpdate bypasses the audit interceptor, so the row is written by hand
        var note = archived && !string.IsNullOrWhiteSpace(reason)
            ? ManualAudit.Change("Archivgrund", null, reason.Trim())
            : null;
        db.AuditLogs.Add(ManualAudit.Row(nameof(DrugRoute), id,
            archived ? AuditAction.Archived : AuditAction.Unarchived, actor, note));
        await db.SaveChangesAsync(cancellationToken);
        await FactionsTouchedAsync(db, [factionId], cancellationToken);
    }

    public async Task ClassificationSetAsync(string id, Classification @new, string? justification, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);
        ClassificationHelper.CheckRankGate(@new, actor);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var route = await db.DrugRoutes.FirstOrDefaultAsync(r => r.Id == id, cancellationToken)
            ?? throw new InvalidOperationException($"Route '{id}' nicht gefunden.");
        await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(DrugRoute), route.Id, route.SecrecyLevel, cancellationToken);

        CriticalChange.NoteDowngrade(db, nameof(DrugRoute), id, route.Classification, @new, justification, actor);
        route.Classification = @new;
        db.ClassificationHistory.Add(ClassificationHelper.Entry(nameof(DrugRoute), id, @new, justification, actor));
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<List<ClassificationHistory>> GetClassificationHistoryAsync(string id, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await ClassificationHelper.HistoryAsync(db, nameof(DrugRoute), id, scope, cancellationToken);
    }

    public async Task<List<DrugRouteStation>> GetStationsAsync(string routeId, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await Visibility.IsRecordVisibleAsync(db, nameof(DrugRoute), routeId, scope, cancellationToken))
        {
            return [];
        }
        var stations = await db.DrugRouteStations
            .Where(s => s.DrugRouteId == routeId)
            .OrderBy(s => s.SortOrder).ThenBy(s => s.CreatedAt)
            .ToListAsync(cancellationToken);
        return await PartnerFilterAsync(db, stations, s => s.Id, nameof(DrugRouteStation), routeId, scope, cancellationToken);
    }

    /// <summary>Internal viewers get everything; partners only children of a released route that are covered by the release.</summary>
    private static async Task<List<T>> PartnerFilterAsync<T>(AppDbContext db, List<T> rows, Func<T, string> id, string childType,
        string routeId, ViewerScope scope, CancellationToken cancellationToken)
    {
        if (scope.PartnerAgency is not { } agency || rows.Count == 0)
        {
            return rows;
        }
        var visible = await PartnerVisibility.VisibleChildIdsAsync(db, childType,
            rows.Select(r => (nameof(DrugRoute), routeId, id(r))).ToList(), agency, scope.MeId, cancellationToken);
        return rows.Where(r => visible.Contains(id(r))).ToList();
    }

    /// <summary>Loaded stations and photos of a partner's routes shrink to the released ones, so counts and title images don't leak.</summary>
    private static async Task PartnerTrimChildrenAsync(AppDbContext db, IReadOnlyList<DrugRoute> routes, ViewerScope scope, CancellationToken cancellationToken)
    {
        if (scope.PartnerAgency is not { } agency || routes.Count == 0)
        {
            return;
        }
        var stations = routes.SelectMany(r => r.Stations.Select(s => (nameof(DrugRoute), r.Id, s.Id))).ToList();
        var photos = routes.SelectMany(r => r.Photos.Select(f => (nameof(DrugRoute), r.Id, f.Id))).ToList();
        var visibleStations = await PartnerVisibility.VisibleChildIdsAsync(db, nameof(DrugRouteStation), stations, agency, scope.MeId, cancellationToken);
        var visiblePhotos = await PartnerVisibility.VisibleChildIdsAsync(db, nameof(DrugRoutePhoto), photos, agency, scope.MeId, cancellationToken);
        foreach (var r in routes)
        {
            r.Stations = r.Stations.Where(s => visibleStations.Contains(s.Id)).ToList();
            r.Photos = r.Photos.Where(f => visiblePhotos.Contains(f.Id)).ToList();
        }
    }

    public async Task<DrugRouteStation> StationAddAsync(string routeId, DrugRouteStationInput input, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await RequireWritableRouteAsync(db, routeId, actor, cancellationToken);
        var next = (await db.DrugRouteStations.Where(s => s.DrugRouteId == routeId)
            .MaxAsync(s => (int?)s.SortOrder, cancellationToken) ?? 0) + 1;
        var station = new DrugRouteStation
        {
            DrugRouteId = routeId,
            SortOrder = next,
            Kind = input.Kind,
            Location = RequireLocation(input.Location),
            Description = input.Description.TrimToNull(),
        };
        db.DrugRouteStations.Add(station);
        await db.SaveChangesAsync(cancellationToken);
        return station;
    }

    public async Task StationChangeAsync(string stationId, DrugRouteStationInput input, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var station = await db.DrugRouteStations.FirstOrDefaultAsync(s => s.Id == stationId, cancellationToken)
            ?? throw new InvalidOperationException("Station nicht gefunden.");
        await RequireWritableRouteAsync(db, station.DrugRouteId, actor, cancellationToken);
        station.Kind = input.Kind;
        station.Location = RequireLocation(input.Location);
        station.Description = input.Description.TrimToNull();
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task StationRemoveAsync(string stationId, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var station = await db.DrugRouteStations.FirstOrDefaultAsync(s => s.Id == stationId, cancellationToken);
        if (station is null)
        {
            return;
        }
        await RequireWritableRouteAsync(db, station.DrugRouteId, actor, cancellationToken);
        // evidence outlives the station: its pictures fall back to the gallery
        foreach (var photo in await db.DrugRoutePhotos.Where(f => f.StationId == stationId).ToListAsync(cancellationToken))
        {
            photo.StationId = null;
        }
        db.DrugRouteStations.Remove(station);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task StationMoveAsync(string stationId, int direction, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var station = await db.DrugRouteStations.FirstOrDefaultAsync(s => s.Id == stationId, cancellationToken)
            ?? throw new InvalidOperationException("Station nicht gefunden.");
        await RequireWritableRouteAsync(db, station.DrugRouteId, actor, cancellationToken);
        var all = await db.DrugRouteStations.Where(s => s.DrugRouteId == station.DrugRouteId)
            .OrderBy(s => s.SortOrder).ThenBy(s => s.CreatedAt)
            .ToListAsync(cancellationToken);
        var index = all.FindIndex(s => s.Id == stationId);
        var target = index + Math.Sign(direction);
        if (target < 0 || target >= all.Count || target == index)
        {
            return;
        }
        (all[index], all[target]) = (all[target], all[index]);
        // renumber so gaps and ties from older rows disappear
        for (var i = 0; i < all.Count; i++)
        {
            if (all[i].SortOrder != i + 1)
            {
                all[i].SortOrder = i + 1;
            }
        }
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<List<DrugRouteSightingRow>> GetSightingsAsync(string routeId, DateTime sinceUtc, ViewerScope scope,
        CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (scope.IsPartner || !await Visibility.IsRecordVisibleAsync(db, nameof(DrugRoute), routeId, scope, cancellationToken))
        {
            return [];
        }
        var sightings = await db.DrugRouteSightings.AsNoTracking()
            .Where(s => s.DrugRouteId == routeId && s.SeenAt >= sinceUtc)
            .OrderByDescending(s => s.SeenAt).ThenByDescending(s => s.CreatedAt)
            .ToListAsync(cancellationToken);
        if (sightings.Count == 0)
        {
            return [];
        }
        var stations = await db.DrugRouteStations.IgnoreQueryFilters().AsNoTracking()
            .Where(s => s.DrugRouteId == routeId)
            .ToDictionaryAsync(s => s.Id, s => DrugRouteRules.StationLabel(s.Location, s.IsDeleted), cancellationToken);
        var authorIds = sightings.Where(s => s.CreatedById is not null).Select(s => s.CreatedById!).Distinct().ToList();
        var names = await db.Users.AsNoTracking().Where(u => authorIds.Contains(u.Id))
            .Select(u => new { u.Id, u.Codename })
            .ToDictionaryAsync(u => u.Id, u => u.Codename, cancellationToken);
        return sightings.Select(s => new DrugRouteSightingRow(s.Id, s.SeenAt, s.PersonCount, s.StationId,
            s.StationId is { } sid && stations.TryGetValue(sid, out var label) ? label : DrugRouteRules.WholeRoute,
            s.Note, s.CreatedById, s.CreatedById is { } aid ? names.GetValueOrDefault(aid) : null)).ToList();
    }

    public async Task<DrugRouteSighting> SightingAddAsync(string routeId, DrugRouteSightingInput input, ClaimsPrincipal actor,
        CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);
        var note = RequireSighting(input);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await RequireWritableRouteAsync(db, routeId, actor, cancellationToken);
        var stationId = await RequireStationAsync(db, routeId, input.StationId, cancellationToken);
        var sighting = new DrugRouteSighting
        {
            DrugRouteId = routeId,
            StationId = stationId,
            SeenAt = input.SeenAt,
            PersonCount = input.PersonCount,
            Note = note,
            CreatedAt = DateTime.UtcNow,
            CreatedById = actor.GetAgentId(),
        };
        db.DrugRouteSightings.Add(sighting);
        await db.SaveChangesAsync(cancellationToken);
        return sighting;
    }

    public async Task SightingChangeAsync(string sightingId, DrugRouteSightingInput input, ClaimsPrincipal actor,
        CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);
        var note = RequireSighting(input);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var sighting = await db.DrugRouteSightings.FirstOrDefaultAsync(s => s.Id == sightingId, cancellationToken)
            ?? throw new InvalidOperationException("Sichtung nicht gefunden.");
        await RequireWritableRouteAsync(db, sighting.DrugRouteId, actor, cancellationToken);
        RequireOwnSighting(sighting, actor);
        var stationId = input.StationId.TrimToNull();
        // removed station stays
        if (stationId != sighting.StationId)
        {
            sighting.StationId = await RequireStationAsync(db, sighting.DrugRouteId, stationId, cancellationToken);
        }
        sighting.SeenAt = input.SeenAt;
        sighting.PersonCount = input.PersonCount;
        sighting.Note = note;
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task SightingRemoveAsync(string sightingId, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var sighting = await db.DrugRouteSightings.FirstOrDefaultAsync(s => s.Id == sightingId, cancellationToken);
        if (sighting is null)
        {
            return;
        }
        await RequireWritableRouteAsync(db, sighting.DrugRouteId, actor, cancellationToken);
        RequireOwnSighting(sighting, actor);
        db.DrugRouteSightings.Remove(sighting);
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Checks count, time and note; returns the trimmed note.</summary>
    private static string? RequireSighting(DrugRouteSightingInput input)
    {
        if (input.PersonCount is < 0 or > DrugRouteRules.MaxSighted)
        {
            throw new InvalidOperationException($"Die Personenzahl liegt zwischen 0 und {DrugRouteRules.MaxSighted}.");
        }
        // tolerate clock drift
        if (input.SeenAt > DateTime.UtcNow.AddMinutes(5))
        {
            throw new InvalidOperationException("Der Zeitpunkt darf nicht in der Zukunft liegen.");
        }
        var note = input.Note.TrimToNull();
        return note is not { Length: > DrugRouteRules.MaxSightingNote }
            ? note
            : throw new InvalidOperationException($"Die Notiz hat höchstens {DrugRouteRules.MaxSightingNote} Zeichen.");
    }

    private static void RequireOwnSighting(DrugRouteSighting sighting, ClaimsPrincipal actor)
    {
        if (!DrugRouteRules.MayChangeSighting(sighting.CreatedById, actor))
        {
            throw new UnauthorizedAccessException("Eine Sichtung ändert nur, wer sie eingetragen hat, oder die Führung.");
        }
    }

    /// <summary>Null stays null; a station must belong to the route.</summary>
    private static async Task<string?> RequireStationAsync(AppDbContext db, string routeId, string? stationId, CancellationToken cancellationToken)
    {
        if (stationId.TrimToNull() is not { } id)
        {
            return null;
        }
        return await db.DrugRouteStations.AnyAsync(s => s.Id == id && s.DrugRouteId == routeId, cancellationToken)
            ? id
            : throw new InvalidOperationException("Die Station gehört nicht zu dieser Route.");
    }

    public async Task<List<DrugRoutePerson>> GetPeopleAsync(string routeId, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await Visibility.IsRecordVisibleAsync(db, nameof(DrugRoute), routeId, scope, cancellationToken))
        {
            return [];
        }
        var people = await db.DrugRoutePeople
            .Where(p => p.DrugRouteId == routeId)
            .Include(p => p.Person)
            .ToListAsync(cancellationToken);
        var seen = await RecordVisibility.VisibleLoadedIdsAsync(db, nameof(Person),
            people.Where(p => p.Person is not null).Select(p => (p.PersonId, p.Person!.SecrecyLevel)),
            scope.Clearance, cancellationToken);
        var visible = people
            .Where(p => p.Person is not null && seen.Contains(p.PersonId))
            .ToList();
        if (scope.PartnerAgency is { } agency)
        {
            var released = await PartnerVisibility.ReleasedParentIdsAsync(db, nameof(Person),
                visible.Select(p => p.PersonId).Distinct().ToList(), agency, scope.MeId, cancellationToken);
            visible = visible.Where(p => released.Contains(p.PersonId)).ToList();
        }
        return visible.OrderBy(p => p.Person!.Name).ToList();
    }

    public async Task PersonAddAsync(string routeId, DrugRoutePersonInput input, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await RequireWritableRouteAsync(db, routeId, actor, cancellationToken);
        var personId = await MemberHelper.PersonIdDetermineAsync(db, personService, input.PersonId, input.NewPersonName, actor, cancellationToken);
        if (await db.DrugRoutePeople.AnyAsync(p => p.DrugRouteId == routeId && p.PersonId == personId, cancellationToken))
        {
            throw new InvalidOperationException("Diese Person ist bereits bei der Route eingetragen.");
        }
        db.DrugRoutePeople.Add(new DrugRoutePerson
        {
            DrugRouteId = routeId,
            PersonId = personId,
            Role = input.Role.TrimToNull(),
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task PersonChangeAsync(string entryId, string? role, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var entry = await db.DrugRoutePeople.FirstOrDefaultAsync(p => p.Id == entryId, cancellationToken)
            ?? throw new InvalidOperationException("Eintrag nicht gefunden.");
        await RequireWritableRouteAsync(db, entry.DrugRouteId, actor, cancellationToken);
        entry.Role = role.TrimToNull();
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task PersonRemoveAsync(string entryId, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var entry = await db.DrugRoutePeople.FirstOrDefaultAsync(p => p.Id == entryId, cancellationToken);
        if (entry is null)
        {
            return;
        }
        await RequireWritableRouteAsync(db, entry.DrugRouteId, actor, cancellationToken);
        db.DrugRoutePeople.Remove(entry);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<List<AuditLog>> GetHistoryAsync(string routeId, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await Visibility.IsRecordVisibleAsync(db, nameof(DrugRoute), routeId, scope, cancellationToken))
        {
            return new();
        }
        var stationIds = await db.DrugRouteStations.IgnoreQueryFilters()
            .Where(s => s.DrugRouteId == routeId).Select(s => s.Id).ToListAsync(cancellationToken);
        var personIds = await db.DrugRoutePeople.IgnoreQueryFilters()
            .Where(p => p.DrugRouteId == routeId).Select(p => p.Id).ToListAsync(cancellationToken);
        var sightingIds = await db.DrugRouteSightings.IgnoreQueryFilters()
            .Where(s => s.DrugRouteId == routeId).Select(s => s.Id).ToListAsync(cancellationToken);
        var relationIds = await db.Links
            .IgnoreQueryFilters()
            .Where(v => !v.Automatic
                && ((v.SourceType == nameof(DrugRoute) && v.SourceId == routeId)
                 || (v.TargetType == nameof(DrugRoute) && v.TargetId == routeId)))
            .Select(v => v.Id)
            .ToListAsync(cancellationToken);

        var ids = new HashSet<string>(stationIds) { routeId };
        ids.UnionWith(personIds);
        ids.UnionWith(sightingIds);
        ids.UnionWith(relationIds);
        var types = new[] { nameof(DrugRoute), nameof(DrugRouteStation), nameof(DrugRouteSighting), nameof(DrugRoutePerson), nameof(Link), nameof(SapGrant) };

        // links may leak
        var hidden = await LogVisibility.HiddenAsync(db, scope, cancellationToken);
        return await db.AuditLogs.OnlyReadableHistory(db, hidden)
            .Where(a => types.Contains(a.EntityType) && ids.Contains(a.EntityId))
            .OrderByDescending(a => a.Timestamp)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<DrugRoutePhoto>> GetPhotosAsync(string routeId, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var photos = await db.DrugRoutePhotos
            .Where(f => f.DrugRouteId == routeId)
            .OrderByDescending(f => f.IsTitleImage)
            .ThenBy(f => f.CreatedAt)
            .ToListAsync(cancellationToken);
        return await PartnerFilterAsync(db, photos, f => f.Id, nameof(DrugRoutePhoto), routeId, scope, cancellationToken);
    }

    public async Task<DrugRoutePhoto?> GetPhotoWithRouteAsync(string photoId, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var photo = await db.DrugRoutePhotos.Include(f => f.DrugRoute).FirstOrDefaultAsync(f => f.Id == photoId, cancellationToken);
        if (photo?.DrugRoute is null)
        {
            return null;
        }
        if (scope.PartnerAgency is { } agency)
        {
            return await PartnerVisibility.IsChildVisibleToPartnerAsync(db, nameof(DrugRoute), photo.DrugRouteId,
                nameof(DrugRoutePhoto), photoId, agency, scope.MeId, cancellationToken)
                ? photo
                : null;
        }
        return await RecordVisibility.CanSeeLoadedAsync(db, nameof(DrugRoute), photo.DrugRouteId, photo.DrugRoute.SecrecyLevel,
            scope.Clearance, cancellationToken) ? photo : null;
    }

    public async Task<DrugRoutePhoto> PhotoAddAsync(string routeId, string? stationId, string? caption, Stream content, string originalName,
        string contentType, long size, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);
        if (!photoStorage.IsAllowedType(contentType))
        {
            throw new InvalidOperationException($"Dateityp '{contentType}' ist nicht erlaubt.");
        }
        if (size > photoStorage.MaxBytes)
        {
            throw new InvalidOperationException($"Datei zu groß (max. {photoStorage.MaxBytes / (1024 * 1024)} MB).");
        }

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await RequireWritableRouteAsync(db, routeId, actor, cancellationToken);
        if (stationId is not null
            && !await db.DrugRouteStations.AnyAsync(s => s.Id == stationId && s.DrugRouteId == routeId, cancellationToken))
        {
            throw new InvalidOperationException("Die Station gehört nicht zu dieser Route.");
        }
        var count = await db.DrugRoutePhotos.CountAsync(f => f.DrugRouteId == routeId, cancellationToken);
        if (count >= MaxPhotosPerRoute)
        {
            throw new InvalidOperationException($"Eine Route hat höchstens {MaxPhotosPerRoute} Fotos.");
        }

        var fileName = await photoStorage.SaveAsync(content, contentType, cancellationToken);
        var photo = new DrugRoutePhoto
        {
            DrugRouteId = routeId,
            StationId = stationId,
            Caption = caption.TrimToNull(),
            FileNameSaved = fileName,
            OriginalName = originalName,
            ContentType = contentType,
            SizeBytes = size,
            IsTitleImage = count == 0,
            CreatedAt = DateTime.UtcNow,
            CreatedById = actor.GetAgentId(),
        };
        db.DrugRoutePhotos.Add(photo);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            photoStorage.Delete(fileName);
            throw;
        }
        return photo;
    }

    public async Task PhotoCaptionSetAsync(string photoId, string? caption, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var photo = await db.DrugRoutePhotos.FirstOrDefaultAsync(f => f.Id == photoId, cancellationToken)
            ?? throw new InvalidOperationException($"Foto '{photoId}' nicht gefunden.");
        await RequireWritableRouteAsync(db, photo.DrugRouteId, actor, cancellationToken);
        photo.Caption = caption.TrimToNull();
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task PhotoRemoveAsync(string photoId, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var photo = await db.DrugRoutePhotos.FirstOrDefaultAsync(f => f.Id == photoId, cancellationToken);
        if (photo is null)
        {
            return;
        }
        await RequireWritableRouteAsync(db, photo.DrugRouteId, actor, cancellationToken);
        if (photo.IsTitleImage)
        {
            var remaining = await db.DrugRoutePhotos
                .Where(f => f.DrugRouteId == photo.DrugRouteId && f.Id != photoId)
                .ToListAsync(cancellationToken);
            if (RecordAvatar.Successor(remaining) is { } successor)
            {
                successor.IsTitleImage = true;
            }
        }
        db.DrugRoutePhotos.Remove(photo);
        await db.SaveChangesAsync(cancellationToken);
        photoStorage.Delete(photo.FileNameSaved);
    }

    public async Task AsTitleImageSetAsync(string photoId, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var photo = await db.DrugRoutePhotos.FirstOrDefaultAsync(f => f.Id == photoId, cancellationToken)
            ?? throw new InvalidOperationException($"Foto '{photoId}' nicht gefunden.");
        await RequireWritableRouteAsync(db, photo.DrugRouteId, actor, cancellationToken);
        var siblings = await db.DrugRoutePhotos.Where(f => f.DrugRouteId == photo.DrugRouteId).ToListAsync(cancellationToken);
        foreach (var g in siblings)
        {
            g.IsTitleImage = g.Id == photoId;
        }
        await db.SaveChangesAsync(cancellationToken);
    }

    internal static IQueryable<DrugRoute> VisibleRoutes(AppDbContext db, ViewerScope scope)
        => scope.PartnerAgency is { } agency
            ? db.DrugRoutes.OnlyPartnerVisible(db, agency, scope.MeId)
            : db.DrugRoutes.OnlyVisible(db, scope);

    private static string RequireDesignation(string? designation)
        => string.Join(' ', (designation ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)) is { Length: > 0 } d
            ? d
            : throw new InvalidOperationException("Die Route braucht eine Bezeichnung.");

    private static string RequireLocation(string? location)
        => location.TrimToNull() ?? throw new InvalidOperationException("Die Station braucht eine Ortsangabe.");

    /// <summary>Loads the route and checks the actor may write it.</summary>
    private static async Task<DrugRoute> RequireWritableRouteAsync(AppDbContext db, string routeId, ClaimsPrincipal actor, CancellationToken cancellationToken)
    {
        var route = await db.DrugRoutes.AsNoTracking().FirstOrDefaultAsync(r => r.Id == routeId, cancellationToken)
            ?? throw new InvalidOperationException($"Route '{routeId}' nicht gefunden.");
        await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(DrugRoute), route.Id, route.SecrecyLevel, cancellationToken);
        return route;
    }

    /// <summary>Null stays null; a faction id must exist and be visible to the actor.</summary>
    private static async Task<string?> RequireVisibleFactionAsync(AppDbContext db, string? factionId, ClaimsPrincipal actor, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(factionId))
        {
            return null;
        }
        if (!await db.Factions.AnyAsync(f => f.Id == factionId, cancellationToken)
            || !await Visibility.IsRecordVisibleAsync(db, nameof(Faction), factionId, ViewerScope.From(actor), cancellationToken))
        {
            throw new InvalidOperationException("Die gewählte Fraktion wurde nicht gefunden.");
        }
        return factionId;
    }

    /// <summary>Refuses a designation another active route already carries; trash and archive give a name free.</summary>
    private static async Task RequireFreeDesignationAsync(AppDbContext db, string designation, string? exceptId,
        ClaimsPrincipal actor, CancellationToken cancellationToken)
    {
        var key = DrugRouteRules.Key(designation);
        var candidates = await db.DrugRoutes.OnlyActive()
            .Where(r => exceptId == null || r.Id != exceptId)
            .Select(r => new { r.Id, r.Designation, r.CaseNumber })
            .ToListAsync(cancellationToken);
        var hit = candidates.FirstOrDefault(r => DrugRouteRules.Key(r.Designation) == key);
        if (hit is null)
        {
            return;
        }
        var visible = await Visibility.IsRecordVisibleAsync(db, nameof(DrugRoute), hit.Id, ViewerScope.From(actor), cancellationToken);
        throw new DrugRouteDuplicateException(designation, visible ? hit.Id : null, visible ? hit.CaseNumber : null);
    }

    /// <summary>Both faction histories get a line when a route moves; a classified other side stays unnamed.</summary>
    private static async Task NoteFactionChangeAsync(AppDbContext db, DrugRoute route, string? fromId, string? toId,
        ClaimsPrincipal actor, CancellationToken cancellationToken)
    {
        const string Unnamed = "einer anderen Fraktion";
        var ids = new[] { fromId, toId }.Where(i => i is not null).Cast<string>().ToList();
        var factions = await db.Factions.IgnoreQueryFilters().AsNoTracking()
            .Where(f => ids.Contains(f.Id))
            .Select(f => new { f.Id, f.Name, f.SecrecyLevel })
            .ToListAsync(cancellationToken);
        string Name(string? id) => factions.FirstOrDefault(f => f.Id == id) is { } f
            && !DocumentClassificationRules.IsRestricted(f.SecrecyLevel) ? f.Name : Unnamed;
        // the faction history is read by everyone who sees the faction
        var routeLabel = DocumentClassificationRules.IsRestricted(route.SecrecyLevel) ? "eine eingestufte Route" : $"{route.Designation} ({route.CaseNumber})";

        if (fromId is not null)
        {
            var changes = new Dictionary<string, object?[]> { ["Route"] = [routeLabel, null] };
            if (toId is not null)
            {
                changes["Übergeben an"] = [null, Name(toId)];
            }
            db.AuditLogs.Add(ManualAudit.Row(nameof(Faction), fromId, AuditAction.Modified, actor, changes));
        }
        if (toId is not null)
        {
            var changes = new Dictionary<string, object?[]>
            {
                [fromId is null ? "Route" : "Route übernommen"] = [null, routeLabel],
            };
            if (fromId is not null)
            {
                changes["Von"] = [null, Name(fromId)];
            }
            db.AuditLogs.Add(ManualAudit.Row(nameof(Faction), toId, AuditAction.Modified, actor, changes));
        }
    }

    /// <summary>A faction whose route stock changed: its stock light and its score follow.</summary>
    private async Task FactionsTouchedAsync(AppDbContext db, IEnumerable<string?> factionIds, CancellationToken cancellationToken)
    {
        foreach (var id in factionIds.Where(i => i is not null).Cast<string>().Distinct())
        {
            await FactionRecency.StampAsync(db, id, FactionRecencyFacet.Stock, cancellationToken);
            await threat.NewCalculateAsync(id, cancellationToken);
        }
    }
}
