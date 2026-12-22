using System.Linq.Expressions;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Groups;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Infrastructure.Audit;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Groups;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Services.Lists;
using NOOSE_Website.Models.People;
using NOOSE_Website.Models.Records;

namespace NOOSE_Website.Services;

/// <inheritdoc cref="IPersonengruppeService" />
public class PersonGroupService(
    IDbContextFactory<AppDbContext> dbFactory, ICaseNumberService caseNumber, IPersonService personService,
    IThreatScoreService threat, INotificationService notifications,
    IPersonGroupPhotoStorageService photoStorage, IRecencyService recency, ISapGrantService sapGrants) : IPersonGroupService
{
    private static string MentionScope(PersonGroup g) => MentionNotify.Scope(g.Description, g.Targets);

    public async Task<List<PersonGroup>> GetListAsync(ViewerScope scope, ArchiveFilter filter = ArchiveFilter.Active,
        CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        // include members so the list count matches the detail view
        return await VisiblePersonGroups(db, scope)
            .Apply(filter)
            .Include(g => g.Members).ThenInclude(m => m.Person)
            .Include(g => g.Photos)
            .AsSplitQuery()
            .OrderByDescending(g => g.ModifiedAt ?? g.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<ListPage<GroupListRow>> GetPageAsync(GroupListQuery query, ViewerScope scope,
        CancellationToken cancellationToken = default)
    {
        var cutoffs = await CutoffsAsync(DateTime.UtcNow, cancellationToken);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var ordered = ListQuery(db, query, scope, cutoffs);
        var total = await ordered.CountAsync(cancellationToken);
        var rows = await Project(db, ordered.Skip(query.Request.Skip).Take(ListRequest.Clamp(query.Request.PageSize)), scope)
            .ToListAsync(cancellationToken);
        return new ListPage<GroupListRow>(ToRows(rows, cutoffs), total);
    }

    public async Task<IReadOnlyList<GroupListRow>> GetExportAsync(GroupListQuery query, ViewerScope scope,
        CancellationToken cancellationToken = default)
    {
        var cutoffs = await CutoffsAsync(DateTime.UtcNow, cancellationToken);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var rows = await Project(db, ListQuery(db, query, scope, cutoffs), scope).ToListAsync(cancellationToken);
        return ToRows(rows, cutoffs);
    }

    private async Task<RecencyCutoffs> CutoffsAsync(DateTime now, CancellationToken cancellationToken)
    {
        var settings = await recency.GetSettingsAsync(nameof(PersonGroup), cancellationToken);
        return RecencyCutoffs.From(settings, false, now);
    }

    /// <summary>Filtered, searched and ordered group query of one list request.</summary>
    public static IOrderedQueryable<PersonGroup> ListQuery(AppDbContext db, GroupListQuery q, ViewerScope scope,
        RecencyCutoffs cutoffs)
    {
        var map = new ListSortMap<PersonGroup>()
            .Add("aktenzeichen", g => g.CaseNumber)
            .Add("name", g => g.Name)
            .Add("kategorie", g => g.Kind)
            .Add("mitglieder", MemberCountOf(db, scope))
            .Add("einstufung", g => g.Classification)
            .Add("verschluss", g => g.SecrecyLevel)
            .Add("aktualitaet", ComputedColumns.RecencyLevelOf<PersonGroup>(cutoffs, g => g.ModifiedAt ?? g.CreatedAt,
                g => g.AgingDisabled, g => g.IsArchived))
            .Add("zuletzt", g => g.ModifiedAt ?? g.CreatedAt);

        var groups = VisiblePersonGroups(db, scope).Apply(q.Archive).AsNoTracking();
        if (q.Secrecy is { } secrecy)
        {
            groups = groups.Where(g => g.SecrecyLevel == secrecy);
        }
        if (q.Kind is { } kind)
        {
            groups = groups.Where(g => g.Kind == kind);
        }
        if (ListSearch.Pattern(q.Request.Search) is { } pattern)
        {
            groups = groups.Where(g => EF.Functions.Like(g.Name, pattern, ListSearch.Escape)
                || EF.Functions.Like(g.CaseNumber, pattern, ListSearch.Escape));
        }

        return (IOrderedQueryable<PersonGroup>)map.Apply(groups, q.Request.Sorts, g => g.Id, g => g.ModifiedAt ?? g.CreatedAt);
    }

    /// <summary>Row projection without long text columns.</summary>
    public static IQueryable<GroupListRaw> Project(AppDbContext db, IQueryable<PersonGroup> groups, ViewerScope scope)
    {
        return groups.Select(ComputedColumns.Splice<PersonGroup, int, GroupListRaw>((g, members) => new GroupListRaw(
            g.Id, g.CaseNumber, g.Name, g.Kind, g.IsArchived, g.AgingDisabled,
            members,
            g.Photos.Where(p => p.IsTitleImage).OrderBy(p => p.CreatedAt).ThenBy(p => p.Id)
                .Select(p => p.Id).FirstOrDefault(),
            g.Classification, g.SecrecyLevel, g.ModifiedAt ?? g.CreatedAt),
            MemberCountOf(db, scope)));
    }

    private static Expression<Func<PersonGroup, int>> MemberCountOf(AppDbContext db, ViewerScope scope)
    {
        var partner = scope.IsPartner;
        var visiblePeople = db.People.OnlyVisible(db, scope);
        return g => partner ? 0
            : db.PersonGroupMembers.Count(m => m.PersonGroupId == g.Id && visiblePeople.Any(p => p.Id == m.PersonId));
    }

    private static List<GroupListRow> ToRows(List<GroupListRaw> rows, RecencyCutoffs c)
        => rows.Select(r => new GroupListRow(r.Id, r.CaseNumber, r.Name, r.Kind, r.IsArchived, r.MemberCount,
            r.TitleImagePhotoId, r.Classification, r.SecrecyLevel,
            c.LevelOf(r.AgingDisabled, r.IsArchived, r.Reference), r.Reference)).ToList();

    public sealed record GroupListRaw(string Id, string CaseNumber, string Name, GroupsKind Kind, bool IsArchived,
        bool AgingDisabled, int MemberCount, string? TitleImagePhotoId, Classification Classification,
        DocumentClassification SecrecyLevel, DateTime Reference);

    public async Task<PersonGroup?> GetDetailAsync(string id, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        // photos come along for the card's title image
        var group = await db.PersonGroups
            .Include(g => g.Photos)
            .FirstOrDefaultAsync(g => g.Id == id, cancellationToken);
        if (group is null || !await Visibility.IsRecordVisibleAsync(db, nameof(PersonGroup), id, scope, cancellationToken))
        {
            return null;
        }
        return group;
    }

    public async Task<PersonGroup?> GetHeadAsync(string id, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await Visibility.IsRecordVisibleAsync(db, nameof(PersonGroup), id, scope, cancellationToken))
        {
            return null;
        }
        return await HeadProjection(db.PersonGroups.Where(g => g.Id == id)).FirstOrDefaultAsync(cancellationToken);
    }

    /// <summary>Head columns and photos of a group; no long text.</summary>
    public static IQueryable<PersonGroup> HeadProjection(IQueryable<PersonGroup> groups) => groups.AsNoTracking()
        .Select(g => new PersonGroup
        {
            Id = g.Id,
            CaseNumber = g.CaseNumber,
            Name = g.Name,
            Kind = g.Kind,
            Classification = g.Classification,
            EstimatedMemberCount = g.EstimatedMemberCount,
            SecrecyLevel = g.SecrecyLevel,
            AgingDisabled = g.AgingDisabled,
            CreatedAt = g.CreatedAt,
            CreatedById = g.CreatedById,
            ModifiedAt = g.ModifiedAt,
            ModifiedById = g.ModifiedById,
            IsDeleted = g.IsDeleted,
            DeletedAt = g.DeletedAt,
            DeletedById = g.DeletedById,
            IsArchived = g.IsArchived,
            ArchivedAt = g.ArchivedAt,
            ArchivedById = g.ArchivedById,
            ArchiveReason = g.ArchiveReason,
            Photos = g.Photos.Select(p => new PersonGroupPhoto
            {
                Id = p.Id, PersonGroupId = p.PersonGroupId, FileNameSaved = p.FileNameSaved, OriginalName = p.OriginalName,
                ContentType = p.ContentType, SizeBytes = p.SizeBytes, IsTitleImage = p.IsTitleImage, CreatedAt = p.CreatedAt,
                CreatedById = p.CreatedById, ModifiedAt = p.ModifiedAt, ModifiedById = p.ModifiedById, IsDeleted = p.IsDeleted,
                DeletedAt = p.DeletedAt, DeletedById = p.DeletedById,
            }).ToList(),
        }).AsSplitQuery();

    public async Task<PersonGroupBody?> GetBodyAsync(string id, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await Visibility.IsRecordVisibleAsync(db, nameof(PersonGroup), id, scope, cancellationToken))
        {
            return null;
        }
        return await BodyProjection(db.PersonGroups.Where(g => g.Id == id)).FirstOrDefaultAsync(cancellationToken);
    }

    /// <summary>Targets and description of a group.</summary>
    public static IQueryable<PersonGroupBody> BodyProjection(IQueryable<PersonGroup> groups) => groups.AsNoTracking()
        .Select(g => new PersonGroupBody(g.Targets, g.Description));

    public async Task<List<PersonGroup>> GetTrashAsync(ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.PersonGroups.IgnoreQueryFilters()
            .Where(g => g.IsDeleted)
            .OnlyVisible(db, scope)
            .OrderByDescending(g => g.DeletedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<PersonGroup>> SearchAsync(string? searchText, ViewerScope scope, int max = 20, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        // a picker must not offer a record that was filed away
        var query = db.PersonGroups.OnlyActive().OnlyVisible(db, scope);

        var s = searchText?.Trim();
        if (!string.IsNullOrEmpty(s))
        {
            query = query.Where(g => g.Name.Contains(s) || g.CaseNumber.Contains(s));
        }

        return await query
            .OrderBy(g => g.Name)
            .Take(max)
            .ToListAsync(cancellationToken);
    }

    public async Task<PersonGroup> CreateAsync(PersonGroupInput input, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        ClassificationHelper.CheckRankGate(input.Classification, actor);
        Permission.RequireMayAssignClassification(actor, input.SecrecyLevel);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);

        var group = new PersonGroup
        {
            CaseNumber = await caseNumber.NextAsync(db, "G", cancellationToken),
            Name = input.Name.Trim(),
            Description = input.Description.TrimToNull(),
            Targets = input.Targets.TrimToNull(),
            Kind = input.Kind,
            Classification = input.Classification,
            EstimatedMemberCount = input.EstimatedMemberCount,
            SecrecyLevel = input.SecrecyLevel
                ?? await DefaultClearance.ForNewAsync(db, nameof(PersonGroup), actor, cancellationToken: cancellationToken),
        };

        if (input.Classification != Classification.Unknown)
        {
            db.ClassificationHistory.Add(ClassificationHelper.Entry(nameof(PersonGroup), group.Id, input.Classification, input.ClassificationJustification, actor));
        }

        db.PersonGroups.Add(group);
        await sapGrants.SetInSaveAsync(db, nameof(PersonGroup), group.Id, group.SecrecyLevel, input.SapAgentIds, actor, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        // import members from the create form, then build colleague links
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
                    // same new name within one form creates only one record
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
                db.PersonGroupMembers.Add(new PersonGroupMember
                {
                    PersonGroupId = group.Id,
                    PersonId = pid,
                    Role = m.Role.TrimToNull(),
                    IsLead = m.IsLead,
                });
                added.Add(pid);
            }
            if (added.Count > 0)
            {
                await db.SaveChangesAsync(cancellationToken);
                foreach (var pid in added)
                {
                    await GroupColleaguesSyncAsync(db, pid, cancellationToken);
                }
            }
        }

        // creator auto-assigned as investigation lead (ensures at least one)
        var creatorId = actor.GetAgentId();
        if (creatorId is not null)
        {
            db.PersonGroupAgents.Add(new PersonGroupAgent
            {
                PersonGroupId = group.Id,
                AgentId = creatorId,
                IsInvestigationLead = true,
            });
            await db.SaveChangesAsync(cancellationToken);
        }

        await tx.CommitAsync(cancellationToken);

        await MentionNotify.DeltaAsync(notifications, null, MentionScope(group), "einer Gruppenakte",
            nameof(PersonGroup), group.Id, actor, cancellationToken);
        return group;
    }

    public async Task RefreshAsync(string id, PersonGroupInput input, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await ApplyAsync(db, await LoadWritableAsync(db, id, actor, cancellationToken), input, actor, cancellationToken);
    }

    public async Task<FieldPatchResult<PersonGroupField>> RefreshAsync(string id, PersonGroupInput input, PersonGroupInput loaded, ClaimsPrincipal actor,
        CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);

        var patches = FieldPatches.Diff(PersonGroupFieldFormat.All, f => PersonGroupFieldFormat.Of(f, loaded), f => PersonGroupFieldFormat.Of(f, input));
        // untouched list stays
        var sapAgentIds = FieldPatches.ChangedSapList(input.SapAgentIds, loaded.SapAgentIds);
        FieldPatches.CarryLevel(patches, PersonGroupField.SecrecyLevel, PersonGroupFieldFormat.Of(PersonGroupField.SecrecyLevel, input), sapAgentIds);
        return patches.Count == 0
            ? FieldPatchResult<PersonGroupField>.Ok
            : await ApplyChangesAsync(id, patches, input.SecrecyReason, sapAgentIds, actor, cancellationToken);
    }

    public Task<FieldPatchResult<PersonGroupField>> PatchFieldAsync(string id, FieldPatch<PersonGroupField> patch, string? secrecyReason,
        ClaimsPrincipal actor, IReadOnlyList<string>? sapAgentIds = null, CancellationToken cancellationToken = default)
        => ApplyChangesAsync(id, [patch], secrecyReason, sapAgentIds, actor, cancellationToken);

    // all or nothing
    private async Task<FieldPatchResult<PersonGroupField>> ApplyChangesAsync(string id, IReadOnlyList<FieldPatch<PersonGroupField>> patches,
        string? secrecyReason, IReadOnlyList<string>? sapAgentIds, ClaimsPrincipal actor, CancellationToken cancellationToken)
    {
        Permission.RequireWriteAccess(actor);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var group = await LoadWritableAsync(db, id, actor, cancellationToken);
        var input = PersonGroupInput.From(group);
        var conflicts = FieldPatches.Conflicts(patches, f => PersonGroupFieldFormat.Of(f, input));
        if (conflicts.Count > 0)
        {
            return new FieldPatchResult<PersonGroupField>(conflicts);
        }
        FieldPatches.RequireLengths(patches, PersonGroupFieldFormat.MaxLength, PersonGroupFieldDisplay.Label);
        foreach (var patch in patches)
        {
            PersonGroupFieldFormat.Set(input, patch.Field, patch.Value);
        }
        input.SecrecyReason = secrecyReason;
        input.SapAgentIds = sapAgentIds;
        await ApplyAsync(db, group, input, actor, cancellationToken);
        return FieldPatchResult<PersonGroupField>.Ok;
    }

    private static async Task<PersonGroup> LoadWritableAsync(AppDbContext db, string id, ClaimsPrincipal actor, CancellationToken cancellationToken)
    {
        var group = await db.PersonGroups.FirstOrDefaultAsync(r => r.Id == id, cancellationToken)
            ?? throw new InvalidOperationException($"Personengruppe '{id}' nicht gefunden.");

        await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(PersonGroup), group.Id, group.SecrecyLevel, cancellationToken);
        return group;
    }

    private async Task ApplyAsync(AppDbContext db, PersonGroup group, PersonGroupInput input, ClaimsPrincipal actor, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(input.Name))
        {
            throw new ArgumentException("Der Name darf nicht leer sein.");
        }

        var id = group.Id;
        var oldMentions = MentionScope(group);
        group.Name = input.Name.Trim();
        group.Description = input.Description.TrimToNull();
        group.Targets = input.Targets.TrimToNull();
        group.Kind = input.Kind;
        group.EstimatedMemberCount = input.EstimatedMemberCount;
        var level = input.SecrecyLevel ?? group.SecrecyLevel;
        Permission.RequireMayAssignClassification(actor, group.SecrecyLevel, level);
        CriticalChange.NoteSecrecy(db, nameof(PersonGroup), id, group.SecrecyLevel, level, input.SecrecyReason, actor);
        group.SecrecyLevel = level;

        await sapGrants.SetInSaveAsync(db, nameof(PersonGroup), id, level, input.SapAgentIds, actor, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        await MentionNotify.DeltaAsync(notifications, oldMentions, MentionScope(group), "einer Gruppenakte",
            nameof(PersonGroup), id, actor, cancellationToken);
    }

    public async Task DeleteAsync(string id, string reason, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);
        Permission.RequireLeadership(actor);
        var note = CriticalChange.RequireDeletionReason(reason);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var group = await db.PersonGroups.FirstOrDefaultAsync(g => g.Id == id, cancellationToken)
            ?? throw new InvalidOperationException($"Personengruppe '{id}' nicht gefunden.");
        await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(PersonGroup), group.Id, group.SecrecyLevel, cancellationToken);
        db.PersonGroups.Remove(group);
        CriticalChange.NoteDeletion(db, nameof(PersonGroup), id, note, actor);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task RestoreAsync(string id, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);
        Permission.RequireLeadership(actor);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var group = await db.PersonGroups.IgnoreQueryFilters()
            .FirstOrDefaultAsync(g => g.Id == id, cancellationToken)
            ?? throw new InvalidOperationException($"Personengruppe '{id}' nicht gefunden.");
        await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(PersonGroup), group.Id, group.SecrecyLevel, cancellationToken);

        group.IsDeleted = false;
        group.DeletedAt = null;
        group.DeletedById = null;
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
        if (!await Visibility.IsRecordVisibleAsync(db, nameof(PersonGroup), id, ViewerScope.From(actor), cancellationToken))
        {
            throw new UnauthorizedAccessException("Diese Akte ist für dich nicht zugänglich.");
        }
        if (!await RecordArchive.SetArchivedAsync<PersonGroup>(db, id, archived, reason, actor, cancellationToken))
        {
            return;
        }
        // ExecuteUpdate bypasses the audit interceptor, so the row is written by hand
        var note = archived && !string.IsNullOrWhiteSpace(reason)
            ? ManualAudit.Change("Archivgrund", null, reason.Trim())
            : null;
        db.AuditLogs.Add(ManualAudit.Row(nameof(PersonGroup), id,
            archived ? AuditAction.Archived : AuditAction.Unarchived, actor, note));
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task ClassificationSetAsync(string id, Classification @new, string? justification, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);
        ClassificationHelper.CheckRankGate(@new, actor);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var group = await db.PersonGroups.FirstOrDefaultAsync(g => g.Id == id, cancellationToken)
            ?? throw new InvalidOperationException($"Personengruppe '{id}' nicht gefunden.");

        await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(PersonGroup), group.Id, group.SecrecyLevel, cancellationToken);

        CriticalChange.NoteDowngrade(db, nameof(PersonGroup), id, group.Classification, @new, justification, actor);
        group.Classification = @new;
        db.ClassificationHistory.Add(ClassificationHelper.Entry(nameof(PersonGroup), id, @new, justification, actor));
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<List<ClassificationHistory>> GetClassificationHistoryAsync(string id, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await ClassificationHelper.HistoryAsync(db, nameof(PersonGroup), id, scope, cancellationToken);
    }

    // scope-filtered group query
    private static IQueryable<PersonGroup> VisiblePersonGroups(AppDbContext db, ViewerScope scope)
        => scope.PartnerAgency is { } agency
            ? db.PersonGroups.OnlyPartnerVisible(db, agency, scope.MeId)
            : db.PersonGroups.OnlyVisible(db, scope);

    public async Task<List<PersonGroupMember>> GetMembersAsync(string groupId, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await Visibility.IsRecordVisibleAsync(db, nameof(PersonGroup), groupId, scope, cancellationToken))
        {
            return [];
        }
        var members = await db.PersonGroupMembers
            .Where(m => m.PersonGroupId == groupId)
            .Include(m => m.Person)
            .ToListAsync(cancellationToken);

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
        return visible
            .OrderByDescending(m => m.IsLead)
            .ThenBy(m => m.Person!.Name)
            .ToList();
    }

    public async Task MemberAddAsync(string groupId, GroupMemberInput input, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var group = await db.PersonGroups.FirstOrDefaultAsync(g => g.Id == groupId, cancellationToken)
            ?? throw new InvalidOperationException($"Personengruppe '{groupId}' nicht gefunden.");
        await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(PersonGroup), group.Id, group.SecrecyLevel, cancellationToken);

        var personId = await PersonIdDetermineAsync(db, input.PersonId, input.NewPersonName, actor, cancellationToken);
        if (await db.PersonGroupMembers.AnyAsync(m => m.PersonGroupId == groupId && m.PersonId == personId, cancellationToken))
        {
            throw new InvalidOperationException("Diese Person ist bereits Mitglied der Gruppe.");
        }

        // membership + colleague links in one transaction
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        db.PersonGroupMembers.Add(new PersonGroupMember
        {
            PersonGroupId = groupId,
            PersonId = personId,
            Role = input.Role.TrimToNull(),
            IsLead = input.IsLead,
        });
        await db.SaveChangesAsync(cancellationToken);
        await GroupColleaguesSyncAsync(db, personId, cancellationToken);
        await tx.CommitAsync(cancellationToken);
        // membership/lead role affects the person score
        await threat.NewCalculatePersonScoreAsync(personId, cancellationToken);
    }

    /// <summary>Resolves an existing person id, or creates a fresh record when only a new name is given.</summary>
    private Task<string> PersonIdDetermineAsync(AppDbContext db, string? personId, string? newName, ClaimsPrincipal actor, CancellationToken cancellationToken)
        => MemberHelper.PersonIdDetermineAsync(db, personService, personId, newName, actor, cancellationToken);

    public async Task MemberChangeAsync(string memberId, string? role, bool isLead, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var member = await db.PersonGroupMembers.Include(m => m.PersonGroup).FirstOrDefaultAsync(m => m.Id == memberId, cancellationToken)
            ?? throw new InvalidOperationException("Mitgliedschaft nicht gefunden.");
        if (member.PersonGroup is { } memberGroup)
        {
            await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(PersonGroup), memberGroup.Id, memberGroup.SecrecyLevel, cancellationToken);
        }
        member.Role = role.TrimToNull();
        member.IsLead = isLead;
        await db.SaveChangesAsync(cancellationToken);
        await threat.NewCalculatePersonScoreAsync(member.PersonId, cancellationToken);
    }

    public async Task MemberRemoveAsync(string memberId, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var member = await db.PersonGroupMembers.Include(m => m.PersonGroup).FirstOrDefaultAsync(m => m.Id == memberId, cancellationToken);
        if (member is null)
        {
            return;
        }
        if (member.PersonGroup is { } memberGroup)
        {
            await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(PersonGroup), memberGroup.Id, memberGroup.SecrecyLevel, cancellationToken);
        }
        var personId = member.PersonId;
        // soft-delete keeps the membership as a history entry (exit date)
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        db.PersonGroupMembers.Remove(member);
        await db.SaveChangesAsync(cancellationToken);
        await GroupColleaguesSyncAsync(db, personId, cancellationToken);
        await tx.CommitAsync(cancellationToken);
        await threat.NewCalculatePersonScoreAsync(personId, cancellationToken);
    }

    public async Task<List<PersonGroupAgent>> GetAgentsAsync(string groupId, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.PersonGroupAgents
            .Where(a => a.PersonGroupId == groupId)
            .Include(a => a.Agent)
            .OrderByDescending(a => a.IsInvestigationLead)
            .ThenBy(a => a.Agent!.Codename)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<PersonGroupAgent>> GetInvestigationLeadAsync(string groupId, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.PersonGroupAgents
            .Where(a => a.PersonGroupId == groupId && a.IsInvestigationLead)
            .Include(a => a.Agent)
            .OrderBy(a => a.Agent!.Codename)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<PersonGroupAgent>> GetInvestigationLeadAsync(string groupId, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await Visibility.IsRecordVisibleAsync(db, nameof(PersonGroup), groupId, scope, cancellationToken))
        {
            return [];
        }
        return await db.PersonGroupAgents
            .Where(a => a.PersonGroupId == groupId && a.IsInvestigationLead)
            .Include(a => a.Agent)
            .OrderBy(a => a.Agent!.Codename)
            .ToListAsync(cancellationToken);
    }

    public async Task AgentAllocateAsync(string groupId, string agentId, bool asInvestigationLead, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var group = await db.PersonGroups.FirstOrDefaultAsync(g => g.Id == groupId, cancellationToken)
            ?? throw new InvalidOperationException($"Personengruppe '{groupId}' nicht gefunden.");
        await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(PersonGroup), group.Id, group.SecrecyLevel, cancellationToken);
        await RequireLeadershipOrELAsync(db, groupId, actor, cancellationToken);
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
        if (await db.PersonGroupAgents.AnyAsync(a => a.PersonGroupId == groupId && a.AgentId == agentId, cancellationToken))
        {
            throw new InvalidOperationException("Dieser Agent ist der Gruppe bereits zugeteilt.");
        }

        db.PersonGroupAgents.Add(new PersonGroupAgent
        {
            PersonGroupId = groupId,
            AgentId = agentId,
            IsInvestigationLead = asInvestigationLead,
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task AgentRemoveAsync(string allocationId, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var allocation = await db.PersonGroupAgents.Include(a => a.PersonGroup).FirstOrDefaultAsync(a => a.Id == allocationId, cancellationToken);
        if (allocation is null)
        {
            return;
        }
        if (allocation.PersonGroup is { } allocGroup)
        {
            await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(PersonGroup), allocGroup.Id, allocGroup.SecrecyLevel, cancellationToken);
        }
        await RequireLeadershipOrELAsync(db, allocation.PersonGroupId, actor, cancellationToken);
        db.PersonGroupAgents.Remove(allocation);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task InvestigationLeadSetAsync(string allocationId, bool @is, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        // leadership-only
        Permission.RequireLeadership(actor);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var allocation = await db.PersonGroupAgents.FirstOrDefaultAsync(a => a.Id == allocationId, cancellationToken)
            ?? throw new InvalidOperationException("Zuteilung nicht gefunden.");
        await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(PersonGroup), allocation.PersonGroupId, cancellationToken);
        allocation.IsInvestigationLead = @is;
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Throws unless the actor is leadership or an investigation lead of this group.</summary>
    private static async Task RequireLeadershipOrELAsync(AppDbContext db, string groupId, ClaimsPrincipal actor, CancellationToken cancellationToken)
    {
        if (actor.IsLeadership())
        {
            return;
        }
        var agentId = actor.GetAgentId();
        var isEL = agentId is not null && await db.PersonGroupAgents
            .AnyAsync(a => a.PersonGroupId == groupId && a.AgentId == agentId && a.IsInvestigationLead, cancellationToken);
        if (!isEL)
        {
            throw new UnauthorizedAccessException(
                "Agents zuteilen oder entfernen dürfen nur die Führung oder ein Ermittlungsleiter dieser Akte.");
        }
    }

    public async Task<PersonGroupProgress> GetProgressAsync(string groupId, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        // join to People so the soft-delete filter counts only members with a live record
        var captured = await db.PersonGroupMembers
            .Where(m => m.PersonGroupId == groupId)
            .Join(db.People, m => m.PersonId, p => p.Id, (m, p) => m.Id)
            .CountAsync(cancellationToken);
        var estimated = await db.PersonGroups
            .Where(g => g.Id == groupId)
            .Select(g => g.EstimatedMemberCount)
            .FirstOrDefaultAsync(cancellationToken);
        return new PersonGroupProgress(captured, estimated);
    }

    public async Task<PersonGroupProgress> GetProgressAsync(string groupId, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await Visibility.IsRecordVisibleAsync(db, nameof(PersonGroup), groupId, scope, cancellationToken)
            ? await GetProgressAsync(groupId, cancellationToken)
            : new PersonGroupProgress(0, null);
    }

    public async Task<List<AuditLog>> GetHistoryAsync(string groupId, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await Visibility.IsRecordVisibleAsync(db, nameof(PersonGroup), groupId, scope, cancellationToken))
        {
            return new();
        }
        var memberIds = await db.PersonGroupMembers
            .Where(m => m.PersonGroupId == groupId)
            .Select(m => m.Id)
            .ToListAsync(cancellationToken);
        var agentAllocationIds = await db.PersonGroupAgents
            .Where(a => a.PersonGroupId == groupId)
            .Select(a => a.Id)
            .ToListAsync(cancellationToken);

        // manual links touching this group, including removed ones so their delete entry shows
        var relationIds = await db.Links
            .IgnoreQueryFilters()
            .Where(v => !v.Automatic
                && ((v.SourceType == nameof(PersonGroup) && v.SourceId == groupId)
                 || (v.TargetType == nameof(PersonGroup) && v.TargetId == groupId)))
            .Select(v => v.Id)
            .ToListAsync(cancellationToken);

        var ids = new HashSet<string>(memberIds) { groupId };
        ids.UnionWith(agentAllocationIds);
        ids.UnionWith(relationIds);
        var types = new[] { nameof(PersonGroup), nameof(PersonGroupMember), nameof(PersonGroupAgent), nameof(Link), nameof(SapGrant) };

        // links may leak
        var hidden = await LogVisibility.HiddenAsync(db, scope, cancellationToken);
        return await db.AuditLogs.OnlyReadableHistory(db, hidden)
            .Where(a => types.Contains(a.EntityType) && ids.Contains(a.EntityId))
            .OrderByDescending(a => a.Timestamp)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<PersonGroupPhoto>> GetPhotosAsync(string groupId, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        // Title image first, then by capture time.
        return await db.PersonGroupPhotos
            .Where(f => f.PersonGroupId == groupId)
            .OrderByDescending(f => f.IsTitleImage)
            .ThenBy(f => f.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<PersonGroupPhoto?> GetPhotoWithGroupAsync(string photoId, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var photo = await db.PersonGroupPhotos.Include(f => f.PersonGroup).FirstOrDefaultAsync(f => f.Id == photoId, cancellationToken);
        if (photo?.PersonGroup is null)
        {
            return null;
        }
        if (scope.PartnerAgency is { } agency)
        {
            // partners: parent visible AND (whole-record or this photo released)
            return await PartnerVisibility.IsChildVisibleToPartnerAsync(db, nameof(PersonGroup), photo.PersonGroupId, nameof(PersonGroupPhoto), photoId, agency, scope.MeId, cancellationToken)
                ? photo
                : null;
        }
        return await RecordVisibility.CanSeeLoadedAsync(db, nameof(PersonGroup), photo.PersonGroupId, photo.PersonGroup.SecrecyLevel,
            scope.Clearance, cancellationToken) ? photo : null;
    }

    public async Task<PersonGroupPhoto> PhotoAddAsync(string groupId, Stream content, string originalName, string contentType, long size, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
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
        var group = await db.PersonGroups.FirstOrDefaultAsync(g => g.Id == groupId, cancellationToken)
            ?? throw new InvalidOperationException($"Personengruppe '{groupId}' nicht gefunden.");
        await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(PersonGroup), group.Id, group.SecrecyLevel, cancellationToken);

        // The first photo becomes the title image automatically.
        var isFirst = !await db.PersonGroupPhotos.AnyAsync(f => f.PersonGroupId == groupId, cancellationToken);

        var fileName = await photoStorage.SaveAsync(content, contentType, cancellationToken);
        var photo = new PersonGroupPhoto
        {
            PersonGroupId = groupId,
            FileNameSaved = fileName,
            OriginalName = originalName,
            ContentType = contentType,
            SizeBytes = size,
            IsTitleImage = isFirst,
            CreatedAt = DateTime.UtcNow,
            CreatedById = actor.GetAgentId(),
        };
        db.PersonGroupPhotos.Add(photo);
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
        var photo = await db.PersonGroupPhotos.Include(f => f.PersonGroup).FirstOrDefaultAsync(f => f.Id == photoId, cancellationToken);
        if (photo is null)
        {
            return;
        }
        if (photo.PersonGroup is { } photoGroup)
        {
            await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(PersonGroup), photoGroup.Id, photoGroup.SecrecyLevel, cancellationToken);
        }
        // The title image is the record's profile picture: hand it on instead of leaving the file blank.
        if (photo.IsTitleImage)
        {
            var remaining = await db.PersonGroupPhotos
                .Where(f => f.PersonGroupId == photo.PersonGroupId && f.Id != photoId)
                .ToListAsync(cancellationToken);
            if (RecordAvatar.Successor(remaining) is { } successor)
            {
                successor.IsTitleImage = true;
            }
        }
        // Remove the DB record first, then the file, so a storage error leaves no record pointing at a missing file.
        db.PersonGroupPhotos.Remove(photo);
        await db.SaveChangesAsync(cancellationToken);
        photoStorage.Delete(photo.FileNameSaved);
    }

    public async Task AsTitleImageSetAsync(string photoId, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var photo = await db.PersonGroupPhotos.Include(f => f.PersonGroup).FirstOrDefaultAsync(f => f.Id == photoId, cancellationToken)
            ?? throw new InvalidOperationException($"Foto '{photoId}' nicht gefunden.");
        if (photo.PersonGroup is { } photoGroup)
        {
            await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(PersonGroup), photoGroup.Id, photoGroup.SecrecyLevel, cancellationToken);
        }

        // Exactly one title image per group: clear all siblings, mark this one.
        var siblings = await db.PersonGroupPhotos.Where(f => f.PersonGroupId == photo.PersonGroupId).ToListAsync(cancellationToken);
        foreach (var g in siblings)
        {
            g.IsTitleImage = g.Id == photoId;
        }
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Syncs the person's automatic group-colleague links: one exists iff two people share a group.</summary>
    private static async Task GroupColleaguesSyncAsync(AppDbContext db, string personId, CancellationToken cancellationToken)
    {
        var myGroups = await db.PersonGroupMembers
            .Where(m => m.PersonId == personId)
            .Select(m => m.PersonGroupId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var should = myGroups.Count == 0
            ? new List<string>()
            : await db.PersonGroupMembers
                .Where(m => myGroups.Contains(m.PersonGroupId) && m.PersonId != personId)
                .Select(m => m.PersonId)
                .Distinct()
                .ToListAsync(cancellationToken);

        await ColleaguesSync.SyncAsync(db, personId, ColleaguesSync.GroupColleague, should, cancellationToken);
    }
}
