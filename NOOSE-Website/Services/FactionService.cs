using System.Linq.Expressions;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.DrugRoutes;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Infrastructure.Audit;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Factions;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Services.Lists;
using NOOSE_Website.Models.People;
using NOOSE_Website.Models.Records;
using NOOSE_Website.Services.Public;

namespace NOOSE_Website.Services;

public class FactionService(
    IDbContextFactory<AppDbContext> dbFactory, ICaseNumberService caseNumber, IProfileSuggestionService suggestion,
    IPersonService personService, IFactionPhotoStorageService photoStorage, IThreatScoreService threat,
    INotificationService notifications, IPublicFactionProfileService publicProfiles, IRecencyService recency,
    IDrugRouteService drugRoutes, ISapGrantService sapGrants) : IFactionService
{
    private static string MentionScope(Faction f) => MentionNotify.Scope(f.Description, f.Targets, f.Estate);

    public async Task<List<Faction>> GetListAsync(ViewerScope scope, ArchiveFilter filter = ArchiveFilter.Active,
        CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        // Include members+person so the list member count matches the detail view.
        return await VisibleFactions(db, scope)
            .Apply(filter)
            .Include(f => f.Members).ThenInclude(m => m.Person)
            .Include(f => f.Photos)
            .OrderByDescending(f => f.ModifiedAt ?? f.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<ListPage<FactionListRow>> GetPageAsync(FactionListQuery query, ViewerScope scope,
        CancellationToken cancellationToken = default)
    {
        var cutoffs = await CutoffsAsync(DateTime.UtcNow, cancellationToken);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var ordered = ListQuery(db, query, scope, cutoffs);
        var total = await ordered.CountAsync(cancellationToken);
        var rows = await Project(db, ordered.Skip(query.Request.Skip).Take(ListRequest.Clamp(query.Request.PageSize)), scope)
            .ToListAsync(cancellationToken);
        return new ListPage<FactionListRow>(ToRows(rows, cutoffs, scope), total);
    }

    public async Task<IReadOnlyList<FactionListRow>> GetExportAsync(FactionListQuery query, ViewerScope scope,
        CancellationToken cancellationToken = default)
    {
        var cutoffs = await CutoffsAsync(DateTime.UtcNow, cancellationToken);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var rows = await Project(db, ListQuery(db, query, scope, cutoffs), scope).ToListAsync(cancellationToken);
        return ToRows(rows, cutoffs, scope);
    }

    private async Task<RecencyCutoffs> CutoffsAsync(DateTime now, CancellationToken cancellationToken)
    {
        var settings = await recency.GetSettingsAsync(nameof(Faction), cancellationToken);
        return RecencyCutoffs.From(settings, false, now);
    }

    /// <summary>Filtered, searched and ordered faction query of one list request.</summary>
    public static IOrderedQueryable<Faction> ListQuery(AppDbContext db, FactionListQuery q, ViewerScope scope,
        RecencyCutoffs cutoffs)
    {
        var reference = FactionRecency.ReferenceExpression(!scope.IsPartner);
        var level = ComputedColumns.RecencyLevelOf<Faction>(cutoffs, reference, f => f.IsStateFaction || f.AgingDisabled,
            f => f.IsArchived);
        var map = new ListSortMap<Faction>()
            .Add("aktenzeichen", f => f.CaseNumber)
            .Add("name", f => f.Name)
            .Add("art", f => f.Kind ?? "—")
            .Add("mitglieder", MemberCountOf(db, scope))
            .Add("einstufung", f => f.Classification)
            .Add("gefaehrdung", f => f.IsStateFaction ? -1 : f.ThreatScore ?? -1)
            .Add("verschluss", f => f.SecrecyLevel)
            .Add("aktualitaet", level)
            .Add("aeltesterstand", reference);

        var factions = VisibleFactions(db, scope).Apply(q.Archive).AsNoTracking();
        if (q.Secrecy is { } secrecy)
        {
            factions = factions.Where(f => f.SecrecyLevel == secrecy);
        }
        if (q.BadFactionsOnly)
        {
            factions = factions.Where(f => f.IsBadFaction);
        }
        if (q.Classification is { } classification)
        {
            factions = factions.Where(f => f.Classification == classification);
        }
        if (q.Recency is { } wanted)
        {
            factions = factions.Where(ComputedColumns.Is(level, wanted));
        }
        if (ListSearch.Pattern(q.Request.Search) is { } pattern)
        {
            factions = factions.Where(f => EF.Functions.Like(f.Name, pattern, ListSearch.Escape)
                || EF.Functions.Like(f.CaseNumber, pattern, ListSearch.Escape)
                || (f.Kind != null && EF.Functions.Like(f.Kind, pattern, ListSearch.Escape)));
        }

        return (IOrderedQueryable<Faction>)map.Apply(factions, q.Request.Sorts, f => f.Id, f => f.ModifiedAt ?? f.CreatedAt);
    }

    /// <summary>Row projection without long text columns.</summary>
    public static IQueryable<FactionListRaw> Project(AppDbContext db, IQueryable<Faction> factions, ViewerScope scope)
    {
        return factions.Select(ComputedColumns.Splice<Faction, int, FactionListRaw>((f, members) => new FactionListRaw(
            f.Id, f.CaseNumber, f.Name, f.Kind ?? "—", f.IsBadFaction, f.IsArchived, f.IsStateFaction, f.AgingDisabled,
            members,
            f.Photos.Where(p => p.IsTitleImage).OrderBy(p => p.CreatedAt).ThenBy(p => p.Id)
                .Select(p => p.Id).FirstOrDefault(),
            f.Classification, f.ThreatScore, f.ThreatConfidence, f.SecrecyLevel,
            f.CreatedAt, f.MembersRefreshedAt, f.StockRefreshedAt, f.ActivitiesRefreshedAt, f.DocsRefreshedAt),
            MemberCountOf(db, scope)));
    }

    private static Expression<Func<Faction, int>> MemberCountOf(AppDbContext db, ViewerScope scope)
    {
        var partner = scope.IsPartner;
        var visiblePeople = db.People.OnlyVisible(db, scope);
        return f => partner ? 0
            : db.FactionMembers.Count(m => m.FactionId == f.Id && visiblePeople.Any(p => p.Id == m.PersonId));
    }

    private static List<FactionListRow> ToRows(List<FactionListRaw> rows, RecencyCutoffs c, ViewerScope scope)
    {
        var includeDocs = !scope.IsPartner;
        return rows.Select(r =>
        {
            // partners skip docs
            var docs = includeDocs ? r.DocsAt : r.MembersAt;
            var reference = FactionRecency.Reference(r.CreatedAt, r.MembersAt, r.StockAt, r.ActivitiesAt, docs);
            return new FactionListRow(r.Id, r.CaseNumber, r.Name, r.Kind, r.IsBadFaction, r.IsArchived,
                r.MemberCount, r.TitleImagePhotoId, r.Classification, r.IsStateFaction ? null : r.ThreatScore,
                r.ThreatConfidence, HazardLevelLogic.From(r.ThreatScore), r.SecrecyLevel,
                c.LevelOf(r.IsStateFaction || r.AgingDisabled, r.IsArchived, reference), reference,
                FactionRecency.Oldest(r.CreatedAt, r.MembersAt, r.StockAt, r.ActivitiesAt, r.DocsAt, includeDocs));
        }).ToList();
    }

    public sealed record FactionListRaw(string Id, string CaseNumber, string Name, string Kind, bool IsBadFaction,
        bool IsArchived, bool IsStateFaction, bool AgingDisabled, int MemberCount, string? TitleImagePhotoId,
        Classification Classification, int? ThreatScore, int? ThreatConfidence, DocumentClassification SecrecyLevel,
        DateTime CreatedAt, DateTime? MembersAt,
        DateTime? StockAt, DateTime? ActivitiesAt, DateTime? DocsAt);

    public async Task<Faction?> GetDetailAsync(string id, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var faction = await db.Factions
            .Include(f => f.Ranks)
            .Include(f => f.WeaponStock)
            .Include(f => f.Inventory)
            .Include(f => f.Photos)
            .AsSplitQuery()
            .FirstOrDefaultAsync(f => f.Id == id, cancellationToken);

        if (faction is null || !await Visibility.IsRecordVisibleAsync(db, nameof(Faction), id, scope, cancellationToken))
        {
            return null;
        }
        if (scope.PartnerAgency is { } agency)
        {
            faction.ThreatDetailJson = ThreatDetailRedaction.WithoutContent(
                faction.ThreatDetailJson, await PartnerVisibility.BlockedContentAsync(db, agency, cancellationToken));
        }
        return faction;
    }

    public async Task<Faction?> GetHeadAsync(string id, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await Visibility.IsRecordVisibleAsync(db, nameof(Faction), id, scope, cancellationToken))
        {
            return null;
        }
        return await HeadProjection(db.Factions.Where(f => f.Id == id)).FirstOrDefaultAsync(cancellationToken);
    }

    /// <summary>Head columns and photos of a faction; no long text, stock or threat JSON.</summary>
    public static IQueryable<Faction> HeadProjection(IQueryable<Faction> factions) => factions.AsNoTracking()
        .Select(f => new Faction
        {
            Id = f.Id,
            CaseNumber = f.CaseNumber,
            Name = f.Name,
            Kind = f.Kind,
            Radio = f.Radio,
            Darkchat = f.Darkchat,
            IssuingTimes = f.IssuingTimes,
            RecognitionColor = f.RecognitionColor,
            Classification = f.Classification,
            ThreatScore = f.ThreatScore,
            ThreatConfidence = f.ThreatConfidence,
            ScoreCalculatedAt = f.ScoreCalculatedAt,
            SecrecyLevel = f.SecrecyLevel,
            IsStateFaction = f.IsStateFaction,
            IsBadFaction = f.IsBadFaction,
            AgingDisabled = f.AgingDisabled,
            MembersRefreshedAt = f.MembersRefreshedAt,
            StockRefreshedAt = f.StockRefreshedAt,
            ActivitiesRefreshedAt = f.ActivitiesRefreshedAt,
            DocsRefreshedAt = f.DocsRefreshedAt,
            EstimatedMemberCount = f.EstimatedMemberCount,
            CreatedAt = f.CreatedAt,
            CreatedById = f.CreatedById,
            ModifiedAt = f.ModifiedAt,
            ModifiedById = f.ModifiedById,
            IsDeleted = f.IsDeleted,
            DeletedAt = f.DeletedAt,
            DeletedById = f.DeletedById,
            IsArchived = f.IsArchived,
            ArchivedAt = f.ArchivedAt,
            ArchivedById = f.ArchivedById,
            ArchiveReason = f.ArchiveReason,
            Photos = f.Photos.Select(p => new FactionPhoto
            {
                Id = p.Id, FactionId = p.FactionId, FileNameSaved = p.FileNameSaved, OriginalName = p.OriginalName,
                ContentType = p.ContentType, SizeBytes = p.SizeBytes, IsTitleImage = p.IsTitleImage, CreatedAt = p.CreatedAt,
                CreatedById = p.CreatedById, ModifiedAt = p.ModifiedAt, ModifiedById = p.ModifiedById, IsDeleted = p.IsDeleted,
                DeletedAt = p.DeletedAt, DeletedById = p.DeletedById,
            }).ToList(),
        }).AsSplitQuery();

    public async Task<FactionBody?> GetBodyAsync(string id, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await Visibility.IsRecordVisibleAsync(db, nameof(Faction), id, scope, cancellationToken))
        {
            return null;
        }
        return await BodyProjection(db.Factions.Where(f => f.Id == id)).FirstOrDefaultAsync(cancellationToken);
    }

    /// <summary>Long text, ranks and stock of a faction in one split query.</summary>
    public static IQueryable<FactionBody> BodyProjection(IQueryable<Faction> factions) => factions.AsNoTracking()
        .Select(f => new FactionBody(
            f.Estate, f.Targets, f.Description,
            f.Ranks.Select(r => new FactionRank { Id = r.Id, FactionId = r.FactionId, Designation = r.Designation, Order = r.Order }).ToList(),
            f.WeaponStock.Select(w => new FactionWeaponStock { Id = w.Id, FactionId = w.FactionId, Designation = w.Designation, Quantity = w.Quantity }).ToList(),
            f.Inventory.Select(i => new FactionInventory { Id = i.Id, FactionId = i.FactionId, Designation = i.Designation, Quantity = i.Quantity }).ToList()))
        .AsSplitQuery();

    public async Task<string?> GetThreatDetailJsonAsync(string id, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await Visibility.IsRecordVisibleAsync(db, nameof(Faction), id, scope, cancellationToken))
        {
            return null;
        }
        var json = await db.Factions.AsNoTracking().Where(f => f.Id == id)
            .Select(f => f.ThreatDetailJson).FirstOrDefaultAsync(cancellationToken);
        return scope.PartnerAgency is { } agency
            ? ThreatDetailRedaction.WithoutContent(json, await PartnerVisibility.BlockedContentAsync(db, agency, cancellationToken))
            : json;
    }

    public async Task<List<Faction>> GetTrashAsync(ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Factions.IgnoreQueryFilters()
            .Where(f => f.IsDeleted)
            .OnlyVisible(db, scope)
            .OrderByDescending(f => f.DeletedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<Faction>> SearchAsync(string? searchText, ViewerScope scope, int max = 20, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        // a picker must not offer a record that was filed away
        var query = db.Factions.OnlyActive().OnlyVisible(db, scope);

        var s = searchText?.Trim();
        if (!string.IsNullOrEmpty(s))
        {
            query = query.Where(f => f.Name.Contains(s) || f.CaseNumber.Contains(s));
        }

        return await query
            .OrderBy(f => f.Name)
            .Take(max)
            .ToListAsync(cancellationToken);
    }

    public async Task<Faction> CreateAsync(FactionInput input, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        ClassificationHelper.CheckRankGate(input.Classification, actor);
        Permission.RequireMayAssignClassification(actor, input.SecrecyLevel);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);

        var faction = new Faction
        {
            CaseNumber = await caseNumber.NextAsync(db, "F", cancellationToken),
            Name = input.Name.Trim(),
            Kind = input.Kind.TrimToNull(),
            Radio = input.Radio.TrimToNull(),
            Darkchat = input.Darkchat.TrimToNull(),
            IssuingTimes = input.IssuingTimes.TrimToNull(),
            Estate = input.Estate.TrimToNull(),
            RecognitionColor = input.RecognitionColor.TrimToNull(),
            Targets = input.Targets.TrimToNull(),
            Description = input.Description.TrimToNull(),
            Classification = input.Classification,
            SecrecyLevel = input.SecrecyLevel
                ?? await DefaultClearance.ForNewAsync(db, nameof(Faction), actor, input.IsBadFaction && !input.IsStateFaction, cancellationToken: cancellationToken),
            IsStateFaction = input.IsStateFaction,
            IsBadFaction = input.IsBadFaction && !input.IsStateFaction,
            EstimatedMemberCount = input.EstimatedMemberCount,
        };
        RanksApply(db, faction, input);
        WeaponStockMap(faction, input);
        InventoryMap(faction, input);
        await SuggestionsStageAsync(db, faction, cancellationToken);

        if (input.Classification != Classification.Unknown)
        {
            db.ClassificationHistory.Add(ClassificationHelper.Entry(nameof(Faction), faction.Id, input.Classification, input.ClassificationJustification, actor));
        }

        db.Factions.Add(faction);
        await sapGrants.SetInSaveAsync(db, nameof(Faction), faction.Id, faction.SecrecyLevel, input.SapAgentIds, actor, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        // Take over the members from the create form (existing + auto-created, deduplicated), then build colleague links.
        if (input.Members.Count > 0)
        {
            var existingIds = input.Members
                .Select(m => m.PersonId)
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .Distinct()
                .ToList();
            var existing = await RecordVisibility.VisibleIdsAsync<Person>(db, existingIds, ClearanceScope.From(actor), cancellationToken);

            var added = new List<string>();
            var seen = new HashSet<string>();
            var seenNewNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var m in input.Members)
            {
                string? pid = null;
                if (!string.IsNullOrWhiteSpace(m.PersonId) && existing.Contains(m.PersonId))
                {
                    pid = m.PersonId;
                }
                else if (string.IsNullOrWhiteSpace(m.PersonId) && !string.IsNullOrWhiteSpace(m.NewPersonName))
                {
                    if (!seenNewNames.Add(m.NewPersonName.Trim()))
                    {
                        continue;
                    }
                    var person = await personService.CreateAsync(new PersonInput { Name = m.NewPersonName.Trim() }, actor, cancellationToken);
                    pid = person.Id;
                }
                if (pid is null || !seen.Add(pid))
                {
                    continue;
                }
                db.FactionMembers.Add(new FactionMember
                {
                    FactionId = faction.Id,
                    PersonId = pid,
                    Rank = m.Rank.TrimToNull(),
                    IsLead = m.IsLead,
                    Status = m.Status,
                });
                added.Add(pid);
            }
            if (added.Count > 0)
            {
                await db.SaveChangesAsync(cancellationToken);
                await ReleaseOpening.ForMembersAsync(db, added, actor, cancellationToken);
                foreach (var pid in added)
                {
                    await FactionColleaguesSyncAsync(db, pid, cancellationToken);
                }
            }
        }

        // Auto-assign the creator as investigation lead so at least one always exists.
        var creatorId = actor.GetAgentId();
        if (creatorId is not null)
        {
            db.FactionAgents.Add(new FactionAgent
            {
                FactionId = faction.Id,
                AgentId = creatorId,
                IsInvestigationLead = true,
            });
            await db.SaveChangesAsync(cancellationToken);
        }

        await tx.CommitAsync(cancellationToken);
        // Initial threat score now that classification/members/stocks exist.
        await threat.NewCalculateAsync(faction.Id, cancellationToken);
        await MentionNotify.DeltaAsync(notifications, null, MentionScope(faction), "einer Fraktionsakte",
            nameof(Faction), faction.Id, actor, cancellationToken);
        return faction;
    }

    public async Task RefreshAsync(string id, FactionInput input, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await ApplyAsync(db, await LoadWritableAsync(db, id, actor, cancellationToken), input, actor, cancellationToken);
    }

    public async Task<FieldPatchResult<FactionField>> RefreshAsync(string id, FactionInput input, FactionInput loaded, ClaimsPrincipal actor,
        CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);

        var patches = FieldPatches.Diff(FactionFieldFormat.All, f => FactionFieldFormat.Of(f, loaded), f => FactionFieldFormat.Of(f, input));
        // untouched list stays
        var sapAgentIds = FieldPatches.ChangedSapList(input.SapAgentIds, loaded.SapAgentIds);
        FieldPatches.CarryLevel(patches, FactionField.SecrecyLevel, FactionFieldFormat.Of(FactionField.SecrecyLevel, input), sapAgentIds);
        return patches.Count == 0
            ? FieldPatchResult<FactionField>.Ok
            : await ApplyChangesAsync(id, patches, input.SecrecyReason, sapAgentIds, actor, cancellationToken);
    }

    public Task<FieldPatchResult<FactionField>> PatchFieldAsync(string id, FieldPatch<FactionField> patch, string? secrecyReason,
        ClaimsPrincipal actor, IReadOnlyList<string>? sapAgentIds = null, CancellationToken cancellationToken = default)
        => ApplyChangesAsync(id, [patch], secrecyReason, sapAgentIds, actor, cancellationToken);

    // all or nothing
    private async Task<FieldPatchResult<FactionField>> ApplyChangesAsync(string id, IReadOnlyList<FieldPatch<FactionField>> patches,
        string? secrecyReason, IReadOnlyList<string>? sapAgentIds, ClaimsPrincipal actor, CancellationToken cancellationToken)
    {
        Permission.RequireWriteAccess(actor);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var faction = await LoadWritableAsync(db, id, actor, cancellationToken);
        var input = FactionInput.From(faction);
        var conflicts = FieldPatches.Conflicts(patches, f => FactionFieldFormat.Of(f, input));
        if (conflicts.Count > 0)
        {
            return new FieldPatchResult<FactionField>(conflicts);
        }
        foreach (var patch in patches)
        {
            FactionFieldFormat.Set(input, patch.Field, patch.Value);
        }
        input.SecrecyReason = secrecyReason;
        input.SapAgentIds = sapAgentIds;
        await ApplyAsync(db, faction, input, actor, cancellationToken);
        return FieldPatchResult<FactionField>.Ok;
    }

    private static async Task<Faction> LoadWritableAsync(AppDbContext db, string id, ClaimsPrincipal actor, CancellationToken cancellationToken)
    {
        var faction = await db.Factions
            .Include(f => f.Ranks)
            .Include(f => f.WeaponStock)
            .Include(f => f.Inventory)
            .AsSplitQuery()
            .FirstOrDefaultAsync(f => f.Id == id, cancellationToken)
            ?? throw new InvalidOperationException($"Fraktion '{id}' nicht gefunden.");

        await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(Faction), faction.Id, faction.SecrecyLevel, cancellationToken);
        return faction;
    }

    private async Task ApplyAsync(AppDbContext db, Faction faction, FactionInput input, ClaimsPrincipal actor, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(input.Name))
        {
            throw new ArgumentException("Der Name darf nicht leer sein.");
        }

        var id = faction.Id;
        var stored = FactionInput.From(faction);
        if (Changed(FactionField.RecognitionColor) && !FactionFieldFormat.IsColour(input.RecognitionColor))
        {
            throw new ArgumentException("Die Erkennungsfarbe braucht die Form #RRGGBB, zum Beispiel #B22222.");
        }
        var oldMentions = MentionScope(faction);
        var wasRestricted = faction.IsRestricted;
        var wasBadFaction = faction.IsBadFaction;
        var oldLevel = faction.SecrecyLevel;
        faction.Name = input.Name.Trim();
        faction.Kind = input.Kind.TrimToNull();
        faction.Radio = input.Radio.TrimToNull();
        faction.Darkchat = input.Darkchat.TrimToNull();
        faction.IssuingTimes = input.IssuingTimes.TrimToNull();
        faction.Estate = input.Estate.TrimToNull();
        faction.RecognitionColor = input.RecognitionColor.TrimToNull();
        faction.Targets = input.Targets.TrimToNull();
        faction.Description = input.Description.TrimToNull();
        var level = input.SecrecyLevel ?? faction.SecrecyLevel;
        Permission.RequireMayAssignClassification(actor, faction.SecrecyLevel, level);
        CriticalChange.NoteSecrecy(db, nameof(Faction), id, faction.SecrecyLevel, level, input.SecrecyReason, actor);
        faction.SecrecyLevel = level;
        faction.IsStateFaction = input.IsStateFaction;
        faction.IsBadFaction = input.IsBadFaction && !input.IsStateFaction;
        faction.EstimatedMemberCount = input.EstimatedMemberCount;

        // Detect renames before replacing the old ranks, so the denormalized rank name on members can follow.
        var renames = RankRenamesDetect(faction.Ranks, input.Ranks);
        // Snapshot the stocks before they are replaced: only a real stock change refreshes the freshness light.
        var stockBefore = StockSnapshot(faction);

        // untouched rows stay
        RanksApply(db, faction, input);
        if (Changed(FactionField.WeaponStock))
        {
            db.FactionWeaponStocks.RemoveRange(faction.WeaponStock);
            WeaponStockMap(faction, input);
        }
        if (Changed(FactionField.Inventory))
        {
            db.FactionInventories.RemoveRange(faction.Inventory);
            InventoryMap(faction, input);
        }
        await SuggestionsStageAsync(db, faction, cancellationToken);

        // Carry renamed ranks over to the member list (rank is a denormalized copy there).
        if (renames.Count > 0)
        {
            var members = await db.FactionMembers
                .Where(m => m.FactionId == id && m.Rank != null)
                .ToListAsync(cancellationToken);
            foreach (var m in members)
            {
                if (m.Rank is not null && renames.TryGetValue(m.Rank, out var newName))
                {
                    m.Rank = newName;
                }
            }
        }

        await sapGrants.SetInSaveAsync(db, nameof(Faction), id, level, input.SapAgentIds, actor, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        if (faction.IsBadFaction && level == oldLevel && !wasBadFaction)
        {
            await ReleaseOpening.ForFactionAsync(db, id, actor, cancellationToken);
        }
        if (!StockSnapshot(faction).SequenceEqual(stockBefore, StringComparer.Ordinal))
        {
            await FactionRecency.StampAsync(db, id, FactionRecencyFacet.Stock, cancellationToken);
        }
        // Master data affects the score.
        await threat.NewCalculateAsync(id, cancellationToken);
        await MentionNotify.DeltaAsync(notifications, oldMentions, MentionScope(faction), "einer Fraktionsakte",
            nameof(Faction), id, actor, cancellationToken);

        // a file that just became a Verschlusssache must not stay outside; the read side hides it anyway, this closes
        // the row itself so the state is honest and audited
        if (!wasRestricted && faction.IsRestricted)
        {
            await publicProfiles.RetractForRecordAsync(id, "Die Akte hat nicht mehr die Freigabestufe „Offen“.", actor, cancellationToken);
        }

        bool Changed(FactionField field) => FactionFieldFormat.Of(field, input) != FactionFieldFormat.Of(field, stored);
    }

    public async Task DeleteAsync(string id, string reason, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);
        Permission.RequireLeadership(actor);
        var note = CriticalChange.RequireDeletionReason(reason);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var faction = await db.Factions.FirstOrDefaultAsync(f => f.Id == id, cancellationToken)
            ?? throw new InvalidOperationException($"Fraktion '{id}' nicht gefunden.");
        await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(Faction), faction.Id, faction.SecrecyLevel, cancellationToken);
        // Interceptor rewrites Remove to soft-delete.
        db.Factions.Remove(faction);
        CriticalChange.NoteDeletion(db, nameof(Faction), id, note, actor);
        await db.SaveChangesAsync(cancellationToken);

        // a public profile of a deleted file has nothing behind it any more
        await publicProfiles.RetractForRecordAsync(id, "Akte gelöscht.", actor, cancellationToken);
    }

    public async Task RestoreAsync(string id, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);
        Permission.RequireLeadership(actor);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var faction = await db.Factions.IgnoreQueryFilters()
            .FirstOrDefaultAsync(f => f.Id == id, cancellationToken)
            ?? throw new InvalidOperationException($"Fraktion '{id}' nicht gefunden.");
        await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(Faction), faction.Id, faction.SecrecyLevel, cancellationToken);

        faction.IsDeleted = false;
        faction.DeletedAt = null;
        faction.DeletedById = null;
        await db.SaveChangesAsync(cancellationToken);
        await ReleaseOpening.ForFactionAsync(db, id, actor, cancellationToken);
    }

    public async Task ArchiveAsync(string id, string? reason, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
        => await SetArchivedAsync(id, true, reason, actor, cancellationToken);

    public async Task UnarchiveAsync(string id, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
        => await SetArchivedAsync(id, false, null, actor, cancellationToken);

    private async Task SetArchivedAsync(string id, bool archived, string? reason, ClaimsPrincipal actor, CancellationToken cancellationToken)
    {
        // a stock decision, not a rank decision
        Permission.RequireWriteAccess(actor);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        // filing a record away hides it from everyone, so the actor must be able to see it first
        if (!await Visibility.IsRecordVisibleAsync(db, nameof(Faction), id, ViewerScope.From(actor), cancellationToken))
        {
            throw new UnauthorizedAccessException("Diese Akte ist für dich nicht zugänglich.");
        }
        if (!await RecordArchive.SetArchivedAsync<Faction>(db, id, archived, reason, actor, cancellationToken))
        {
            return;
        }
        // ExecuteUpdate bypasses the audit interceptor, so the row is written by hand
        var note = archived && !string.IsNullOrWhiteSpace(reason)
            ? ManualAudit.Change("Archivgrund", null, reason.Trim())
            : null;
        db.AuditLogs.Add(ManualAudit.Row(nameof(Faction), id,
            archived ? AuditAction.Archived : AuditAction.Unarchived, actor, note));
        await db.SaveChangesAsync(cancellationToken);
        await ReleaseOpening.ForFactionAsync(db, id, actor, cancellationToken);
    }

    public async Task ClassificationSetAsync(string id, Classification @new, string? justification, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);
        ClassificationHelper.CheckRankGate(@new, actor);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var faction = await db.Factions.FirstOrDefaultAsync(f => f.Id == id, cancellationToken)
            ?? throw new InvalidOperationException($"Fraktion '{id}' nicht gefunden.");

        await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(Faction), faction.Id, faction.SecrecyLevel, cancellationToken);

        CriticalChange.NoteDowngrade(db, nameof(Faction), id, faction.Classification, @new, justification, actor);
        faction.Classification = @new;
        db.ClassificationHistory.Add(ClassificationHelper.Entry(nameof(Faction), id, @new, justification, actor));
        await db.SaveChangesAsync(cancellationToken);
        // Classification sets the score's minimum band.
        await threat.NewCalculateAsync(id, cancellationToken);
    }

    public async Task<List<ClassificationHistory>> GetClassificationHistoryAsync(string id, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await ClassificationHelper.HistoryAsync(db, nameof(Faction), id, scope, cancellationToken);
    }

    private static IQueryable<Faction> VisibleFactions(AppDbContext db, ViewerScope scope)
        => scope.PartnerAgency is { } agency
            ? db.Factions.OnlyPartnerVisible(db, agency, scope.MeId)
            : db.Factions.OnlyVisible(db, scope);

    // faction check first
    public async Task<List<DrugRoute>> GetRoutesAsync(string factionId, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        // context closed first
        bool visible;
        await using (var db = await dbFactory.CreateDbContextAsync(cancellationToken))
        {
            visible = await VisibleFactions(db, scope).AnyAsync(f => f.Id == factionId, cancellationToken);
        }
        if (!visible)
        {
            return [];
        }
        return await drugRoutes.GetForFactionAsync(factionId, scope, cancellationToken);
    }

    public async Task<List<FactionMember>> GetMembersAsync(string factionId, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await Visibility.IsRecordVisibleAsync(db, nameof(Faction), factionId, scope, cancellationToken))
        {
            return [];
        }
        var members = await db.FactionMembers
            .Where(m => m.FactionId == factionId)
            .Include(m => m.Person)
            .ToListAsync(cancellationToken);
        var rankOrder = (await db.FactionRanks
                .Where(r => r.FactionId == factionId)
                .ToListAsync(cancellationToken))
            .ToDictionary(r => r.Designation, r => r.Order, StringComparer.OrdinalIgnoreCase);

        // null person: trashed
        var seen = await RecordVisibility.VisibleLoadedIdsAsync(db, nameof(Person),
            members.Where(m => m.Person is not null).Select(m => (m.PersonId, m.Person!.SecrecyLevel)),
            scope.Clearance, cancellationToken);
        var visible = members
            .Where(m => m.Person is not null && seen.Contains(m.PersonId))
            .ToList();
        if (scope.PartnerAgency is { } agency)
        {
            // partners: only members whose person is released
            var released = await PartnerVisibility.ReleasedParentIdsAsync(db, nameof(Person),
                visible.Select(m => m.PersonId).Distinct().ToList(), agency, scope.MeId, cancellationToken);
            visible = visible.Where(m => released.Contains(m.PersonId)).ToList();
        }
        // hierarchy order: known ranks first (highest on top), unknown/none last, lead breaks ties
        return visible
            .OrderBy(m => m.Rank is not null && rankOrder.TryGetValue(m.Rank, out var order) ? order : int.MaxValue)
            .ThenByDescending(m => m.IsLead)
            .ThenBy(m => m.Person!.Name)
            .ToList();
    }

    public async Task<int> MemberAddAsync(string factionId, MemberInput input, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        // fail the read-only roles before a membership moves, same as the bulk path
        Permission.RequireWriteAccess(actor);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var faction = await db.Factions.FirstOrDefaultAsync(f => f.Id == factionId, cancellationToken)
            ?? throw new InvalidOperationException($"Fraktion '{factionId}' nicht gefunden.");
        await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(Faction), faction.Id, faction.SecrecyLevel, cancellationToken);

        var personId = await PersonIdDetermineAsync(db, input.PersonId, input.NewPersonName, actor, cancellationToken);
        if (await db.FactionMembers.AnyAsync(m => m.FactionId == factionId && m.PersonId == personId, cancellationToken))
        {
            throw new InvalidOperationException("Diese Person ist bereits Mitglied der Fraktion.");
        }

        var oldFactionIds = new List<string>();
        // Membership and colleague links in one transaction, so no intermediate state leaks.
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        db.FactionMembers.Add(new FactionMember
        {
            FactionId = factionId,
            PersonId = personId,
            Rank = input.Rank.TrimToNull(),
            IsLead = input.IsLead,
            Status = input.Status,
        });
        if (input.RemoveFromOtherFactions)
        {
            oldFactionIds = await OtherFactionMembershipsEndAsync(db, personId, factionId, actor, cancellationToken);
        }
        await db.SaveChangesAsync(cancellationToken);
        await ReleaseOpening.ForMembersAsync(db, [personId], actor, cancellationToken);
        await FactionColleaguesSyncAsync(db, personId, cancellationToken);
        await tx.CommitAsync(cancellationToken);
        await FactionRecency.StampAsync(db, factionId, FactionRecencyFacet.Members, cancellationToken);
        if (oldFactionIds.Count > 0)
        {
            await FactionRecency.StampAsync(db, oldFactionIds, FactionRecencyFacet.Members, cancellationToken);
        }
        // Member count/lead affect the faction score; the new member brings its measure heat.
        await threat.NewCalculateAsync(factionId, cancellationToken);
        foreach (var oldFactionId in oldFactionIds.Distinct())
        {
            await threat.NewCalculateAsync(oldFactionId, cancellationToken);
        }
        // Membership/lead role affect the person score.
        await threat.NewCalculatePersonScoreAsync(personId, cancellationToken);
        return oldFactionIds.Count;
    }

    /// <summary>Returns the person id: the existing one (checked) or a freshly created person record.</summary>
    private Task<string> PersonIdDetermineAsync(AppDbContext db, string? personId, string? newName, ClaimsPrincipal actor, CancellationToken cancellationToken)
        => MemberHelper.PersonIdDetermineAsync(db, personService, personId, newName, actor, cancellationToken);

    public async Task<BulkMemberResult> MembersBulkApplyAsync(string factionId, IReadOnlyList<MemberInput> toAdd, IReadOnlyList<string> memberIdsToRemove, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        // Fail read-only actors before any person is created, so a denied run leaves no orphan records.
        Permission.RequireWriteAccess(actor);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var faction = await db.Factions.FirstOrDefaultAsync(f => f.Id == factionId, cancellationToken)
            ?? throw new InvalidOperationException($"Fraktion '{factionId}' nicht gefunden.");
        await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(Faction), faction.Id, faction.SecrecyLevel, cancellationToken);

        // Which requested existing ids actually exist (batch, not per row).
        var requestedIds = toAdd.Select(m => m.PersonId).Where(id => !string.IsNullOrWhiteSpace(id)).Distinct().ToList();
        var existingIds = await RecordVisibility.VisibleIdsAsync<Person>(db, requestedIds, ClearanceScope.From(actor), cancellationToken);

        // Create new persons first, each on its own transaction, so the outer transaction stays short.
        var resolved = new List<(string PersonId, string? Rank, bool IsLead, bool IsNew, bool RemoveFromOtherFactions, FactionMemberStatus Status)>();
        var seenNewNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var created = 0;
        foreach (var m in toAdd)
        {
            if (!string.IsNullOrWhiteSpace(m.PersonId))
            {
                if (existingIds.Contains(m.PersonId))
                {
                    resolved.Add((m.PersonId, m.Rank, m.IsLead, false, m.RemoveFromOtherFactions, m.Status));
                }
            }
            else if (!string.IsNullOrWhiteSpace(m.NewPersonName))
            {
                var name = m.NewPersonName.Trim();
                if (!seenNewNames.Add(name))
                {
                    continue;
                }
                var person = await personService.CreateAsync(new PersonInput { Name = name }, actor, cancellationToken);
                resolved.Add((person.Id, m.Rank, m.IsLead, true, m.RemoveFromOtherFactions, m.Status));
                created++;
            }
        }

        var activeMemberPersonIds = (await db.FactionMembers
            .Where(m => m.FactionId == factionId)
            .Select(m => m.PersonId)
            .ToListAsync(cancellationToken)).ToHashSet();

        var addedExisting = 0;
        var alreadyMembers = 0;
        var affected = new HashSet<string>();
        var seenPersonIds = new HashSet<string>();
        var leaveOtherFactions = new List<string>();

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);

        foreach (var r in resolved)
        {
            if (!seenPersonIds.Add(r.PersonId))
            {
                continue;
            }
            if (activeMemberPersonIds.Contains(r.PersonId))
            {
                alreadyMembers++;
                continue;
            }
            db.FactionMembers.Add(new FactionMember
            {
                FactionId = factionId,
                PersonId = r.PersonId,
                Rank = r.Rank.TrimToNull(),
                IsLead = r.IsLead,
                Status = r.Status,
            });
            affected.Add(r.PersonId);
            if (r.RemoveFromOtherFactions)
            {
                leaveOtherFactions.Add(r.PersonId);
            }
            if (!r.IsNew)
            {
                addedExisting++;
            }
        }

        var removed = 0;
        if (memberIdsToRemove.Count > 0)
        {
            var removeIds = memberIdsToRemove.Distinct().ToList();
            // FactionId filter is a required ownership check; default filter keeps it to active members.
            var members = await db.FactionMembers
                .Where(m => removeIds.Contains(m.Id) && m.FactionId == factionId)
                .ToListAsync(cancellationToken);
            foreach (var member in members)
            {
                db.FactionMembers.Remove(member);
                affected.Add(member.PersonId);
                removed++;
            }
        }

        var oldFactionIds = new List<string>();
        foreach (var pid in leaveOtherFactions)
        {
            oldFactionIds.AddRange(await OtherFactionMembershipsEndAsync(db, pid, factionId, actor, cancellationToken));
        }

        var changed = affected.Count > 0;
        if (changed)
        {
            await db.SaveChangesAsync(cancellationToken);
            await ReleaseOpening.ForMembersAsync(db, affected, actor, cancellationToken);
            foreach (var pid in affected)
            {
                await FactionColleaguesSyncAsync(db, pid, cancellationToken);
            }
        }
        await tx.CommitAsync(cancellationToken);

        if (changed)
        {
            await FactionRecency.StampAsync(db, factionId, FactionRecencyFacet.Members, cancellationToken);
            if (oldFactionIds.Count > 0)
            {
                await FactionRecency.StampAsync(db, oldFactionIds, FactionRecencyFacet.Members, cancellationToken);
            }
            // One faction recompute reflects the final membership; per-person scores for everyone touched.
            await threat.NewCalculateAsync(factionId, cancellationToken);
            foreach (var oldFactionId in oldFactionIds.Distinct())
            {
                await threat.NewCalculateAsync(oldFactionId, cancellationToken);
            }
            foreach (var pid in affected)
            {
                await threat.NewCalculatePersonScoreAsync(pid, cancellationToken);
            }
        }

        return new BulkMemberResult(created, addedExisting, alreadyMembers, removed, oldFactionIds.Count);
    }

    public async Task MemberChangeAsync(string memberId, string? rank, bool isLead, ClaimsPrincipal actor,
        FactionMemberStatus? status = null, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var member = await db.FactionMembers.Include(m => m.Faction).FirstOrDefaultAsync(m => m.Id == memberId, cancellationToken)
            ?? throw new InvalidOperationException("Mitgliedschaft nicht gefunden.");
        if (member.Faction is { } memberFaction)
        {
            await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(Faction), memberFaction.Id, memberFaction.SecrecyLevel, cancellationToken);
        }
        member.Rank = rank.TrimToNull();
        member.IsLead = isLead;
        // null keeps it
        if (status is { } newStatus)
        {
            member.Status = newStatus;
        }
        await db.SaveChangesAsync(cancellationToken);
        await FactionRecency.StampAsync(db, member.FactionId, FactionRecencyFacet.Members, cancellationToken);
        // Lead flag affects both the faction and the person score.
        await threat.NewCalculateAsync(member.FactionId, cancellationToken);
        await threat.NewCalculatePersonScoreAsync(member.PersonId, cancellationToken);
    }

    public async Task MemberRemoveAsync(string memberId, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var member = await db.FactionMembers.Include(m => m.Faction).FirstOrDefaultAsync(m => m.Id == memberId, cancellationToken);
        if (member is null)
        {
            return;
        }
        if (member.Faction is { } memberFaction)
        {
            await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(Faction), memberFaction.Id, memberFaction.SecrecyLevel, cancellationToken);
        }
        var personId = member.PersonId;
        var factionId = member.FactionId;
        // Departure and colleague-link update in one transaction.
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        // Soft-delete keeps the membership as a history entry; colleague sync then sees only active members.
        db.FactionMembers.Remove(member);
        await db.SaveChangesAsync(cancellationToken);
        await ReleaseOpening.ForMembersAsync(db, [personId], actor, cancellationToken);
        await FactionColleaguesSyncAsync(db, personId, cancellationToken);
        await tx.CommitAsync(cancellationToken);
        await FactionRecency.StampAsync(db, factionId, FactionRecencyFacet.Members, cancellationToken);
        // Departure affects faction size/lead; the member's heat stays stable.
        await threat.NewCalculateAsync(factionId, cancellationToken);
        // Departure changes the person's memberships/lead roles.
        await threat.NewCalculatePersonScoreAsync(personId, cancellationToken);
    }

    public async Task<List<FactionAgent>> GetAgentsAsync(string factionId, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.FactionAgents
            .Where(a => a.FactionId == factionId)
            .Include(a => a.Agent)
            .OrderByDescending(a => a.IsInvestigationLead)
            .ThenBy(a => a.Agent!.Codename)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<FactionAgent>> GetInvestigationLeadAsync(string factionId, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.FactionAgents
            .Where(a => a.FactionId == factionId && a.IsInvestigationLead)
            .Include(a => a.Agent)
            .OrderBy(a => a.Agent!.Codename)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<FactionAgent>> GetInvestigationLeadAsync(string factionId, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await Visibility.IsRecordVisibleAsync(db, nameof(Faction), factionId, scope, cancellationToken))
        {
            return [];
        }
        return await db.FactionAgents
            .Where(a => a.FactionId == factionId && a.IsInvestigationLead)
            .Include(a => a.Agent)
            .OrderBy(a => a.Agent!.Codename)
            .ToListAsync(cancellationToken);
    }

    public async Task AgentAllocateAsync(string factionId, string agentId, bool asInvestigationLead, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var faction = await db.Factions.FirstOrDefaultAsync(f => f.Id == factionId, cancellationToken)
            ?? throw new InvalidOperationException($"Fraktion '{factionId}' nicht gefunden.");
        await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(Faction), faction.Id, faction.SecrecyLevel, cancellationToken);
        await RequireLeadershipOrELAsync(db, factionId, actor, cancellationToken);
        // Only leadership may grant the investigation-lead flag.
        if (asInvestigationLead)
        {
            Permission.RequireLeadership(actor);
        }
        // same rule as the picker: a stale circuit must not allocate a team lead, partner or ex-agent
        if (!await db.Users.OnlySelectable().AnyAsync(u => u.Id == agentId, cancellationToken))
        {
            throw new InvalidOperationException("Der gewählte Agent wurde nicht gefunden oder ist nicht zuteilbar.");
        }
        if (await db.FactionAgents.AnyAsync(a => a.FactionId == factionId && a.AgentId == agentId, cancellationToken))
        {
            throw new InvalidOperationException("Dieser Agent ist der Fraktion bereits zugeteilt.");
        }

        db.FactionAgents.Add(new FactionAgent
        {
            FactionId = factionId,
            AgentId = agentId,
            IsInvestigationLead = asInvestigationLead,
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task AgentRemoveAsync(string allocationId, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var allocation = await db.FactionAgents.Include(a => a.Faction).FirstOrDefaultAsync(a => a.Id == allocationId, cancellationToken);
        if (allocation is null)
        {
            return;
        }
        if (allocation.Faction is { } allocFaction)
        {
            await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(Faction), allocFaction.Id, allocFaction.SecrecyLevel, cancellationToken);
        }
        await RequireLeadershipOrELAsync(db, allocation.FactionId, actor, cancellationToken);
        db.FactionAgents.Remove(allocation);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task InvestigationLeadSetAsync(string allocationId, bool @is, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        // Granting/revoking the investigation lead is leadership-only.
        Permission.RequireLeadership(actor);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var allocation = await db.FactionAgents.FirstOrDefaultAsync(a => a.Id == allocationId, cancellationToken)
            ?? throw new InvalidOperationException("Zuteilung nicht gefunden.");
        await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(Faction), allocation.FactionId, cancellationToken);
        allocation.IsInvestigationLead = @is;
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Throws unless the actor is leadership or an investigation lead of this faction.</summary>
    private static async Task RequireLeadershipOrELAsync(AppDbContext db, string factionId, ClaimsPrincipal actor, CancellationToken cancellationToken)
    {
        if (actor.IsLeadership())
        {
            return;
        }
        var agentId = actor.GetAgentId();
        var isEL = agentId is not null && await db.FactionAgents
            .AnyAsync(a => a.FactionId == factionId && a.AgentId == agentId && a.IsInvestigationLead, cancellationToken);
        if (!isEL)
        {
            throw new UnauthorizedAccessException(
                "Agents zuteilen oder entfernen dürfen nur die Führung oder ein Ermittlungsleiter dieser Akte.");
        }
    }

    public async Task<List<AuditLog>> GetHistoryAsync(string factionId, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await Visibility.IsRecordVisibleAsync(db, nameof(Faction), factionId, scope, cancellationToken))
        {
            return new();
        }
        var memberIds = await db.FactionMembers
            .Where(m => m.FactionId == factionId)
            .Select(m => m.Id)
            .ToListAsync(cancellationToken);
        var agentAllocationIds = await db.FactionAgents
            .Where(a => a.FactionId == factionId)
            .Select(a => a.Id)
            .ToListAsync(cancellationToken);

        // Manual relations touching this faction, including removed ones so their "removed" entry still shows.
        var relationIds = await db.Links
            .IgnoreQueryFilters()
            .Where(v => !v.Automatic
                && ((v.SourceType == nameof(Faction) && v.SourceId == factionId)
                 || (v.TargetType == nameof(Faction) && v.TargetId == factionId)))
            .Select(v => v.Id)
            .ToListAsync(cancellationToken);

        var ids = new HashSet<string>(memberIds) { factionId };
        ids.UnionWith(agentAllocationIds);
        ids.UnionWith(relationIds);
        var types = new[] { nameof(Faction), nameof(FactionMember), nameof(FactionAgent), nameof(Link), nameof(SapGrant) };

        // links may leak
        var hidden = await LogVisibility.HiddenAsync(db, scope, cancellationToken);
        return await db.AuditLogs.OnlyReadableHistory(db, hidden)
            .Where(a => types.Contains(a.EntityType) && ids.Contains(a.EntityId))
            .OrderByDescending(a => a.Timestamp)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<FactionPhoto>> GetPhotosAsync(string factionId, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        // Title image first, then by capture time.
        return await db.FactionPhotos
            .Where(f => f.FactionId == factionId)
            .OrderByDescending(f => f.IsTitleImage)
            .ThenBy(f => f.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<FactionPhoto?> GetPhotoWithFactionAsync(string photoId, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var photo = await db.FactionPhotos.Include(f => f.Faction).FirstOrDefaultAsync(f => f.Id == photoId, cancellationToken);
        if (photo?.Faction is null)
        {
            return null;
        }
        if (scope.PartnerAgency is { } agency)
        {
            // partners: parent visible AND (whole-record or this photo released)
            return await PartnerVisibility.IsChildVisibleToPartnerAsync(db, nameof(Faction), photo.FactionId, nameof(FactionPhoto), photoId, agency, scope.MeId, cancellationToken)
                ? photo
                : null;
        }
        return await RecordVisibility.CanSeeLoadedAsync(db, nameof(Faction), photo.FactionId, photo.Faction.SecrecyLevel,
            scope.Clearance, cancellationToken) ? photo : null;
    }

    public async Task<FactionPhoto> PhotoAddAsync(string factionId, Stream content, string originalName, string contentType, long size, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        if (!photoStorage.IsAllowedType(contentType))
        {
            throw new InvalidOperationException($"Dateityp '{contentType}' ist nicht erlaubt.");
        }
        // Enforce the size limit server-side, not just in the UI.
        if (size > photoStorage.MaxBytes)
        {
            throw new InvalidOperationException($"Datei zu groß (max. {photoStorage.MaxBytes / (1024 * 1024)} MB).");
        }

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        // Check existence and visibility before writing a file.
        var faction = await db.Factions.FirstOrDefaultAsync(f => f.Id == factionId, cancellationToken)
            ?? throw new InvalidOperationException($"Fraktion '{factionId}' nicht gefunden.");
        await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(Faction), faction.Id, faction.SecrecyLevel, cancellationToken);

        // The first photo becomes the title image automatically.
        var isFirst = !await db.FactionPhotos.AnyAsync(f => f.FactionId == factionId, cancellationToken);

        var fileName = await photoStorage.SaveAsync(content, contentType, cancellationToken);
        var photo = new FactionPhoto
        {
            FactionId = factionId,
            FileNameSaved = fileName,
            OriginalName = originalName,
            ContentType = contentType,
            SizeBytes = size,
            IsTitleImage = isFirst,
            CreatedAt = DateTime.UtcNow,
            CreatedById = actor.GetAgentId(),
        };
        db.FactionPhotos.Add(photo);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            // Remove the written file if the DB insert fails, to avoid an orphaned attachment.
            photoStorage.Delete(fileName);
            throw;
        }
        return photo;
    }

    public async Task PhotoRemoveAsync(string photoId, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var photo = await db.FactionPhotos.Include(f => f.Faction).FirstOrDefaultAsync(f => f.Id == photoId, cancellationToken);
        if (photo is null)
        {
            return;
        }
        if (photo.Faction is { } photoFaction)
        {
            await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(Faction), photoFaction.Id, photoFaction.SecrecyLevel, cancellationToken);
        }
        // The title image is the record's profile picture: hand it on instead of leaving the file blank.
        if (photo.IsTitleImage)
        {
            var remaining = await db.FactionPhotos
                .Where(f => f.FactionId == photo.FactionId && f.Id != photoId)
                .ToListAsync(cancellationToken);
            if (RecordAvatar.Successor(remaining) is { } successor)
            {
                successor.IsTitleImage = true;
            }
        }
        // Remove the DB record first, then the file, so a storage error leaves no record pointing at a missing file.
        db.FactionPhotos.Remove(photo);
        await db.SaveChangesAsync(cancellationToken);
        photoStorage.Delete(photo.FileNameSaved);
    }

    public async Task AsTitleImageSetAsync(string photoId, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var photo = await db.FactionPhotos.Include(f => f.Faction).FirstOrDefaultAsync(f => f.Id == photoId, cancellationToken)
            ?? throw new InvalidOperationException($"Foto '{photoId}' nicht gefunden.");
        if (photo.Faction is { } photoFaction)
        {
            await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(Faction), photoFaction.Id, photoFaction.SecrecyLevel, cancellationToken);
        }

        // Exactly one title image per faction: clear all siblings, mark this one.
        var siblings = await db.FactionPhotos.Where(f => f.FactionId == photo.FactionId).ToListAsync(cancellationToken);
        foreach (var g in siblings)
        {
            g.IsTitleImage = g.Id == photoId;
        }
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Detects rank renames (old to new designation) by stable rank id; only actual changes count.</summary>
    private static Dictionary<string, string> RankRenamesDetect(IEnumerable<FactionRank> existing, IEnumerable<RankInput> input)
    {
        var oldById = existing.ToDictionary(r => r.Id, r => r.Designation);
        var renames = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var ri in input)
        {
            if (string.IsNullOrWhiteSpace(ri.Id) || !oldById.TryGetValue(ri.Id, out var oldName))
            {
                continue;
            }
            var newName = ri.Designation?.Trim();
            if (!string.IsNullOrWhiteSpace(newName) && !string.Equals(oldName, newName, StringComparison.Ordinal))
            {
                renames[oldName] = newName;
            }
        }
        return renames;
    }

    /// <summary>Order-independent snapshot of the three stock lists, so an unrelated master-data edit does not refresh the stock stamp.</summary>
    private static List<string> StockSnapshot(Faction faction)
        => faction.WeaponStock.Select(w => $"W|{w.Designation}|{w.Quantity}")
            .Concat(faction.Inventory.Select(l => $"L|{l.Designation}|{l.Quantity}"))
            .OrderBy(x => x, StringComparer.Ordinal)
            .ToList();

    /// <summary>Brings the ranks in line with the form; a rank matched by id or name keeps its row.</summary>
    private static void RanksApply(AppDbContext db, Faction faction, FactionInput input)
    {
        var open = faction.Ranks.ToList();
        var wanted = input.Ranks.Where(r => !string.IsNullOrWhiteSpace(r.Designation)).ToList();
        var matches = wanted.ToDictionary(r => r, r => Take(o => o.Id == r.Id));
        foreach (var rank in wanted)
        {
            matches[rank] ??= Take(o => o.Designation == rank.Designation.Trim());
        }
        foreach (var gone in open)
        {
            faction.Ranks.Remove(gone);
            db.FactionRanks.Remove(gone);
        }
        for (var i = 0; i < wanted.Count; i++)
        {
            var name = wanted[i].Designation.Trim();
            if (matches[wanted[i]] is { } row)
            {
                row.Designation = name;
                row.Order = i;
            }
            else
            {
                faction.Ranks.Add(new FactionRank { FactionId = faction.Id, Designation = name, Order = i });
            }
        }

        FactionRank? Take(Func<FactionRank, bool> match)
        {
            var row = open.FirstOrDefault(match);
            if (row is not null)
            {
                open.Remove(row);
            }
            return row;
        }
    }

    private static void WeaponStockMap(Faction faction, FactionInput input)
        => faction.WeaponStock = input.WeaponStock
            .Where(w => !string.IsNullOrWhiteSpace(w.Designation))
            .Select(w => new FactionWeaponStock { FactionId = faction.Id, Designation = w.Designation.Trim(), Quantity = w.Quantity.TrimToNull() })
            .ToList();

    private static void InventoryMap(Faction faction, FactionInput input)
        => faction.Inventory = input.Inventory
            .Where(l => !string.IsNullOrWhiteSpace(l.Designation))
            .Select(l => new FactionInventory { FactionId = faction.Id, Designation = l.Designation.Trim(), Quantity = l.Quantity.TrimToNull() })
            .ToList();

    /// <summary>Stages stock designations into the shared suggestion catalog; classified factions are excluded, staged within the caller's SaveChanges.</summary>
    private async Task SuggestionsStageAsync(AppDbContext db, Faction faction, CancellationToken cancellationToken)
    {
        if (DocumentClassificationRules.IsRestricted(faction.SecrecyLevel))
        {
            return;
        }
        if (!string.IsNullOrWhiteSpace(faction.Kind))
        {
            await suggestion.StageAsync(db, SuggestionType.Kind, new[] { faction.Kind }, cancellationToken);
        }
        await suggestion.StageAsync(db, SuggestionType.Weapon, faction.WeaponStock.Select(w => w.Designation), cancellationToken);
        await suggestion.StageAsync(db, SuggestionType.Inventory, faction.Inventory.Select(l => l.Designation), cancellationToken);
    }

    /// <summary>Syncs the person's automatic faction-colleague links: a link exists iff two people share at least one faction. Called after every membership change.</summary>
    private static async Task FactionColleaguesSyncAsync(AppDbContext db, string personId, CancellationToken cancellationToken)
    {
        var myFactions = await db.FactionMembers
            .Where(m => m.PersonId == personId)
            .Select(m => m.FactionId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var should = myFactions.Count == 0
            ? new List<string>()
            : await db.FactionMembers
                .Where(m => myFactions.Contains(m.FactionId) && m.PersonId != personId)
                .Select(m => m.PersonId)
                .Distinct()
                .ToListAsync(cancellationToken);

        await ColleaguesSync.SyncAsync(db, personId, ColleaguesSync.FactionColleague, should, cancellationToken);
    }

    /// <summary>Ends the person's active memberships in other factions; factions the actor may not see are left alone. Returns the ended faction ids.</summary>
    private static async Task<List<string>> OtherFactionMembershipsEndAsync(
        AppDbContext db, string personId, string keepFactionId, ClaimsPrincipal actor, CancellationToken cancellationToken)
    {
        var others = await db.FactionMembers
            .Include(m => m.Faction)
            .Where(m => m.PersonId == personId && m.FactionId != keepFactionId)
            .ToListAsync(cancellationToken);
        var seen = await RecordVisibility.VisibleLoadedIdsAsync(db, nameof(Faction),
            others.Where(m => m.Faction is not null).Select(m => (m.FactionId, m.Faction!.SecrecyLevel)),
            ClearanceScope.From(actor), cancellationToken);

        var endedFactionIds = new List<string>();
        foreach (var membership in others)
        {
            if (membership.Faction is null || membership.Faction.IsDeleted || !seen.Contains(membership.FactionId))
            {
                continue;
            }
            // interceptor rewrites Remove to soft-delete, so the old membership stays as history
            db.FactionMembers.Remove(membership);
            endedFactionIds.Add(membership.FactionId);
        }
        return endedFactionIds;
    }
}
