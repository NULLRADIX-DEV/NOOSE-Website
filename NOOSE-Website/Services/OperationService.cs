using System.Linq.Expressions;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Operations;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Infrastructure.Audit;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Records;
using NOOSE_Website.Services.Lists;
using NOOSE_Website.Models.Operations;

namespace NOOSE_Website.Services;

/// <inheritdoc cref="IOperationService" />
public class OperationService(
    IDbContextFactory<AppDbContext> dbFactory, ICaseNumberService caseNumber, IProfileSuggestionService suggestion,
    INotificationService notifications, IRecencyService recency, IMemoryCache cache, ISapGrantService sapGrants,
    IThreatScoreService? threat = null) : IOperationService
{
    private static string MentionScope(Operation o)
        => MentionNotify.Scope(o.Expiry, o.Result, o.Remarks, o.Legitimation, o.InvolvedAgencies, o.Evidence);

    // the form speaks local time, the column UTC
    private static DateTime? ToUtc(DateTime? local) => local?.ToUniversalTime();

    public async Task<List<Operation>> GetListAsync(ViewerScope scope, ArchiveFilter filter = ArchiveFilter.Active,
        CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await VisibleOperations(db, scope)
            .Apply(filter)
            .OrderByDescending(o => o.ModifiedAt ?? o.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<OperationListItem>> GetListWithAgentsAsync(ViewerScope scope,
        ArchiveFilter filter = ArchiveFilter.Active, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var operations = await VisibleOperations(db, scope)
            .Apply(filter)
            .OrderByDescending(o => o.ModifiedAt ?? o.CreatedAt)
            .ToListAsync(cancellationToken);
        // agents are internal-only
        if (scope.IsPartner || operations.Count == 0)
        {
            return operations.Select(o => new OperationListItem(o, [])).ToList();
        }
        var ids = operations.Select(o => o.Id).ToList();
        var allocations = await db.OperationAgents
            .Where(a => ids.Contains(a.OperationId))
            .Select(a => new { a.OperationId, a.AgentId, Codename = a.Agent != null ? a.Agent.Codename : null, a.IsInvestigationLead })
            .ToListAsync(cancellationToken);
        var byOperation = allocations
            .GroupBy(a => a.OperationId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<OperationListAgent>)g
                .Select(a => new OperationListAgent(a.AgentId,
                    string.IsNullOrWhiteSpace(a.Codename) ? "?" : a.Codename.Trim(), a.IsInvestigationLead))
                .OrderByDescending(a => a.IsInvestigationLead)
                .ThenBy(a => a.Codename, StringComparer.OrdinalIgnoreCase)
                .ToList());
        return operations
            .Select(o => new OperationListItem(o, byOperation.TryGetValue(o.Id, out var agents) ? agents : []))
            .ToList();
    }

    public async Task<ListPage<OperationListRow>> GetPageAsync(OperationListQuery query, ViewerScope scope,
        CancellationToken cancellationToken = default)
    {
        var cutoffs = await CutoffsAsync(DateTime.UtcNow, cancellationToken);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var ordered = ListQuery(db, query, scope, cutoffs, await RealNameHitsAsync(query, scope, cancellationToken));
        var total = await ordered.CountAsync(cancellationToken);
        var rows = await Project(ordered.Skip(query.Request.Skip).Take(ListRequest.Clamp(query.Request.PageSize)))
            .ToListAsync(cancellationToken);
        return new ListPage<OperationListRow>(await ToRowsAsync(db, rows, scope, cutoffs, cancellationToken), total);
    }

    public async Task<IReadOnlyList<OperationListRow>> GetExportAsync(OperationListQuery query, ViewerScope scope,
        CancellationToken cancellationToken = default)
    {
        var cutoffs = await CutoffsAsync(DateTime.UtcNow, cancellationToken);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var hits = await RealNameHitsAsync(query, scope, cancellationToken);
        var rows = await Project(ListQuery(db, query, scope, cutoffs, hits)).ToListAsync(cancellationToken);
        return await ToRowsAsync(db, rows, scope, cutoffs, cancellationToken);
    }

    private async Task<IReadOnlyCollection<string>> RealNameHitsAsync(OperationListQuery query,
        ViewerScope scope, CancellationToken cancellationToken)
    {
        var text = query.Request.Search?.Trim();
        if (scope.IsPartner || string.IsNullOrEmpty(text) || !RealNameScope.For(scope).Regular)
        {
            return [];
        }
        var names = await AgentRealNames.LoadCachedAsync(cache, dbFactory, RealNameScope.For(scope), cancellationToken);
        return names.Where(n => AgentRealNames.Matches(n.Value, text)).Select(n => n.Key).ToList();
    }

    private async Task<RecencyCutoffs> CutoffsAsync(DateTime now, CancellationToken cancellationToken)
    {
        var settings = await recency.GetSettingsAsync(nameof(Operation), cancellationToken);
        return RecencyCutoffs.From(settings, false, now);
    }

    /// <summary>Filtered, searched and ordered operation query of one list request.</summary>
    public static IOrderedQueryable<Operation> ListQuery(AppDbContext db, OperationListQuery q, ViewerScope scope,
        RecencyCutoffs cutoffs, IReadOnlyCollection<string> realNameHits)
    {
        var level = ComputedColumns.RecencyLevelOf<Operation>(cutoffs, o => o.ModifiedAt ?? o.CreatedAt,
            o => o.AgingDisabled, o => o.IsArchived);
        // internal only
        var partner = scope.IsPartner;
        var map = new ListSortMap<Operation>()
            .Add("aktenzeichen", o => o.CaseNumber)
            .Add("titel", o => o.Title)
            .Add("agenten", o => partner ? "" : db.OperationAgents.Where(a => a.OperationId == o.Id)
                .OrderByDescending(a => a.IsInvestigationLead).ThenBy(a => a.Agent!.Codename).ThenBy(a => a.Id)
                .Select(a => (a.Agent!.Codename ?? "?") + (a.IsInvestigationLead ? " (EL)" : ""))
                .FirstOrDefault() ?? "")
            .Add("typ", o => o.Type ?? "")
            .Add("status", o => o.Status)
            .Add("beginn", o => o.Start)
            .Add("einstufung", o => o.Classification)
            .Add("verschluss", o => o.SecrecyLevel)
            .Add("aktualitaet", level)
            .Add("zuletzt", o => o.ModifiedAt ?? o.CreatedAt)
            // planned and running first
            .Add("phase", o => o.Status == OperationStatus.Planned || o.Status == OperationStatus.Running ? 0 : 1)
            .Add("datum", o => o.Start ?? o.ModifiedAt ?? o.CreatedAt);

        var operations = VisibleOperations(db, scope).Apply(q.Archive).AsNoTracking();
        if (q.Secrecy is { } secrecy)
        {
            operations = operations.Where(o => o.SecrecyLevel == secrecy);
        }
        if (q.Status is { } status)
        {
            operations = operations.Where(o => o.Status == status);
        }
        if (q.Phase is { } phase)
        {
            var open = phase == OperationPhase.Open;
            operations = operations.Where(o => (o.Status == OperationStatus.Planned || o.Status == OperationStatus.Running) == open);
        }
        if (q.MineAgentId is { } mine)
        {
            operations = operations.Where(o => !partner && db.OperationAgents.Any(a => a.OperationId == o.Id && a.AgentId == mine));
        }
        if (q.Classification is { } classification)
        {
            operations = operations.Where(o => o.Classification == classification);
        }
        if (q.Recency is { } wanted)
        {
            operations = operations.Where(ComputedColumns.Is(level, wanted));
        }
        if (ListSearch.Pattern(q.Request.Search) is { } pattern)
        {
            operations = operations.Where(o => EF.Functions.Like(o.Title, pattern, ListSearch.Escape)
                || EF.Functions.Like(o.CaseNumber, pattern, ListSearch.Escape)
                || (o.Type != null && EF.Functions.Like(o.Type, pattern, ListSearch.Escape))
                || (o.Location != null && EF.Functions.Like(o.Location, pattern, ListSearch.Escape))
                || (!partner && db.OperationAgents.Any(a => a.OperationId == o.Id
                    && (EF.Functions.Like(a.Agent!.Codename, pattern, ListSearch.Escape)
                        || realNameHits.Contains(a.AgentId)))));
        }

        return (IOrderedQueryable<Operation>)map.Apply(operations, q.Request.Sorts, o => o.Id, o => o.ModifiedAt ?? o.CreatedAt);
    }

    /// <summary>Row projection without long text columns.</summary>
    public static IQueryable<OperationListRaw> Project(IQueryable<Operation> operations)
        => operations.Select(o => new OperationListRaw(o.Id, o.CaseNumber, o.Title, o.Type ?? "", o.Status, o.Start,
            o.Classification, o.SecrecyLevel, o.IsArchived, o.AgingDisabled, o.ModifiedAt ?? o.CreatedAt, o.Location));

    private static async Task<IReadOnlyList<OperationListRow>> ToRowsAsync(AppDbContext db, List<OperationListRaw> rows,
        ViewerScope scope, RecencyCutoffs cutoffs, CancellationToken cancellationToken)
    {
        var agents = new Dictionary<string, List<OperationListAgent>>();
        if (!scope.IsPartner)
        {
            foreach (var chunk in rows.Select(r => r.Id).Chunk(1000))
            {
                var found = await db.OperationAgents.AsNoTracking()
                    .Where(a => chunk.Contains(a.OperationId))
                    .Select(a => new { a.OperationId, a.AgentId, Codename = a.Agent != null ? a.Agent.Codename : null, a.IsInvestigationLead })
                    .ToListAsync(cancellationToken);
                foreach (var a in found)
                {
                    if (!agents.TryGetValue(a.OperationId, out var list))
                    {
                        agents[a.OperationId] = list = [];
                    }
                    list.Add(new OperationListAgent(a.AgentId,
                        string.IsNullOrWhiteSpace(a.Codename) ? "?" : a.Codename.Trim(), a.IsInvestigationLead));
                }
            }
        }

        return rows.Select(r => new OperationListRow(r.Id, r.CaseNumber, r.Title,
            agents.TryGetValue(r.Id, out var list)
                ? list.OrderByDescending(a => a.IsInvestigationLead)
                    .ThenBy(a => a.Codename, StringComparer.OrdinalIgnoreCase).ToList()
                : [],
            r.Type, r.Status, r.Start, r.Classification, r.SecrecyLevel, r.IsArchived,
            cutoffs.LevelOf(r.AgingDisabled, r.IsArchived, r.Reference), r.Reference, r.Location)).ToList();
    }

    public sealed record OperationListRaw(string Id, string CaseNumber, string Title, string Type,
        OperationStatus Status, DateTime? Start, Classification Classification, DocumentClassification SecrecyLevel,
        bool IsArchived, bool AgingDisabled, DateTime Reference, string? Location);

    public async Task<Operation?> GetDetailAsync(string id, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var operation = await db.Operations.FirstOrDefaultAsync(o => o.Id == id, cancellationToken);
        if (operation is null || !await Visibility.IsRecordVisibleAsync(db, nameof(Operation), id, scope, cancellationToken))
        {
            return null;
        }
        return operation;
    }

    public async Task<Operation?> GetHeadAsync(string id, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await Visibility.IsRecordVisibleAsync(db, nameof(Operation), id, scope, cancellationToken))
        {
            return null;
        }
        return await HeadProjection(db.Operations.Where(o => o.Id == id)).FirstOrDefaultAsync(cancellationToken);
    }

    /// <summary>Head columns of an operation; no long text.</summary>
    public static IQueryable<Operation> HeadProjection(IQueryable<Operation> operations) => operations.AsNoTracking()
        .Select(o => new Operation
        {
            Id = o.Id,
            CaseNumber = o.CaseNumber,
            Title = o.Title,
            Type = o.Type,
            Status = o.Status,
            Location = o.Location,
            Start = o.Start,
            End = o.End,
            Classification = o.Classification,
            SecrecyLevel = o.SecrecyLevel,
            AgingDisabled = o.AgingDisabled,
            CreatedAt = o.CreatedAt,
            CreatedById = o.CreatedById,
            ModifiedAt = o.ModifiedAt,
            ModifiedById = o.ModifiedById,
            IsDeleted = o.IsDeleted,
            DeletedAt = o.DeletedAt,
            DeletedById = o.DeletedById,
            IsArchived = o.IsArchived,
            ArchivedAt = o.ArchivedAt,
            ArchivedById = o.ArchivedById,
            ArchiveReason = o.ArchiveReason,
        });

    public async Task<OperationBody?> GetBodyAsync(string id, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await Visibility.IsRecordVisibleAsync(db, nameof(Operation), id, scope, cancellationToken))
        {
            return null;
        }
        return await BodyProjection(db.Operations.Where(o => o.Id == id)).FirstOrDefaultAsync(cancellationToken);
    }

    /// <summary>The long-text columns of an operation.</summary>
    public static IQueryable<OperationBody> BodyProjection(IQueryable<Operation> operations) => operations.AsNoTracking()
        .Select(o => new OperationBody(o.Expiry, o.Result, o.Remarks, o.Legitimation, o.InvolvedAgencies, o.Evidence));

    public async Task<List<Operation>> GetTrashAsync(ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Operations.IgnoreQueryFilters()
            .Where(o => o.IsDeleted)
            .OnlyVisible(db, scope)
            .OrderByDescending(o => o.DeletedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<Operation>> SearchAsync(string? searchText, ViewerScope scope, int max = 20, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        // a picker must not offer a record that was filed away
        var query = db.Operations.OnlyActive().OnlyVisible(db, scope);

        var s = searchText?.Trim();
        if (!string.IsNullOrEmpty(s))
        {
            query = query.Where(o => o.Title.Contains(s) || o.CaseNumber.Contains(s));
        }

        return await query
            .OrderBy(o => o.Title)
            .Take(max)
            .ToListAsync(cancellationToken);
    }

    public async Task<Operation> CreateAsync(OperationInput input, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        ClassificationHelper.CheckRankGate(input.Classification, actor);
        Permission.RequireMayAssignClassification(actor, input.SecrecyLevel);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);

        var operation = new Operation
        {
            CaseNumber = await caseNumber.NextAsync(db, "OP", cancellationToken),
            Title = input.Title.Trim(),
            Type = input.Type.TrimToNull(),
            Status = input.Status,
            Location = input.Location.TrimToNull(),
            Start = ToUtc(input.Start),
            End = ToUtc(input.End),
            Expiry = input.Expiry.TrimToNull(),
            Result = input.Result.TrimToNull(),
            Remarks = input.Remarks.TrimToNull(),
            Legitimation = input.Legitimation.TrimToNull(),
            InvolvedAgencies = input.InvolvedAgencies.TrimToNull(),
            Evidence = input.Evidence.TrimToNull(),
            Classification = input.Classification,
            SecrecyLevel = input.SecrecyLevel
                ?? await DefaultClearance.ForNewAsync(db, nameof(Operation), actor, cancellationToken: cancellationToken),
        };

        if (input.Classification != Classification.Unknown)
        {
            db.ClassificationHistory.Add(ClassificationHelper.Entry(nameof(Operation), operation.Id, input.Classification, input.ClassificationJustification, actor));
        }

        await SuggestionsStageAsync(db, DocumentClassificationRules.IsRestricted(operation.SecrecyLevel), input.Type, cancellationToken);

        db.Operations.Add(operation);
        await sapGrants.SetInSaveAsync(db, nameof(Operation), operation.Id, operation.SecrecyLevel, input.SapAgentIds, actor, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        // creator auto-assigned as investigation lead (ensures at least one)
        var creatorId = actor.GetAgentId();
        if (creatorId is not null)
        {
            db.OperationAgents.Add(new OperationAgent
            {
                OperationId = operation.Id,
                AgentId = creatorId,
                IsInvestigationLead = true,
            });
            await db.SaveChangesAsync(cancellationToken);
        }

        await tx.CommitAsync(cancellationToken);

        await MentionNotify.DeltaAsync(notifications, null, MentionScope(operation), "einer Operation",
            nameof(Operation), operation.Id, actor, cancellationToken);
        return operation;
    }

    public async Task RefreshAsync(string id, OperationInput input, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var operation = await LoadWritableAsync(db, id, actor, cancellationToken);
        await ApplyAsync(db, operation, input, actor, cancellationToken);
    }

    public Task<FieldPatchResult<OperationField>> PatchFieldAsync(string id, FieldPatch<OperationField> patch,
        string? secrecyReason, ClaimsPrincipal actor, IReadOnlyList<string>? sapAgentIds = null,
        CancellationToken cancellationToken = default)
        => ApplyChangesAsync(id, [patch], secrecyReason, sapAgentIds, actor, cancellationToken);

    public async Task<FieldPatchResult<OperationField>> RefreshAsync(string id, OperationInput input, OperationInput loaded,
        ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);

        var patches = FieldPatches.Diff(OperationFieldFormat.All, f => OperationFieldFormat.Of(f, loaded), f => OperationFieldFormat.Of(f, input));
        // untouched list stays
        var sapAgentIds = FieldPatches.ChangedSapList(input.SapAgentIds, loaded.SapAgentIds);
        FieldPatches.CarryLevel(patches, OperationField.SecrecyLevel, OperationFieldFormat.Of(OperationField.SecrecyLevel, input), sapAgentIds);
        return patches.Count == 0
            ? FieldPatchResult<OperationField>.Ok
            : await ApplyChangesAsync(id, patches, input.SecrecyReason, sapAgentIds, actor, cancellationToken);
    }

    // all or nothing
    private async Task<FieldPatchResult<OperationField>> ApplyChangesAsync(string id,
        IReadOnlyList<FieldPatch<OperationField>> patches, string? secrecyReason, IReadOnlyList<string>? sapAgentIds,
        ClaimsPrincipal actor, CancellationToken cancellationToken)
    {
        Permission.RequireWriteAccess(actor);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var operation = await LoadWritableAsync(db, id, actor, cancellationToken);

        var conflicts = FieldPatches.Conflicts(patches, f => OperationFieldFormat.Of(f, operation));
        if (conflicts.Count > 0)
        {
            return new FieldPatchResult<OperationField>(conflicts);
        }

        var input = OperationInput.From(operation);
        foreach (var patch in patches)
        {
            OperationFieldFormat.Set(input, patch.Field, patch.Value);
        }
        input.SecrecyReason = secrecyReason;
        input.SapAgentIds = sapAgentIds;
        await ApplyAsync(db, operation, input, actor, cancellationToken);
        return FieldPatchResult<OperationField>.Ok;
    }

    private static async Task<Operation> LoadWritableAsync(AppDbContext db, string id, ClaimsPrincipal actor,
        CancellationToken cancellationToken)
    {
        var operation = await db.Operations.FirstOrDefaultAsync(o => o.Id == id, cancellationToken)
            ?? throw new InvalidOperationException($"Operation '{id}' nicht gefunden.");

        await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(Operation), operation.Id, operation.SecrecyLevel, cancellationToken);
        return operation;
    }

    private async Task ApplyAsync(AppDbContext db, Operation operation, OperationInput input, ClaimsPrincipal actor,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(input.Title))
        {
            throw new ArgumentException("Titel darf nicht leer sein.");
        }

        var id = operation.Id;
        var oldMentions = MentionScope(operation);
        var oldHeat = (operation.Status, operation.Type, operation.Start);
        operation.Title = input.Title.Trim();
        operation.Type = input.Type.TrimToNull();
        operation.Status = input.Status;
        operation.Location = input.Location.TrimToNull();
        operation.Start = ToUtc(input.Start);
        operation.End = ToUtc(input.End);
        operation.Expiry = input.Expiry.TrimToNull();
        operation.Result = input.Result.TrimToNull();
        operation.Remarks = input.Remarks.TrimToNull();
        operation.Legitimation = input.Legitimation.TrimToNull();
        operation.InvolvedAgencies = input.InvolvedAgencies.TrimToNull();
        operation.Evidence = input.Evidence.TrimToNull();
        var level = input.SecrecyLevel ?? operation.SecrecyLevel;
        Permission.RequireMayAssignClassification(actor, operation.SecrecyLevel, level);
        CriticalChange.NoteSecrecy(db, nameof(Operation), id, operation.SecrecyLevel, level, input.SecrecyReason, actor);
        operation.SecrecyLevel = level;

        await SuggestionsStageAsync(db, DocumentClassificationRules.IsRestricted(operation.SecrecyLevel), input.Type, cancellationToken);
        await sapGrants.SetInSaveAsync(db, nameof(Operation), id, level, input.SapAgentIds, actor, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        if (oldHeat != (operation.Status, operation.Type, operation.Start))
        {
            await FactionsTouchedAsync(db, operation, cancellationToken);
        }

        await MentionNotify.DeltaAsync(notifications, oldMentions, MentionScope(operation), "einer Operation",
            nameof(Operation), operation.Id, actor, cancellationToken);
    }

    public async Task DeleteAsync(string id, string reason, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);
        Permission.RequireLeadership(actor);
        var note = CriticalChange.RequireDeletionReason(reason);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var operation = await db.Operations.FirstOrDefaultAsync(o => o.Id == id, cancellationToken)
            ?? throw new InvalidOperationException($"Operation '{id}' nicht gefunden.");
        await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(Operation), operation.Id, operation.SecrecyLevel, cancellationToken);
        db.Operations.Remove(operation);
        CriticalChange.NoteDeletion(db, nameof(Operation), id, note, actor);
        await db.SaveChangesAsync(cancellationToken);
        await FactionsTouchedAsync(db, operation, cancellationToken, stamp: false);
    }

    public async Task RestoreAsync(string id, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);
        Permission.RequireLeadership(actor);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var operation = await db.Operations.IgnoreQueryFilters()
            .FirstOrDefaultAsync(o => o.Id == id, cancellationToken)
            ?? throw new InvalidOperationException($"Operation '{id}' nicht gefunden.");
        await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(Operation), operation.Id, operation.SecrecyLevel, cancellationToken);

        operation.IsDeleted = false;
        operation.DeletedAt = null;
        operation.DeletedById = null;
        await db.SaveChangesAsync(cancellationToken);
        await FactionsTouchedAsync(db, operation, cancellationToken, stamp: false);
    }

    public async Task<List<Operation>> GetLinkedAsync(string type, string id, ViewerScope scope,
        CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var ids = await OperationLinks.OperationIdsFor(db, type, id).Distinct().ToListAsync(cancellationToken);
        if (ids.Count == 0)
        {
            return new();
        }
        var rows = await VisibleOperations(db, scope)
            .Where(o => ids.Contains(o.Id))
            .ToListAsync(cancellationToken);
        return rows.OrderByDescending(OperationLinks.When).ToList();
    }

    /// <summary>A deployment is part of its factions' heat and activity freshness; a change there touches both.</summary>
    private async Task FactionsTouchedAsync(AppDbContext db, Operation operation, CancellationToken cancellationToken,
        bool stamp = true)
    {
        var factionIds = await OperationLinks.FactionIdsAsync(db, operation.Id, cancellationToken);
        if (factionIds.Count == 0)
        {
            return;
        }
        if (stamp && OperationLinks.Counts(operation.Status))
        {
            await FactionRecency.StampAsync(db, factionIds, FactionRecencyFacet.Activities, cancellationToken);
        }
        if (threat is null)
        {
            return;
        }
        foreach (var factionId in factionIds)
        {
            try
            {
                await threat.NewCalculateAsync(factionId, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch { /* best effort: the record change stands */ }
        }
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
        if (!await Visibility.IsRecordVisibleAsync(db, nameof(Operation), id, ViewerScope.From(actor), cancellationToken))
        {
            throw new UnauthorizedAccessException("Diese Akte ist für dich nicht zugänglich.");
        }
        if (!await RecordArchive.SetArchivedAsync<Operation>(db, id, archived, reason, actor, cancellationToken))
        {
            return;
        }
        // ExecuteUpdate bypasses the audit interceptor, so the row is written by hand
        var note = archived && !string.IsNullOrWhiteSpace(reason)
            ? ManualAudit.Change("Archivgrund", null, reason.Trim())
            : null;
        db.AuditLogs.Add(ManualAudit.Row(nameof(Operation), id,
            archived ? AuditAction.Archived : AuditAction.Unarchived, actor, note));
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task ClassificationSetAsync(string id, Classification @new, string? justification, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);
        ClassificationHelper.CheckRankGate(@new, actor);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var operation = await db.Operations.FirstOrDefaultAsync(o => o.Id == id, cancellationToken)
            ?? throw new InvalidOperationException($"Operation '{id}' nicht gefunden.");

        await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(Operation), operation.Id, operation.SecrecyLevel, cancellationToken);

        CriticalChange.NoteDowngrade(db, nameof(Operation), id, operation.Classification, @new, justification, actor);
        operation.Classification = @new;
        db.ClassificationHistory.Add(ClassificationHelper.Entry(nameof(Operation), id, @new, justification, actor));
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<List<ClassificationHistory>> GetClassificationHistoryAsync(string id, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await ClassificationHelper.HistoryAsync(db, nameof(Operation), id, scope, cancellationToken);
    }

    // scope-filtered operation query
    private static IQueryable<Operation> VisibleOperations(AppDbContext db, ViewerScope scope)
        => scope.PartnerAgency is { } agency
            ? db.Operations.OnlyPartnerVisible(db, agency, scope.MeId)
            : db.Operations.OnlyVisible(db, scope);

    public async Task<List<OperationAgent>> GetAgentsAsync(string operationId, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.OperationAgents
            .Where(a => a.OperationId == operationId)
            .Include(a => a.Agent)
            .OrderByDescending(a => a.IsInvestigationLead)
            .ThenBy(a => a.Agent!.Codename)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<OperationAgent>> GetInvestigationLeadAsync(string operationId, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.OperationAgents
            .Where(a => a.OperationId == operationId && a.IsInvestigationLead)
            .Include(a => a.Agent)
            .OrderBy(a => a.Agent!.Codename)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<OperationAgent>> GetInvestigationLeadAsync(string operationId, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await Visibility.IsRecordVisibleAsync(db, nameof(Operation), operationId, scope, cancellationToken))
        {
            return [];
        }
        return await db.OperationAgents
            .Where(a => a.OperationId == operationId && a.IsInvestigationLead)
            .Include(a => a.Agent)
            .OrderBy(a => a.Agent!.Codename)
            .ToListAsync(cancellationToken);
    }

    public async Task AgentAllocateAsync(string operationId, string agentId, bool asInvestigationLead, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var operation = await db.Operations.FirstOrDefaultAsync(o => o.Id == operationId, cancellationToken)
            ?? throw new InvalidOperationException($"Operation '{operationId}' nicht gefunden.");
        await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(Operation), operation.Id, operation.SecrecyLevel, cancellationToken);
        await RequireLeadershipOrELAsync(db, operationId, actor, cancellationToken);
        // only leadership may grant the lead flag
        if (asInvestigationLead)
        {
            Permission.RequireLeadership(actor);
        }
        // same rule as the picker: a stale circuit must not allocate a team lead, partner or ex-agent
        if (!await db.Users.OnlySelectable().AnyAsync(u => u.Id == agentId, cancellationToken))
        {
            throw new InvalidOperationException("Der gewählte Agent wurde nicht gefunden oder ist nicht zuteilbar.");
        }
        if (await db.OperationAgents.AnyAsync(a => a.OperationId == operationId && a.AgentId == agentId, cancellationToken))
        {
            throw new InvalidOperationException("Dieser Agent ist der Operation bereits zugeteilt.");
        }

        db.OperationAgents.Add(new OperationAgent
        {
            OperationId = operationId,
            AgentId = agentId,
            IsInvestigationLead = asInvestigationLead,
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task AgentRemoveAsync(string allocationId, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var allocation = await db.OperationAgents.Include(a => a.Operation).FirstOrDefaultAsync(a => a.Id == allocationId, cancellationToken);
        if (allocation is null)
        {
            return;
        }
        if (allocation.Operation is { } allocOperation)
        {
            await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(Operation), allocOperation.Id, allocOperation.SecrecyLevel, cancellationToken);
        }
        await RequireLeadershipOrELAsync(db, allocation.OperationId, actor, cancellationToken);
        db.OperationAgents.Remove(allocation);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task InvestigationLeadSetAsync(string allocationId, bool @is, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        // leadership-only
        Permission.RequireLeadership(actor);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var allocation = await db.OperationAgents.FirstOrDefaultAsync(a => a.Id == allocationId, cancellationToken)
            ?? throw new InvalidOperationException("Zuteilung nicht gefunden.");
        await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(Operation), allocation.OperationId, cancellationToken);
        allocation.IsInvestigationLead = @is;
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Throws unless the actor is leadership or an investigation lead of this operation.</summary>
    private static async Task RequireLeadershipOrELAsync(AppDbContext db, string operationId, ClaimsPrincipal actor, CancellationToken cancellationToken)
    {
        if (actor.IsLeadership())
        {
            return;
        }
        var agentId = actor.GetAgentId();
        var isEL = agentId is not null && await db.OperationAgents
            .AnyAsync(a => a.OperationId == operationId && a.AgentId == agentId && a.IsInvestigationLead, cancellationToken);
        if (!isEL)
        {
            throw new UnauthorizedAccessException(
                "Agents zuteilen oder entfernen dürfen nur die Führung oder ein Ermittlungsleiter dieser Akte.");
        }
    }

    public async Task<List<AuditLog>> GetHistoryAsync(string operationId, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await Visibility.IsRecordVisibleAsync(db, nameof(Operation), operationId, scope, cancellationToken))
        {
            return new();
        }
        var agentAllocationIds = await db.OperationAgents
            .Where(a => a.OperationId == operationId)
            .Select(a => a.Id)
            .ToListAsync(cancellationToken);

        // manual links touching this operation, including removed ones so their delete entry shows
        var relationIds = await db.Links
            .IgnoreQueryFilters()
            .Where(v => !v.Automatic
                && ((v.SourceType == nameof(Operation) && v.SourceId == operationId)
                 || (v.TargetType == nameof(Operation) && v.TargetId == operationId)))
            .Select(v => v.Id)
            .ToListAsync(cancellationToken);

        var ids = new HashSet<string> { operationId };
        ids.UnionWith(agentAllocationIds);
        ids.UnionWith(relationIds);
        var types = new List<string> { nameof(Operation), nameof(OperationAgent), nameof(Link), nameof(SapGrant) };
        // never for partners
        if (!scope.IsPartner)
        {
            ids.UnionWith(await EvidenceIdsAsync(db, operationId, cancellationToken));
            types.AddRange([nameof(OperationEvidenceProtocol), nameof(OperationEvidenceLine), nameof(OperationEvidencePhoto)]);
        }

        // links may leak
        var hidden = await LogVisibility.HiddenAsync(db, scope, cancellationToken);
        return await db.AuditLogs.OnlyReadableHistory(db, hidden)
            .Where(a => types.Contains(a.EntityType) && ids.Contains(a.EntityId))
            .OrderByDescending(a => a.Timestamp)
            .ToListAsync(cancellationToken);
    }

    /// <summary>Ids of the evidence protocols with their items and pictures, removed ones included.</summary>
    private static async Task<List<string>> EvidenceIdsAsync(AppDbContext db, string operationId, CancellationToken cancellationToken)
    {
        var protocols = await db.OperationEvidenceProtocols.IgnoreQueryFilters()
            .Where(p => p.OperationId == operationId).Select(p => p.Id).ToListAsync(cancellationToken);
        if (protocols.Count == 0)
        {
            return protocols;
        }
        var lines = await db.OperationEvidenceLines.IgnoreQueryFilters()
            .Where(l => protocols.Contains(l.ProtocolId)).Select(l => l.Id).ToListAsync(cancellationToken);
        var photos = await db.OperationEvidencePhotos.IgnoreQueryFilters()
            .Where(f => protocols.Contains(f.ProtocolId)).Select(f => f.Id).ToListAsync(cancellationToken);
        return [.. protocols, .. lines, .. photos];
    }

    /// <summary>Stage the operation type for the shared suggestion catalog; classified records excluded. Caller persists it.</summary>
    private async Task SuggestionsStageAsync(AppDbContext db, bool isClassified, string? type, CancellationToken cancellationToken)
    {
        if (isClassified || string.IsNullOrWhiteSpace(type))
        {
            return;
        }
        await suggestion.StageAsync(db, SuggestionType.OperationType, new[] { type }, cancellationToken);
    }
}
