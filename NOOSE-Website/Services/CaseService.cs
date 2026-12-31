using System.Linq.Expressions;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Cases;
using NOOSE_Website.Infrastructure.Audit;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Cases;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Records;
using NOOSE_Website.Services.Lists;

namespace NOOSE_Website.Services;

public class CaseService(
    IDbContextFactory<AppDbContext> dbFactory, ICaseNumberService caseNumber, IProfileSuggestionService suggestion,
    INotificationService notifications, IRecencyService recency, ISapGrantService sapGrants) : ICaseService
{
    private static string MentionScope(Case v) => MentionNotify.Scope(v.Description, v.Summary, v.ClosingNote);

    public async Task<List<Case>> GetListAsync(ViewerScope scope, ArchiveFilter filter = ArchiveFilter.Active,
        CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await VisibleCases(db, scope)
            .Apply(filter)
            .OrderByDescending(v => v.ModifiedAt ?? v.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<ListPage<CaseListRow>> GetPageAsync(CaseListQuery query, ViewerScope scope,
        CancellationToken cancellationToken = default)
    {
        var cutoffs = await CutoffsAsync(DateTime.UtcNow, cancellationToken);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var ordered = ListQuery(db, query, scope, cutoffs);
        var total = await ordered.CountAsync(cancellationToken);
        var rows = await Project(ordered.Skip(query.Request.Skip).Take(ListRequest.Clamp(query.Request.PageSize)))
            .ToListAsync(cancellationToken);
        return new ListPage<CaseListRow>(ToRows(rows, cutoffs), total);
    }

    public async Task<IReadOnlyList<CaseListRow>> GetExportAsync(CaseListQuery query, ViewerScope scope,
        CancellationToken cancellationToken = default)
    {
        var cutoffs = await CutoffsAsync(DateTime.UtcNow, cancellationToken);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var rows = await Project(ListQuery(db, query, scope, cutoffs)).ToListAsync(cancellationToken);
        return ToRows(rows, cutoffs);
    }

    private async Task<RecencyCutoffs> CutoffsAsync(DateTime now, CancellationToken cancellationToken)
    {
        var settings = await recency.GetSettingsAsync(nameof(Case), cancellationToken);
        return RecencyCutoffs.From(settings, false, now);
    }

    /// <summary>Filtered, searched and ordered case query of one list request.</summary>
    public static IOrderedQueryable<Case> ListQuery(AppDbContext db, CaseListQuery q, ViewerScope scope,
        RecencyCutoffs cutoffs)
    {
        var level = ComputedColumns.RecencyLevelOf<Case>(cutoffs, c => c.ModifiedAt ?? c.CreatedAt,
            c => c.AgingDisabled, c => c.IsArchived);
        var map = new ListSortMap<Case>()
            .Add("aktenzeichen", c => c.CaseNumber)
            .Add("titel", c => c.Title)
            .Add("typ", c => c.Type ?? "")
            .Add("status", c => c.Status)
            .Add("einstufung", c => c.Classification)
            .Add("verschluss", c => c.SecrecyLevel)
            .Add("aktualitaet", level)
            .Add("zuletzt", c => c.ModifiedAt ?? c.CreatedAt);

        var cases = VisibleCases(db, scope).Apply(q.Archive).AsNoTracking();
        if (q.Secrecy is { } secrecy)
        {
            cases = cases.Where(c => c.SecrecyLevel == secrecy);
        }
        if (q.Status is { } status)
        {
            cases = cases.Where(c => c.Status == status);
        }
        if (q.Classification is { } classification)
        {
            cases = cases.Where(c => c.Classification == classification);
        }
        if (q.Recency is { } wanted)
        {
            cases = cases.Where(ComputedColumns.Is(level, wanted));
        }
        if (ListSearch.Pattern(q.Request.Search) is { } pattern)
        {
            cases = cases.Where(c => EF.Functions.Like(c.Title, pattern, ListSearch.Escape)
                || EF.Functions.Like(c.CaseNumber, pattern, ListSearch.Escape)
                || (c.Type != null && EF.Functions.Like(c.Type, pattern, ListSearch.Escape)));
        }

        return (IOrderedQueryable<Case>)map.Apply(cases, q.Request.Sorts, c => c.Id, c => c.ModifiedAt ?? c.CreatedAt);
    }

    /// <summary>Row projection without long text columns.</summary>
    public static IQueryable<CaseListRaw> Project(IQueryable<Case> cases)
        => cases.Select(c => new CaseListRaw(c.Id, c.CaseNumber, c.Title, c.Type ?? "", c.Status, c.Classification,
            c.SecrecyLevel, c.IsArchived, c.AgingDisabled, c.ModifiedAt ?? c.CreatedAt));

    private static List<CaseListRow> ToRows(List<CaseListRaw> rows, RecencyCutoffs cutoffs)
        => rows.Select(r => new CaseListRow(r.Id, r.CaseNumber, r.Title, r.Type, r.Status, r.Classification,
            r.SecrecyLevel, r.IsArchived, cutoffs.LevelOf(r.AgingDisabled, r.IsArchived, r.Reference),
            r.Reference)).ToList();

    public sealed record CaseListRaw(string Id, string CaseNumber, string Title, string Type, CaseStatus Status,
        Classification Classification, DocumentClassification SecrecyLevel, bool IsArchived,
        bool AgingDisabled, DateTime Reference);

    public async Task<Case?> GetDetailAsync(string id, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var @case = await db.Cases.FirstOrDefaultAsync(v => v.Id == id, cancellationToken);
        if (@case is null || !await Visibility.IsRecordVisibleAsync(db, nameof(Case), id, scope, cancellationToken))
        {
            return null;
        }
        return @case;
    }

    public async Task<Case?> GetHeadAsync(string id, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await Visibility.IsRecordVisibleAsync(db, nameof(Case), id, scope, cancellationToken))
        {
            return null;
        }
        return await HeadProjection(db.Cases.Where(v => v.Id == id)).FirstOrDefaultAsync(cancellationToken);
    }

    /// <summary>Head columns of a case; no long text.</summary>
    public static IQueryable<Case> HeadProjection(IQueryable<Case> cases) => cases.AsNoTracking()
        .Select(v => new Case
        {
            Id = v.Id,
            CaseNumber = v.CaseNumber,
            Title = v.Title,
            Type = v.Type,
            Status = v.Status,
            CompletedAt = v.CompletedAt,
            Classification = v.Classification,
            SecrecyLevel = v.SecrecyLevel,
            AgingDisabled = v.AgingDisabled,
            CreatedAt = v.CreatedAt,
            CreatedById = v.CreatedById,
            ModifiedAt = v.ModifiedAt,
            ModifiedById = v.ModifiedById,
            IsDeleted = v.IsDeleted,
            DeletedAt = v.DeletedAt,
            DeletedById = v.DeletedById,
            IsArchived = v.IsArchived,
            ArchivedAt = v.ArchivedAt,
            ArchivedById = v.ArchivedById,
            ArchiveReason = v.ArchiveReason,
        });

    public async Task<CaseBody?> GetBodyAsync(string id, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await Visibility.IsRecordVisibleAsync(db, nameof(Case), id, scope, cancellationToken))
        {
            return null;
        }
        return await BodyProjection(db.Cases.Where(v => v.Id == id)).FirstOrDefaultAsync(cancellationToken);
    }

    /// <summary>Description, summary and closing note of a case.</summary>
    public static IQueryable<CaseBody> BodyProjection(IQueryable<Case> cases) => cases.AsNoTracking()
        .Select(v => new CaseBody(v.Description, v.Summary, v.ClosingNote));

    public async Task<List<Case>> GetTrashAsync(ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Cases.IgnoreQueryFilters()
            .Where(v => v.IsDeleted)
            .OnlyVisible(db, scope)
            .OrderByDescending(v => v.DeletedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<Case>> SearchAsync(string? searchText, ViewerScope scope, int max = 20, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        // a picker must not offer a record that was filed away
        var query = db.Cases.OnlyActive().OnlyVisible(db, scope);

        var s = searchText?.Trim();
        if (!string.IsNullOrEmpty(s))
        {
            query = query.Where(v => v.Title.Contains(s) || v.CaseNumber.Contains(s));
        }

        return await query
            .OrderBy(v => v.Title)
            .Take(max)
            .ToListAsync(cancellationToken);
    }

    public async Task<Case> CreateAsync(CaseInput input, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        ClassificationHelper.CheckRankGate(input.Classification, actor);
        Permission.RequireMayAssignClassification(actor, input.SecrecyLevel);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);

        var isCompleted = CaseStatusDisplay.IsCompleted(input.Status);
        var @case = new Case
        {
            CaseNumber = await caseNumber.NextAsync(db, "V", cancellationToken),
            Title = input.Title.Trim(),
            Type = input.Type.TrimToNull(),
            Status = input.Status,
            Description = input.Description.TrimToNull(),
            Summary = input.Summary.TrimToNull(),
            ClosingNote = input.ClosingNote.TrimToNull(),
            CompletedAt = isCompleted ? DateTime.UtcNow : null,
            Classification = input.Classification,
            SecrecyLevel = input.SecrecyLevel
                ?? await DefaultClearance.ForNewAsync(db, nameof(Case), actor, cancellationToken: cancellationToken),
        };

        if (input.Classification != Classification.Unknown)
        {
            db.ClassificationHistory.Add(ClassificationHelper.Entry(nameof(Case), @case.Id, input.Classification, input.ClassificationJustification, actor));
        }

        await SuggestionsStageAsync(db, DocumentClassificationRules.IsRestricted(@case.SecrecyLevel), input.Type, cancellationToken);

        db.Cases.Add(@case);
        await sapGrants.SetInSaveAsync(db, nameof(Case), @case.Id, @case.SecrecyLevel, input.SapAgentIds, actor, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        // Auto-assign the creator as case lead so at least one always exists.
        var creatorId = actor.GetAgentId();
        if (creatorId is not null)
        {
            db.CaseAgents.Add(new CaseAgent
            {
                CaseId = @case.Id,
                AgentId = creatorId,
                IsCaseLead = true,
            });
            await db.SaveChangesAsync(cancellationToken);
        }

        await tx.CommitAsync(cancellationToken);

        await MentionNotify.DeltaAsync(notifications, null, MentionScope(@case), "einem Vorgang",
            nameof(Case), @case.Id, actor, cancellationToken);
        return @case;
    }

    public async Task RefreshAsync(string id, CaseInput input, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await ApplyAsync(db, await LoadWritableAsync(db, id, actor, cancellationToken), input, actor, cancellationToken);
    }

    public async Task<FieldPatchResult<CaseField>> RefreshAsync(string id, CaseInput input, CaseInput loaded, ClaimsPrincipal actor,
        CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);

        var patches = FieldPatches.Diff(CaseFieldFormat.All, f => CaseFieldFormat.Of(f, loaded), f => CaseFieldFormat.Of(f, input));
        // untouched list stays
        var sapAgentIds = FieldPatches.ChangedSapList(input.SapAgentIds, loaded.SapAgentIds);
        FieldPatches.CarryLevel(patches, CaseField.SecrecyLevel, CaseFieldFormat.Of(CaseField.SecrecyLevel, input), sapAgentIds);
        return patches.Count == 0
            ? FieldPatchResult<CaseField>.Ok
            : await ApplyChangesAsync(id, patches, input.SecrecyReason, sapAgentIds, actor, cancellationToken);
    }

    public Task<FieldPatchResult<CaseField>> PatchFieldAsync(string id, FieldPatch<CaseField> patch, string? secrecyReason,
        ClaimsPrincipal actor, IReadOnlyList<string>? sapAgentIds = null, CancellationToken cancellationToken = default)
        => ApplyChangesAsync(id, [patch], secrecyReason, sapAgentIds, actor, cancellationToken);

    // all or nothing
    private async Task<FieldPatchResult<CaseField>> ApplyChangesAsync(string id, IReadOnlyList<FieldPatch<CaseField>> patches,
        string? secrecyReason, IReadOnlyList<string>? sapAgentIds, ClaimsPrincipal actor, CancellationToken cancellationToken)
    {
        Permission.RequireWriteAccess(actor);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var @case = await LoadWritableAsync(db, id, actor, cancellationToken);
        var input = CaseInput.From(@case);
        var conflicts = FieldPatches.Conflicts(patches, f => CaseFieldFormat.Of(f, input));
        if (conflicts.Count > 0)
        {
            return new FieldPatchResult<CaseField>(conflicts);
        }
        FieldPatches.RequireLengths(patches, CaseFieldFormat.MaxLength, CaseFieldDisplay.Label);
        foreach (var patch in patches)
        {
            CaseFieldFormat.Set(input, patch.Field, patch.Value);
        }
        input.SecrecyReason = secrecyReason;
        input.SapAgentIds = sapAgentIds;
        await ApplyAsync(db, @case, input, actor, cancellationToken);
        return FieldPatchResult<CaseField>.Ok;
    }

    private static async Task<Case> LoadWritableAsync(AppDbContext db, string id, ClaimsPrincipal actor, CancellationToken cancellationToken)
    {
        var @case = await db.Cases.FirstOrDefaultAsync(r => r.Id == id, cancellationToken)
            ?? throw new InvalidOperationException($"Vorgang '{id}' nicht gefunden.");

        await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(Case), @case.Id, @case.SecrecyLevel, cancellationToken);
        return @case;
    }

    private async Task ApplyAsync(AppDbContext db, Case @case, CaseInput input, ClaimsPrincipal actor, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(input.Title))
        {
            throw new ArgumentException("Der Titel darf nicht leer sein.");
        }

        var id = @case.Id;
        // Track the completion timestamp with the status: set on close, clear when reopened.
        var wasCompleted = CaseStatusDisplay.IsCompleted(@case.Status);
        var isCompleted = CaseStatusDisplay.IsCompleted(input.Status);
        var oldMentions = MentionScope(@case);

        @case.Title = input.Title.Trim();
        @case.Type = input.Type.TrimToNull();
        @case.Status = input.Status;
        @case.Description = input.Description.TrimToNull();
        @case.Summary = input.Summary.TrimToNull();
        @case.ClosingNote = input.ClosingNote.TrimToNull();
        var level = input.SecrecyLevel ?? @case.SecrecyLevel;
        Permission.RequireMayAssignClassification(actor, @case.SecrecyLevel, level);
        CriticalChange.NoteSecrecy(db, nameof(Case), id, @case.SecrecyLevel, level, input.SecrecyReason, actor);
        @case.SecrecyLevel = level;

        if (isCompleted && !wasCompleted)
        {
            @case.CompletedAt = DateTime.UtcNow;
        }
        else if (!isCompleted)
        {
            @case.CompletedAt = null;
        }

        await SuggestionsStageAsync(db, DocumentClassificationRules.IsRestricted(@case.SecrecyLevel), input.Type, cancellationToken);
        await sapGrants.SetInSaveAsync(db, nameof(Case), id, level, input.SapAgentIds, actor, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        await MentionNotify.DeltaAsync(notifications, oldMentions, MentionScope(@case), "einem Vorgang",
            nameof(Case), @case.Id, actor, cancellationToken);
    }

    public async Task DeleteAsync(string id, string reason, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);
        Permission.RequireLeadership(actor);
        var note = CriticalChange.RequireDeletionReason(reason);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var @case = await db.Cases.FirstOrDefaultAsync(v => v.Id == id, cancellationToken)
            ?? throw new InvalidOperationException($"Vorgang '{id}' nicht gefunden.");
        await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(Case), @case.Id, @case.SecrecyLevel, cancellationToken);
        db.Cases.Remove(@case);
        CriticalChange.NoteDeletion(db, nameof(Case), id, note, actor);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task RestoreAsync(string id, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);
        Permission.RequireLeadership(actor);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var @case = await db.Cases.IgnoreQueryFilters()
            .FirstOrDefaultAsync(v => v.Id == id, cancellationToken)
            ?? throw new InvalidOperationException($"Vorgang '{id}' nicht gefunden.");
        await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(Case), @case.Id, @case.SecrecyLevel, cancellationToken);

        @case.IsDeleted = false;
        @case.DeletedAt = null;
        @case.DeletedById = null;
        await db.SaveChangesAsync(cancellationToken);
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
        if (!await Visibility.IsRecordVisibleAsync(db, nameof(Case), id, ViewerScope.From(actor), cancellationToken))
        {
            throw new UnauthorizedAccessException("Diese Akte ist für dich nicht zugänglich.");
        }
        if (!await RecordArchive.SetArchivedAsync<Case>(db, id, archived, reason, actor, cancellationToken))
        {
            return;
        }
        // ExecuteUpdate bypasses the audit interceptor, so the row is written by hand
        var note = archived && !string.IsNullOrWhiteSpace(reason)
            ? ManualAudit.Change("Archivgrund", null, reason.Trim())
            : null;
        db.AuditLogs.Add(ManualAudit.Row(nameof(Case), id,
            archived ? AuditAction.Archived : AuditAction.Unarchived, actor, note));
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task ClassificationSetAsync(string id, Classification @new, string? justification, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);
        ClassificationHelper.CheckRankGate(@new, actor);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var @case = await db.Cases.FirstOrDefaultAsync(v => v.Id == id, cancellationToken)
            ?? throw new InvalidOperationException($"Vorgang '{id}' nicht gefunden.");

        await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(Case), @case.Id, @case.SecrecyLevel, cancellationToken);

        CriticalChange.NoteDowngrade(db, nameof(Case), id, @case.Classification, @new, justification, actor);
        @case.Classification = @new;
        db.ClassificationHistory.Add(ClassificationHelper.Entry(nameof(Case), id, @new, justification, actor));
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<List<ClassificationHistory>> GetClassificationHistoryAsync(string id, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await ClassificationHelper.HistoryAsync(db, nameof(Case), id, scope, cancellationToken);
    }

    private static IQueryable<Case> VisibleCases(AppDbContext db, ViewerScope scope)
        => scope.PartnerAgency is { } agency
            ? db.Cases.OnlyPartnerVisible(db, agency, scope.MeId)
            : db.Cases.OnlyVisible(db, scope);

    public async Task<List<CaseAgent>> GetAgentsAsync(string caseId, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.CaseAgents
            .Where(a => a.CaseId == caseId)
            .Include(a => a.Agent)
            .OrderByDescending(a => a.IsCaseLead)
            .ThenBy(a => a.Agent!.Codename)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<CaseAgent>> GetCaseLeadAsync(string caseId, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.CaseAgents
            .Where(a => a.CaseId == caseId && a.IsCaseLead)
            .Include(a => a.Agent)
            .OrderBy(a => a.Agent!.Codename)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<CaseAgent>> GetCaseLeadAsync(string caseId, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await Visibility.IsRecordVisibleAsync(db, nameof(Case), caseId, scope, cancellationToken))
        {
            return [];
        }
        return await db.CaseAgents
            .Where(a => a.CaseId == caseId && a.IsCaseLead)
            .Include(a => a.Agent)
            .OrderBy(a => a.Agent!.Codename)
            .ToListAsync(cancellationToken);
    }

    public async Task AgentAllocateAsync(string caseId, string agentId, bool asCaseLead, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var @case = await db.Cases.FirstOrDefaultAsync(v => v.Id == caseId, cancellationToken)
            ?? throw new InvalidOperationException($"Vorgang '{caseId}' nicht gefunden.");
        await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(Case), @case.Id, @case.SecrecyLevel, cancellationToken);
        await RequireLeadershipOrFFAsync(db, caseId, actor, cancellationToken);
        // Only leadership may grant the case-lead flag.
        if (asCaseLead)
        {
            Permission.RequireLeadership(actor);
        }
        // same rule as the picker: a stale circuit must not allocate a team lead, partner or ex-agent
        if (!await db.Users.OnlySelectable().AnyAsync(u => u.Id == agentId, cancellationToken))
        {
            throw new InvalidOperationException("Der gewählte Agent wurde nicht gefunden oder ist nicht zuteilbar.");
        }
        if (await db.CaseAgents.AnyAsync(a => a.CaseId == caseId && a.AgentId == agentId, cancellationToken))
        {
            throw new InvalidOperationException("Dieser Agent ist dem Vorgang bereits zugeteilt.");
        }

        db.CaseAgents.Add(new CaseAgent
        {
            CaseId = caseId,
            AgentId = agentId,
            IsCaseLead = asCaseLead,
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task AgentRemoveAsync(string allocationId, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var allocation = await db.CaseAgents.Include(a => a.Case).FirstOrDefaultAsync(a => a.Id == allocationId, cancellationToken);
        if (allocation is null)
        {
            return;
        }
        if (allocation.Case is { } allocCase)
        {
            await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(Case), allocCase.Id, allocCase.SecrecyLevel, cancellationToken);
        }
        await RequireLeadershipOrFFAsync(db, allocation.CaseId, actor, cancellationToken);
        db.CaseAgents.Remove(allocation);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task CaseLeadSetAsync(string allocationId, bool @is, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        // Granting/revoking the case lead is leadership-only.
        Permission.RequireLeadership(actor);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var allocation = await db.CaseAgents.FirstOrDefaultAsync(a => a.Id == allocationId, cancellationToken)
            ?? throw new InvalidOperationException("Zuteilung nicht gefunden.");
        await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(Case), allocation.CaseId, cancellationToken);
        allocation.IsCaseLead = @is;
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Throws unless the actor is leadership or a case lead of this case.</summary>
    private static async Task RequireLeadershipOrFFAsync(AppDbContext db, string caseId, ClaimsPrincipal actor, CancellationToken cancellationToken)
    {
        if (actor.IsLeadership())
        {
            return;
        }
        var agentId = actor.GetAgentId();
        var isFF = agentId is not null && await db.CaseAgents
            .AnyAsync(a => a.CaseId == caseId && a.AgentId == agentId && a.IsCaseLead, cancellationToken);
        if (!isFF)
        {
            throw new UnauthorizedAccessException(
                "Agents zuteilen oder entfernen dürfen nur die Führung oder die Vorgangsleitung dieser Akte.");
        }
    }

    public async Task<List<AuditLog>> GetHistoryAsync(string caseId, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await Visibility.IsRecordVisibleAsync(db, nameof(Case), caseId, scope, cancellationToken))
        {
            return new();
        }
        var agentAllocationIds = await db.CaseAgents
            .Where(a => a.CaseId == caseId)
            .Select(a => a.Id)
            .ToListAsync(cancellationToken);

        // Manual links touching this case, including removed ones so their "removed" entry still shows.
        var relationIds = await db.Links
            .IgnoreQueryFilters()
            .Where(v => !v.Automatic
                && ((v.SourceType == nameof(Case) && v.SourceId == caseId)
                 || (v.TargetType == nameof(Case) && v.TargetId == caseId)))
            .Select(v => v.Id)
            .ToListAsync(cancellationToken);

        var ids = new HashSet<string> { caseId };
        ids.UnionWith(agentAllocationIds);
        ids.UnionWith(relationIds);
        var types = new[] { nameof(Case), nameof(CaseAgent), nameof(Link), nameof(SapGrant) };

        // links may leak
        var hidden = await LogVisibility.HiddenAsync(db, scope, cancellationToken);
        return await db.AuditLogs.OnlyReadableHistory(db, hidden)
            .Where(a => types.Contains(a.EntityType) && ids.Contains(a.EntityId))
            .OrderByDescending(a => a.Timestamp)
            .ToListAsync(cancellationToken);
    }

    /// <summary>Stages the case type into the shared suggestion catalog; classified values are excluded, staged within the caller's SaveChanges.</summary>
    private async Task SuggestionsStageAsync(AppDbContext db, bool isClassified, string? type, CancellationToken cancellationToken)
    {
        if (isClassified || string.IsNullOrWhiteSpace(type))
        {
            return;
        }
        await suggestion.StageAsync(db, SuggestionType.CaseType, new[] { type }, cancellationToken);
    }
}
