using System.Linq.Expressions;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.Groups;
using NOOSE_Website.Data.Entities.Parties;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Infrastructure.Audit;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Infrastructure.Threat;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.People;
using NOOSE_Website.Models.Records;
using NOOSE_Website.Services.Lists;
using NOOSE_Website.Services.Public;

namespace NOOSE_Website.Services;

/// <inheritdoc cref="IPersonService" />
public class PersonService(
    IDbContextFactory<AppDbContext> dbFactory, IFileStorageService fileStorage, IProfileSuggestionService suggestion,
    ICaseNumberService caseNumber, IThreatScoreService threat, INotificationService notifications,
    IPublicWantedService publicWanted, IRecencyService recency, IThreatScoreQueue scoreQueue,
    ISapGrantService sapGrants) : IPersonService
{
    public async Task<List<Person>> GetListAsync(ViewerScope scope, ArchiveFilter filter = ArchiveFilter.Active,
        CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await VisiblePeople(db, scope)
            .Apply(filter)
            .Include(p => p.Aliases)
            .OrderByDescending(p => p.ModifiedAt ?? p.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<ListPage<PersonListRow>> GetPageAsync(PersonListQuery query, ViewerScope scope,
        CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var cutoffs = await CutoffsAsync(now, cancellationToken);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var ordered = ListQuery(db, query, scope, cutoffs, now);
        var total = await ordered.CountAsync(cancellationToken);
        var rows = await Project(ordered.Skip(query.Request.Skip).Take(ListRequest.Clamp(query.Request.PageSize)))
            .ToListAsync(cancellationToken);
        return new ListPage<PersonListRow>(await ToRowsAsync(db, rows, cutoffs, now, cancellationToken), total);
    }

    public async Task<IReadOnlyList<PersonListRow>> GetExportAsync(PersonListQuery query, ViewerScope scope,
        CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var cutoffs = await CutoffsAsync(now, cancellationToken);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var rows = await Project(ListQuery(db, query, scope, cutoffs, now)).ToListAsync(cancellationToken);
        return await ToRowsAsync(db, rows, cutoffs, now, cancellationToken);
    }

    private async Task<RecencyCutoffs> CutoffsAsync(DateTime now, CancellationToken cancellationToken)
    {
        var settings = await recency.GetSettingsAsync(nameof(Person), cancellationToken);
        return RecencyCutoffs.From(settings, false, now);
    }

    /// <summary>Filtered, searched and ordered people query of one list request.</summary>
    public static IOrderedQueryable<Person> ListQuery(AppDbContext db, PersonListQuery q, ViewerScope scope,
        RecencyCutoffs cutoffs, DateTime now)
    {
        var level = ComputedColumns.RecencyLevelOf<Person>(cutoffs, p => p.ModifiedAt ?? p.CreatedAt,
            p => p.AgingDisabled, p => p.IsArchived);
        var map = new ListSortMap<Person>()
            .Add("aktenzeichen", p => p.CaseNumber)
            .Add("name", p => p.Name)
            .Add("aliase", p => p.Aliases.Min(a => (string?)a.AliasName))
            .Add("lebensstatus", ComputedColumns.LifeStatusRank<Person>(p => p.LifeStatus, p => p.DeadUntil, now))
            .Add("einstufung", p => p.Classification)
            .Add("gefaehrdung", p => p.ThreatScore ?? -1)
            .Add("verschluss", p => p.SecrecyLevel)
            .Add("aktualitaet", level)
            .Add("zuletzt", p => p.ModifiedAt ?? p.CreatedAt);

        var people = VisiblePeople(db, scope).Apply(q.Archive).AsNoTracking();
        if (q.Secrecy is { } secrecy)
        {
            people = people.Where(p => p.SecrecyLevel == secrecy);
        }
        if (q.Classification is { } classification)
        {
            people = people.Where(p => p.Classification == classification);
        }
        if (q.Recency is { } wanted)
        {
            people = people.Where(ComputedColumns.Is(level, wanted));
        }
        // partners skip it
        if (scope.PartnerAgency is null && q.Keeper is { } keeper)
        {
            var me = q.ActingAgentId;
            people = keeper == KeeperFilter.Mine
                ? people.Where(p => me != null && (p.KeeperId == me || p.DeputyId == me))
                : people.Where(p => p.KeeperId == null);
        }
        // partners skip it too
        if (scope.PartnerAgency is null && q.Wanted is { } onBoard)
        {
            people = people.Where(p => p.IsWanted == onBoard);
        }
        if (ListSearch.Pattern(q.Request.Search) is { } pattern)
        {
            // places and looks sit in sections a partner unit may hide
            people = scope.PartnerAgency is null
                ? people.Where(LookSearch.Or(
                    p => EF.Functions.Like(p.Name, pattern, ListSearch.Escape)
                        || EF.Functions.Like(p.CaseNumber, pattern, ListSearch.Escape)
                        || p.Aliases.Any(a => EF.Functions.Like(a.AliasName, pattern, ListSearch.Escape))
                        || p.Locations.Any(l => EF.Functions.Like(l.Text, pattern, ListSearch.Escape))
                        || p.Observations.Any(o => o.Location != null && EF.Functions.Like(o.Location, pattern, ListSearch.Escape)),
                    PersonLook.FragmentsFor(q.Request.Search)))
                : people.Where(p => EF.Functions.Like(p.Name, pattern, ListSearch.Escape)
                    || EF.Functions.Like(p.CaseNumber, pattern, ListSearch.Escape)
                    || p.Aliases.Any(a => EF.Functions.Like(a.AliasName, pattern, ListSearch.Escape)));
        }

        var sorts = q.Request.Sorts.Count > 0 ? q.Request.Sorts : [new ListSort("gefaehrdung", true)];
        return (IOrderedQueryable<Person>)map.Apply(people, sorts, p => p.Id, p => p.ModifiedAt ?? p.CreatedAt);
    }

    /// <summary>Row projection without long text columns.</summary>
    public static IQueryable<PersonListRaw> Project(IQueryable<Person> people)
        => people.Select(p => new PersonListRaw(p.Id, p.CaseNumber, p.Name, p.IsArchived, p.LifeStatus, p.DeadUntil,
            p.Classification, p.ThreatScore, p.ThreatConfidence, p.SecrecyLevel,
            p.AgingDisabled, p.ModifiedAt ?? p.CreatedAt, p.KeeperId, p.DeputyId));

    private static async Task<IReadOnlyList<PersonListRow>> ToRowsAsync(AppDbContext db, List<PersonListRaw> rows,
        RecencyCutoffs cutoffs, DateTime now, CancellationToken cancellationToken)
    {
        var aliases = new Dictionary<string, List<string>>();
        var ids = rows.Select(r => r.Id).ToList();
        foreach (var chunk in ids.Chunk(1000))
        {
            var found = await db.Set<PersonAlias>().AsNoTracking()
                .Where(a => chunk.Contains(a.PersonId))
                .OrderBy(a => a.AliasName)
                .Select(a => new { a.PersonId, a.AliasName })
                .ToListAsync(cancellationToken);
            foreach (var a in found)
            {
                if (!aliases.TryGetValue(a.PersonId, out var list))
                {
                    aliases[a.PersonId] = list = [];
                }
                list.Add(a.AliasName);
            }
        }

        return rows.Select(r => new PersonListRow(r.Id, r.CaseNumber, r.Name, r.IsArchived,
            aliases.TryGetValue(r.Id, out var names) ? names : [], r.LifeStatus, r.DeadUntil,
            LifeStatusLogic.Effective(r.LifeStatus, r.DeadUntil, now), r.Classification, r.ThreatScore,
            r.ThreatConfidence, r.SecrecyLevel,
            cutoffs.LevelOf(r.AgingDisabled, r.IsArchived, r.Reference), r.Reference, r.KeeperId,
            r.DeputyId)).ToList();
    }

    public sealed record PersonListRaw(string Id, string CaseNumber, string Name, bool IsArchived,
        LifeStatus LifeStatus, DateTime? DeadUntil, Classification Classification, int? ThreatScore,
        int? ThreatConfidence, DocumentClassification SecrecyLevel, bool AgingDisabled,
        DateTime Reference, string? KeeperId, string? DeputyId);

    public async Task<Person?> GetDetailAsync(string id, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await Visibility.IsRecordVisibleAsync(db, nameof(Person), id, scope, cancellationToken))
        {
            return null;
        }
        var person = await db.People
            .Include(p => p.Aliases)
            .Include(p => p.PhoneNumbers)
            .Include(p => p.Vehicles)
            .Include(p => p.Locations)
            .Include(p => p.Weapons)
            .Include(p => p.Photos)
            .AsSplitQuery()
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

        if (person is null)
        {
            return null;
        }
        if (scope.PartnerAgency is { } agency)
        {
            person.ThreatDetailJson = ThreatDetailRedaction.WithoutContent(
                person.ThreatDetailJson, await PartnerVisibility.BlockedContentAsync(db, agency, cancellationToken));
            await HideMarksAsync(db, person, agency, scope.MeId, cancellationToken);
        }
        return person;
    }

    public async Task<Person?> GetHeadAsync(string id, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await Visibility.IsRecordVisibleAsync(db, nameof(Person), id, scope, cancellationToken))
        {
            return null;
        }
        var head = await HeadProjection(db.People.Where(p => p.Id == id)).FirstOrDefaultAsync(cancellationToken);
        if (head is not null && scope.PartnerAgency is { } agency)
        {
            await HideMarksAsync(db, head, agency, scope.MeId, cancellationToken);
        }
        return head;
    }

    // released photos only
    private static async Task HideMarksAsync(AppDbContext db, Person person, PartnerAgency agency, string? meId, CancellationToken cancellationToken)
    {
        var marked = person.Photos.Where(p => p.PhotoMarks is not null).ToList();
        var released = await PartnerVisibility.FilterChildrenAsync(db, nameof(Person), person.Id, nameof(PersonPhoto), marked, p => p.Id,
            agency, meId, cancellationToken);
        foreach (var photo in marked.Except(released))
        {
            photo.PhotoMarks = null;
        }
    }

    /// <summary>Head columns and light child lists of a person; no long text, no threat JSON.</summary>
    public static IQueryable<Person> HeadProjection(IQueryable<Person> people) => people.AsNoTracking()
        .Select(p => new Person
        {
            Id = p.Id,
            CaseNumber = p.CaseNumber,
            Name = p.Name,
            Look = p.Look,
            LifeStatus = p.LifeStatus,
            DeadUntil = p.DeadUntil,
            Classification = p.Classification,
            SecrecyLevel = p.SecrecyLevel,
            IsWanted = p.IsWanted,
            WantedReason = p.WantedReason,
            AgingDisabled = p.AgingDisabled,
            ThreatScore = p.ThreatScore,
            ThreatConfidence = p.ThreatConfidence,
            ScoreCalculatedAt = p.ScoreCalculatedAt,
            KeeperId = p.KeeperId,
            DeputyId = p.DeputyId,
            CreatedAt = p.CreatedAt,
            CreatedById = p.CreatedById,
            ModifiedAt = p.ModifiedAt,
            ModifiedById = p.ModifiedById,
            IsDeleted = p.IsDeleted,
            DeletedAt = p.DeletedAt,
            DeletedById = p.DeletedById,
            IsArchived = p.IsArchived,
            ArchivedAt = p.ArchivedAt,
            ArchivedById = p.ArchivedById,
            ArchiveReason = p.ArchiveReason,
            Aliases = p.Aliases.Select(a => new PersonAlias { Id = a.Id, PersonId = a.PersonId, AliasName = a.AliasName }).ToList(),
            PhoneNumbers = p.PhoneNumbers.Select(t => new PersonPhone { Id = t.Id, PersonId = t.PersonId, Number = t.Number, Designation = t.Designation }).ToList(),
            Photos = p.Photos.Select(f => new PersonPhoto
            {
                Id = f.Id, PersonId = f.PersonId, FileNameSaved = f.FileNameSaved, OriginalName = f.OriginalName,
                ContentType = f.ContentType, SizeBytes = f.SizeBytes, CreatedAt = f.CreatedAt, CreatedById = f.CreatedById,
                ModifiedAt = f.ModifiedAt, ModifiedById = f.ModifiedById, IsDeleted = f.IsDeleted, DeletedAt = f.DeletedAt,
                DeletedById = f.DeletedById, FocalPointX = f.FocalPointX, FocalPointY = f.FocalPointY, PhotoMarks = f.PhotoMarks,
            }).ToList(),
        }).AsSplitQuery();

    public async Task<PersonProfile?> GetProfileAsync(string id, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await Visibility.IsRecordVisibleAsync(db, nameof(Person), id, scope, cancellationToken))
        {
            return null;
        }
        return await ProfileProjection(db.People.Where(p => p.Id == id)).FirstOrDefaultAsync(cancellationToken);
    }

    /// <summary>Long text and child lists of a person in one split query.</summary>
    public static IQueryable<PersonProfile> ProfileProjection(IQueryable<Person> people) => people.AsNoTracking()
        .Select(p => new PersonProfile(
            p.Description,
            p.Vehicles.AsQueryable().Select(VehicleSelect).ToList(),
            p.Weapons.AsQueryable().Select(WeaponSelect).ToList(),
            p.Locations.AsQueryable().Select(LocationSelect).ToList()))
        .AsSplitQuery();

    // public for test
    public static readonly Expression<Func<PersonVehicle, PersonVehicle>> VehicleSelect =
        v => new PersonVehicle { Id = v.Id, PersonId = v.PersonId, Designation = v.Designation, LicensePlate = v.LicensePlate };
    public static readonly Expression<Func<PersonWeapon, PersonWeapon>> WeaponSelect =
        w => new PersonWeapon { Id = w.Id, PersonId = w.PersonId, Text = w.Text };
    public static readonly Expression<Func<PersonLocation, PersonLocation>> LocationSelect =
        l => new PersonLocation { Id = l.Id, PersonId = l.PersonId, Text = l.Text, Note = l.Note };

    public async Task<string?> GetThreatDetailJsonAsync(string id, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await Visibility.IsRecordVisibleAsync(db, nameof(Person), id, scope, cancellationToken))
        {
            return null;
        }
        var json = await db.People.AsNoTracking().Where(p => p.Id == id)
            .Select(p => p.ThreatDetailJson).FirstOrDefaultAsync(cancellationToken);
        return scope.PartnerAgency is { } agency
            ? ThreatDetailRedaction.WithoutContent(json, await PartnerVisibility.BlockedContentAsync(db, agency, cancellationToken))
            : json;
    }

    public async Task<PersonScore?> GetScoreAsync(string id, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await Visibility.IsRecordVisibleAsync(db, nameof(Person), id, scope, cancellationToken))
        {
            return null;
        }
        return await db.People.AsNoTracking().Where(p => p.Id == id)
            .Select(p => new PersonScore(p.ThreatScore, p.ThreatConfidence)).FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<List<Person>> GetTrashAsync(ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.People.IgnoreQueryFilters()
            .Where(p => p.IsDeleted)
            .OnlyVisible(db, scope)
            .OrderByDescending(p => p.DeletedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<Person>> SearchAsync(string? searchText, ViewerScope scope, int max = 20, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        // a picker must not offer a record that was filed away
        var query = db.People.OnlyActive().OnlyVisible(db, scope);

        var s = searchText?.Trim();
        if (!string.IsNullOrEmpty(s))
        {
            query = query.Where(p => p.Name.Contains(s) || p.CaseNumber.Contains(s));
        }

        return await query
            .OrderBy(p => p.Name)
            .Take(max)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<DuplicateHit>> FindDuplicatesAsync(string name, IEnumerable<string> phoneNumbers, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        var wanted = PersonNameMatch.Prepare(name);
        var numbers = phoneNumbers
            .Select(n => (n ?? string.Empty).Trim())
            .Where(n => n.Length > 0)
            .ToList();

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        // dialog names matches
        var visible = db.People.OnlyVisible(db, scope);

        var best = new Dictionary<string, (DuplicateReason Reason, string? Alias)>();
        void Offer(string id, DuplicateReason reason, string? alias)
        {
            if (!best.TryGetValue(id, out var current) || reason < current.Reason)
            {
                best[id] = (reason, alias);
            }
        }

        // names are compared in memory: the rule needs phonetics and edit distance
        foreach (var p in await visible.Select(p => new { p.Id, p.Name }).ToListAsync(cancellationToken))
        {
            if (PersonNameMatch.Compare(wanted, PersonNameMatch.Prepare(p.Name)) is { } reason)
            {
                Offer(p.Id, reason, null);
            }
        }
        foreach (var a in await visible.SelectMany(p => p.Aliases)
                     .Select(a => new { a.PersonId, a.AliasName }).ToListAsync(cancellationToken))
        {
            if (PersonNameMatch.Compare(wanted, PersonNameMatch.Prepare(a.AliasName)) is { } reason)
            {
                Offer(a.PersonId, reason, a.AliasName);
            }
        }
        if (numbers.Count > 0)
        {
            foreach (var id in await visible.Where(p => p.PhoneNumbers.Any(t => numbers.Contains(t.Number)))
                         .Select(p => p.Id).ToListAsync(cancellationToken))
            {
                Offer(id, DuplicateReason.SamePhone, null);
            }
        }
        if (best.Count == 0)
        {
            return new List<DuplicateHit>();
        }

        var ids = best.Keys.ToList();
        return (await db.People.Where(p => ids.Contains(p.Id)).ToListAsync(cancellationToken))
            .Select(p => new DuplicateHit(p, best[p.Id].Reason, best[p.Id].Alias))
            .OrderBy(h => h.Reason)
            .ThenBy(h => h.Person.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    public async Task<List<Person>> FindByNamesAsync(IEnumerable<string> names, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        var set = names.Select(n => (n ?? string.Empty).Trim().ToLower())
            .Where(s => s.Length > 0)
            .Distinct()
            .ToList();
        if (set.Count == 0)
        {
            return new List<Person>();
        }

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        // duplicate beats leak
        return await db.People
            .OnlyVisible(db, scope)
            .Where(p => set.Contains(p.Name.ToLower()))
            .ToListAsync(cancellationToken);
    }

    public async Task<Person> CreateAsync(PersonInput input, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        ClassificationHelper.CheckRankGate(input.Classification, actor);
        Permission.RequireMayAssignClassification(actor, input.SecrecyLevel);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);

        var person = new Person
        {
            CaseNumber = await caseNumber.NextAsync(db, "P", cancellationToken),
            Name = input.Name.Trim(),
            Description = input.Description.TrimToNull(),
            Look = PersonLook.Stored(input.Look),
            LifeStatus = input.LifeStatus,
            DeadUntil = input.LifeStatus == LifeStatus.Dead ? LifeStatusLogic.DeadUntilFrom(DateTime.UtcNow) : null,
            Classification = input.Classification,
            SecrecyLevel = input.SecrecyLevel
                ?? await DefaultClearance.ForNewAsync(db, nameof(Person), actor, cancellationToken: cancellationToken),
        };
        foreach (var list in ProfileLists)
        {
            ChildrenMap(person, input, list);
        }
        await SuggestionsStageAsync(db, person, cancellationToken);

        if (input.Classification != Classification.Unknown)
        {
            db.ClassificationHistory.Add(ClassificationHelper.Entry(nameof(Person), person.Id, input.Classification, input.ClassificationJustification, actor));
        }

        db.People.Add(person);
        await sapGrants.SetInSaveAsync(db, nameof(Person), person.Id, person.SecrecyLevel, input.SapAgentIds, actor, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        // compute the initial person score (inputs now committed)
        await threat.NewCalculatePersonScoreAsync(person.Id, cancellationToken);
        await MentionNotify.DeltaAsync(notifications, null, person.Description, "einer Personenakte",
            nameof(Person), person.Id, actor, cancellationToken);
        return person;
    }

    public async Task RefreshAsync(string id, PersonInput input, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await ApplyAsync(db, await LoadWritableAsync(db, id, actor, cancellationToken), input, actor, cancellationToken);
    }

    public async Task<FieldPatchResult<PersonField>> RefreshAsync(string id, PersonInput input, PersonInput loaded, ClaimsPrincipal actor,
        CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);

        var patches = FieldPatches.Diff(PersonFieldFormat.All, f => PersonFieldFormat.Of(f, loaded), f => PersonFieldFormat.Of(f, input));
        // untouched list stays
        var sapAgentIds = FieldPatches.ChangedSapList(input.SapAgentIds, loaded.SapAgentIds);
        FieldPatches.CarryLevel(patches, PersonField.SecrecyLevel, PersonFieldFormat.Of(PersonField.SecrecyLevel, input), sapAgentIds);
        return patches.Count == 0
            ? FieldPatchResult<PersonField>.Ok
            : await ApplyChangesAsync(id, patches, input.SecrecyReason, sapAgentIds, actor, cancellationToken);
    }

    public Task<FieldPatchResult<PersonField>> PatchFieldAsync(string id, FieldPatch<PersonField> patch, string? secrecyReason,
        ClaimsPrincipal actor, IReadOnlyList<string>? sapAgentIds = null, CancellationToken cancellationToken = default)
        => ApplyChangesAsync(id, [patch], secrecyReason, sapAgentIds, actor, cancellationToken);

    // all or nothing
    private async Task<FieldPatchResult<PersonField>> ApplyChangesAsync(string id, IReadOnlyList<FieldPatch<PersonField>> patches,
        string? secrecyReason, IReadOnlyList<string>? sapAgentIds, ClaimsPrincipal actor, CancellationToken cancellationToken)
    {
        Permission.RequireWriteAccess(actor);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var person = await LoadWritableAsync(db, id, actor, cancellationToken);
        var input = PersonInput.From(person);
        var conflicts = FieldPatches.Conflicts(patches, f => PersonFieldFormat.Of(f, input));
        if (conflicts.Count > 0)
        {
            return new FieldPatchResult<PersonField>(conflicts);
        }
        foreach (var patch in patches)
        {
            PersonFieldFormat.Set(input, patch.Field, patch.Value);
        }
        input.SecrecyReason = secrecyReason;
        input.SapAgentIds = sapAgentIds;
        await ApplyAsync(db, person, input, actor, cancellationToken);
        return FieldPatchResult<PersonField>.Ok;
    }

    private static async Task<Person> LoadWritableAsync(AppDbContext db, string id, ClaimsPrincipal actor, CancellationToken cancellationToken)
    {
        var person = await db.People
            .Include(p => p.Aliases)
            .Include(p => p.PhoneNumbers)
            .Include(p => p.Vehicles)
            .Include(p => p.Locations)
            .Include(p => p.Weapons)
            .AsSplitQuery()
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken)
            ?? throw new InvalidOperationException($"Person '{id}' nicht gefunden.");

        await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(Person), person.Id, person.SecrecyLevel, cancellationToken);
        return person;
    }

    private async Task ApplyAsync(AppDbContext db, Person person, PersonInput input, ClaimsPrincipal actor, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(input.Name))
        {
            throw new ArgumentException("Der Name darf nicht leer sein.");
        }

        var id = person.Id;
        var stored = PersonInput.From(person);
        var oldMentions = person.Description;
        var wasRestricted = person.IsRestricted;

        person.Name = input.Name.Trim();
        person.Description = input.Description.TrimToNull();
        // an unchanged look keeps its stored text
        if (PersonLook.Stored(input.Look) != PersonLook.Stored(stored.Look))
        {
            person.Look = PersonLook.Stored(input.Look);
        }
        var level = input.SecrecyLevel ?? person.SecrecyLevel;
        Permission.RequireMayAssignClassification(actor, person.SecrecyLevel, level);
        CriticalChange.NoteSecrecy(db, nameof(Person), id, person.SecrecyLevel, level, input.SecrecyReason, actor);
        person.SecrecyLevel = level;
        // running window stays
        if (input.LifeStatus != stored.LifeStatus)
        {
            person.LifeStatus = input.LifeStatus;
            person.DeadUntil = input.LifeStatus == LifeStatus.Dead ? LifeStatusLogic.DeadUntilFrom(DateTime.UtcNow) : null;
        }

        // untouched rows stay
        foreach (var list in ProfileLists.Where(f => PersonFieldFormat.Of(f, input) != PersonFieldFormat.Of(f, stored)))
        {
            db.RemoveRange(RowsOf(person, list));
            ChildrenMap(person, input, list);
        }
        await SuggestionsStageAsync(db, person, cancellationToken);

        await sapGrants.SetInSaveAsync(db, nameof(Person), id, level, input.SapAgentIds, actor, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        // weapons and fugitive status affect the person score
        scoreQueue.Enqueue(id);
        await MentionNotify.DeltaAsync(notifications, oldMentions, person.Description, "einer Personenakte",
            nameof(Person), id, actor, cancellationToken);

        // a file that just became a Verschlusssache must not stay on the public board; the read side hides it anyway,
        // this closes the row itself so the state is honest and audited
        if (!wasRestricted && person.IsRestricted)
        {
            await publicWanted.RetractForRecordAsync(id, "Die Akte hat nicht mehr die Freigabestufe „Offen“.", actor, cancellationToken);
        }
    }

    public async Task DeleteAsync(string id, string reason, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        // supervision and demo carry rank but write nothing
        Permission.RequireWriteAccess(actor);
        // delete is leadership/admin only
        Permission.RequireLeadership(actor);
        var note = CriticalChange.RequireDeletionReason(reason);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var person = await db.People.FirstOrDefaultAsync(p => p.Id == id, cancellationToken)
            ?? throw new InvalidOperationException($"Person '{id}' nicht gefunden.");
        await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(Person), person.Id, person.SecrecyLevel, cancellationToken);
        db.People.Remove(person);
        CriticalChange.NoteDeletion(db, nameof(Person), id, note, actor);
        await db.SaveChangesAsync(cancellationToken);

        // a poster for a deleted file has nothing behind it any more
        await publicWanted.RetractForRecordAsync(id, "Akte gelöscht.", actor, cancellationToken);
    }

    public async Task RestoreAsync(string id, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);
        // restore from trash is leadership/admin only
        Permission.RequireLeadership(actor);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var person = await db.People.IgnoreQueryFilters()
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken)
            ?? throw new InvalidOperationException($"Person '{id}' nicht gefunden.");
        await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(Person), person.Id, person.SecrecyLevel, cancellationToken);

        person.IsDeleted = false;
        person.DeletedAt = null;
        person.DeletedById = null;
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
        if (!await Visibility.IsRecordVisibleAsync(db, nameof(Person), id, ViewerScope.From(actor), cancellationToken))
        {
            throw new UnauthorizedAccessException("Diese Akte ist für dich nicht zugänglich.");
        }
        if (!await RecordArchive.SetArchivedAsync<Person>(db, id, archived, reason, actor, cancellationToken))
        {
            return;
        }
        // ExecuteUpdate bypasses the audit interceptor, so the row is written by hand
        var note = archived && !string.IsNullOrWhiteSpace(reason)
            ? ManualAudit.Change("Archivgrund", null, reason.Trim())
            : null;
        db.AuditLogs.Add(ManualAudit.Row(nameof(Person), id,
            archived ? AuditAction.Archived : AuditAction.Unarchived, actor, note));
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task ClassificationSetAsync(string id, Classification @new, string? justification, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);
        ClassificationHelper.CheckRankGate(@new, actor);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var person = await db.People.FirstOrDefaultAsync(p => p.Id == id, cancellationToken)
            ?? throw new InvalidOperationException($"Person '{id}' nicht gefunden.");

        await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(Person), person.Id, person.SecrecyLevel, cancellationToken);

        CriticalChange.NoteDowngrade(db, nameof(Person), id, person.Classification, @new, justification, actor);
        person.Classification = @new;
        db.ClassificationHistory.Add(ClassificationHelper.Entry(nameof(Person), id, @new, justification, actor));
        await db.SaveChangesAsync(cancellationToken);
        // classification sets the minimum score band
        await threat.NewCalculatePersonScoreAsync(id, cancellationToken);
    }

    public async Task WantedSetAsync(string id, bool wanted, string? reason, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var person = await db.People.FirstOrDefaultAsync(p => p.Id == id, cancellationToken)
            ?? throw new InvalidOperationException($"Person '{id}' nicht gefunden.");

        await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(Person), person.Id, person.SecrecyLevel, cancellationToken);

        CriticalChange.NoteWantedLift(db, id, person.IsWanted, wanted, reason, actor);
        var oldMentions = person.WantedReason;
        person.IsWanted = wanted;
        person.WantedReason = wanted && !string.IsNullOrWhiteSpace(reason) ? reason.Trim() : null;
        await db.SaveChangesAsync(cancellationToken);

        await MentionNotify.DeltaAsync(notifications, oldMentions, person.WantedReason, "einer Fahndung",
            nameof(Person), id, actor, cancellationToken);
    }

    public async Task<List<ClassificationHistory>> GetClassificationHistoryAsync(string id, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await ClassificationHelper.HistoryAsync(db, nameof(Person), id, scope, cancellationToken);
    }

    public async Task<List<PersonAffiliation>> GetAffiliationsAsync(string personId, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await Visibility.IsRecordVisibleAsync(db, nameof(Person), personId, scope, cancellationToken))
        {
            return new();
        }
        // soft-delete filter keeps only live parent records and active memberships
        var factions = await (
            from m in db.FactionMembers
            where m.PersonId == personId
            join f in db.Factions.OnlyVisible(db, scope) on m.FactionId equals f.Id
            orderby f.Name
            select new PersonAffiliation(nameof(Faction), m.Id, f.Id, f.Name, f.CaseNumber, m.Rank, m.IsLead, m.CreatedAt, (DateTime?)null, m.Status == FactionMemberStatus.Suspected))
            .ToListAsync(cancellationToken);

        var groups = await (
            from m in db.PersonGroupMembers
            where m.PersonId == personId
            join g in db.PersonGroups.OnlyVisible(db, scope) on m.PersonGroupId equals g.Id
            orderby g.Name
            select new PersonAffiliation(nameof(PersonGroup), m.Id, g.Id, g.Name, g.CaseNumber, m.Role, m.IsLead, m.CreatedAt, (DateTime?)null, false))
            .ToListAsync(cancellationToken);

        return await OnlyReleasedOrgsAsync(db, factions.Concat(groups).ToList(), scope, cancellationToken);
    }

    public async Task<Dictionary<string, List<PersonAffiliation>>> GetAffiliationsManyAsync(
        IReadOnlyList<string> personIds, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        var ids = personIds.Where(id => !string.IsNullOrWhiteSpace(id)).Distinct().ToList();
        if (ids.Count == 0)
        {
            return new();
        }
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        // same person gate as GetAffiliationsAsync, batched instead of per person
        var personQuery = db.People.Where(p => ids.Contains(p.Id));
        personQuery = scope.PartnerAgency is { } agency
            ? personQuery.OnlyPartnerVisible(db, agency, scope.MeId)
            : personQuery.OnlyVisible(db, scope);
        var visibleIds = (await personQuery.Select(p => p.Id).ToListAsync(cancellationToken)).ToHashSet();
        if (visibleIds.Count == 0)
        {
            return new();
        }

        // soft-delete filter keeps only live parent records and active memberships
        var factions = await (
            from m in db.FactionMembers
            where visibleIds.Contains(m.PersonId)
            join f in db.Factions.OnlyVisible(db, scope) on m.FactionId equals f.Id
            orderby f.Name
            select new { m.PersonId, Affiliation = new PersonAffiliation(nameof(Faction), m.Id, f.Id, f.Name, f.CaseNumber, m.Rank, m.IsLead, m.CreatedAt, (DateTime?)null, m.Status == FactionMemberStatus.Suspected) })
            .ToListAsync(cancellationToken);

        var groups = await (
            from m in db.PersonGroupMembers
            where visibleIds.Contains(m.PersonId)
            join g in db.PersonGroups.OnlyVisible(db, scope) on m.PersonGroupId equals g.Id
            orderby g.Name
            select new { m.PersonId, Affiliation = new PersonAffiliation(nameof(PersonGroup), m.Id, g.Id, g.Name, g.CaseNumber, m.Role, m.IsLead, m.CreatedAt, (DateTime?)null, false) })
            .ToListAsync(cancellationToken);

        var rows = factions.Concat(groups).ToList();
        var released = await OnlyReleasedOrgsAsync(db, rows.Select(r => r.Affiliation).ToList(), scope, cancellationToken);
        var allowed = released.Select(a => a.MemberId).ToHashSet();
        return rows.Where(r => allowed.Contains(r.Affiliation.MemberId))
            .GroupBy(r => r.PersonId)
            .ToDictionary(g => g.Key, g => g.Select(r => r.Affiliation).ToList());
    }

    public async Task<List<PersonAffiliation>> GetFormerAffiliationsAsync(string personId, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await Visibility.IsRecordVisibleAsync(db, nameof(Person), personId, scope, cancellationToken))
        {
            return new();
        }
        // filters off: re-filter
        var factions = await (
            from m in db.FactionMembers.IgnoreQueryFilters()
            where m.PersonId == personId && m.IsDeleted
            join f in db.Factions.OnlyVisible(db, scope) on m.FactionId equals f.Id
            where !f.IsDeleted
            select new PersonAffiliation(nameof(Faction), m.Id, f.Id, f.Name, f.CaseNumber, m.Rank, m.IsLead, m.CreatedAt, m.DeletedAt, m.Status == FactionMemberStatus.Suspected))
            .ToListAsync(cancellationToken);

        var groups = await (
            from m in db.PersonGroupMembers.IgnoreQueryFilters()
            where m.PersonId == personId && m.IsDeleted
            join g in db.PersonGroups.OnlyVisible(db, scope) on m.PersonGroupId equals g.Id
            where !g.IsDeleted
            select new PersonAffiliation(nameof(PersonGroup), m.Id, g.Id, g.Name, g.CaseNumber, m.Role, m.IsLead, m.CreatedAt, m.DeletedAt, false))
            .ToListAsync(cancellationToken);

        // most recent exit first
        return await OnlyReleasedOrgsAsync(db, factions.Concat(groups).OrderByDescending(z => z.EndedAt).ToList(), scope, cancellationToken);
    }

    // for partners, keep only affiliations whose org (faction/group) is released to the agency
    private static async Task<List<PersonAffiliation>> OnlyReleasedOrgsAsync(AppDbContext db, List<PersonAffiliation> items, ViewerScope scope, CancellationToken cancellationToken)
    {
        if (scope.PartnerAgency is not { } agency || items.Count == 0)
        {
            return items;
        }
        var relF = await PartnerVisibility.ReleasedParentIdsAsync(db, nameof(Faction),
            items.Where(z => z.Type == nameof(Faction)).Select(z => z.Id).ToList(), agency, scope.MeId, cancellationToken);
        var relG = await PartnerVisibility.ReleasedParentIdsAsync(db, nameof(PersonGroup),
            items.Where(z => z.Type == nameof(PersonGroup)).Select(z => z.Id).ToList(), agency, scope.MeId, cancellationToken);
        return items.Where(z => (z.Type == nameof(Faction) && relF.Contains(z.Id))
                             || (z.Type == nameof(PersonGroup) && relG.Contains(z.Id))).ToList();
    }

    public async Task<List<DerivedRelation>> GetDerivedRelationsAsync(string personId, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await Visibility.IsRecordVisibleAsync(db, nameof(Person), personId, scope, cancellationToken))
        {
            return new();
        }
        // partners: hide fan-out
        if (scope.IsPartner)
        {
            return new();
        }

        // 1. viewer-visible orgs the person belongs to (factions + groups + parties)
        var myFactions = await db.FactionMembers
            .Where(m => m.PersonId == personId)
            .Join(db.Factions.OnlyVisible(db, scope), m => m.FactionId, f => f.Id, (m, f) => f)
            .Select(f => new { f.Id, f.Name })
            .ToListAsync(cancellationToken);
        var myGroups = await db.PersonGroupMembers
            .Where(m => m.PersonId == personId)
            .Join(db.PersonGroups.OnlyVisible(db, scope), m => m.PersonGroupId, g => g.Id, (m, g) => g)
            .Select(g => new { g.Id, g.Name })
            .ToListAsync(cancellationToken);
        var myParties = await db.PartyMembers
            .Where(m => m.PersonId == personId)
            .Join(db.Parties.OnlyVisible(db, scope), m => m.PartyId, p => p.Id, (m, p) => p)
            .Select(p => new { p.Id, p.Name })
            .ToListAsync(cancellationToken);

        var orgNames = new Dictionary<string, string>();
        foreach (var f in myFactions) orgNames[$"{nameof(Faction)}|{f.Id}"] = f.Name;
        foreach (var g in myGroups) orgNames[$"{nameof(PersonGroup)}|{g.Id}"] = g.Name;
        foreach (var p in myParties) orgNames[$"{nameof(Party)}|{p.Id}"] = p.Name;
        if (orgNames.Count == 0)
        {
            return new();
        }

        // 2. alliance/conflict links involving one of those orgs
        var myOrgIds = myFactions.Select(f => f.Id)
            .Concat(myGroups.Select(g => g.Id))
            .Concat(myParties.Select(p => p.Id))
            .ToList();
        var raw = await db.Links
            .Where(v => (v.Kind == LinkKind.Alliance || v.Kind == LinkKind.Conflict)
                     && (myOrgIds.Contains(v.SourceId) || myOrgIds.Contains(v.TargetId)))
            .Select(v => new { v.SourceType, v.SourceId, v.TargetType, v.TargetId, v.Kind })
            .ToListAsync(cancellationToken);

        // per link, pick own side and the partner org
        var partner = new List<(string SourceKey, string PartnerType, string PartnerId, LinkKind Kind)>();
        foreach (var v in raw)
        {
            var sourceKey = $"{v.SourceType}|{v.SourceId}";
            var targetKey = $"{v.TargetType}|{v.TargetId}";
            if (orgNames.ContainsKey(sourceKey))
            {
                partner.Add((sourceKey, v.TargetType, v.TargetId, v.Kind));
            }
            else if (orgNames.ContainsKey(targetKey))
            {
                partner.Add((targetKey, v.SourceType, v.SourceId, v.Kind));
            }
        }
        if (partner.Count == 0)
        {
            return new();
        }

        var partnerFactionIds = partner.Where(p => p.PartnerType == nameof(Faction)).Select(p => p.PartnerId).Distinct().ToList();
        var partnerGroupsIds = partner.Where(p => p.PartnerType == nameof(PersonGroup)).Select(p => p.PartnerId).Distinct().ToList();
        var partnerPartyIds = partner.Where(p => p.PartnerType == nameof(Party)).Select(p => p.PartnerId).Distinct().ToList();
        var partnerFactions = (await db.Factions.OnlyVisible(db, scope)
            .Where(f => partnerFactionIds.Contains(f.Id))
            .Select(f => new { f.Id, f.Name }).ToListAsync(cancellationToken)).ToDictionary(f => f.Id, f => f.Name);
        var partnerGroups = (await db.PersonGroups.OnlyVisible(db, scope)
            .Where(g => partnerGroupsIds.Contains(g.Id))
            .Select(g => new { g.Id, g.Name }).ToListAsync(cancellationToken)).ToDictionary(g => g.Id, g => g.Name);
        var partnerParties = (await db.Parties.OnlyVisible(db, scope)
            .Where(p => partnerPartyIds.Contains(p.Id))
            .Select(p => new { p.Id, p.Name }).ToListAsync(cancellationToken)).ToDictionary(p => p.Id, p => p.Name);

        // 4. members of the partner orgs (person ids per partner)
        var visibleFactionIds = partnerFactions.Keys.ToList();
        var visibleGroupsIds = partnerGroups.Keys.ToList();
        var visiblePartyIds = partnerParties.Keys.ToList();
        var factionMembers = await db.FactionMembers
            .Where(m => visibleFactionIds.Contains(m.FactionId))
            .Select(m => new { m.FactionId, m.PersonId }).ToListAsync(cancellationToken);
        var groupsMembers = await db.PersonGroupMembers
            .Where(m => visibleGroupsIds.Contains(m.PersonGroupId))
            .Select(m => new { m.PersonGroupId, m.PersonId }).ToListAsync(cancellationToken);
        var partyMembers = await db.PartyMembers
            .Where(m => visiblePartyIds.Contains(m.PartyId))
            .Select(m => new { m.PartyId, m.PersonId }).ToListAsync(cancellationToken);
        var membersPerPartner = factionMembers.GroupBy(m => m.FactionId).ToDictionary(g => g.Key, g => g.Select(x => x.PersonId).ToList());
        foreach (var grp in groupsMembers.GroupBy(m => m.PersonGroupId))
        {
            membersPerPartner[grp.Key] = grp.Select(x => x.PersonId).ToList();
        }
        foreach (var grp in partyMembers.GroupBy(m => m.PartyId))
        {
            membersPerPartner[grp.Key] = grp.Select(x => x.PersonId).ToList();
        }

        // 5. build candidates (deduped per (person, kind); exclude self)
        var candidates = new Dictionary<(string PersonId, LinkKind Kind), (string SourceName, string PartnerName)>();
        foreach (var p in partner)
        {
            var partnerName = p.PartnerType switch
            {
                nameof(Faction) => partnerFactions.TryGetValue(p.PartnerId, out var fn) ? fn : null,
                nameof(PersonGroup) => partnerGroups.TryGetValue(p.PartnerId, out var gn) ? gn : null,
                nameof(Party) => partnerParties.TryGetValue(p.PartnerId, out var pn) ? pn : null,
                _ => null,
            };
            if (partnerName is null || !membersPerPartner.TryGetValue(p.PartnerId, out var mids))
            {
                continue;
            }
            var sourceName = orgNames[p.SourceKey];
            foreach (var mid in mids)
            {
                if (mid == personId)
                {
                    continue;
                }
                candidates.TryAdd((mid, p.Kind), (sourceName, partnerName));
            }
        }
        if (candidates.Count == 0)
        {
            return new();
        }

        var personIds = candidates.Keys.Select(k => k.PersonId).Distinct().ToList();
        var people = (await db.People.OnlyVisible(db, scope)
            .Where(p => personIds.Contains(p.Id))
            .Select(p => new { p.Id, p.Name, p.CaseNumber }).ToListAsync(cancellationToken))
            .ToDictionary(p => p.Id);

        var result = new List<DerivedRelation>();
        foreach (var ((pid, kind), (sourceName, partnerName)) in candidates)
        {
            if (!people.TryGetValue(pid, out var person))
            {
                continue;
            }
            result.Add(new DerivedRelation(kind, person.Id, person.Name, person.CaseNumber, sourceName, partnerName));
        }
        return result
            .OrderBy(e => e.Kind)
            .ThenBy(e => e.PersonName)
            .ToList();
    }

    public async Task<PersonPhoto> PhotoAddAsync(string personId, Stream content, string originalName, string contentType, long size, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        if (!fileStorage.IsAllowedType(contentType))
        {
            throw new InvalidOperationException($"Dateityp '{contentType}' ist nicht erlaubt.");
        }
        // enforce size limit server-side against disk-filling
        if (size > fileStorage.MaxBytes)
        {
            throw new InvalidOperationException($"Datei zu groß (max. {fileStorage.MaxBytes / (1024 * 1024)} MB).");
        }

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        // check existence and visibility before writing any file
        var person = await db.People.FirstOrDefaultAsync(p => p.Id == personId, cancellationToken)
            ?? throw new InvalidOperationException($"Person '{personId}' nicht gefunden.");
        await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(Person), person.Id, person.SecrecyLevel, cancellationToken);

        var fileName = await fileStorage.SaveAsync(content, contentType, cancellationToken);
        var photo = new PersonPhoto
        {
            PersonId = personId,
            FileNameSaved = fileName,
            OriginalName = originalName,
            ContentType = contentType,
            SizeBytes = size,
            CreatedAt = DateTime.UtcNow,
            CreatedById = actor.GetAgentId(),
        };
        db.PersonPhotos.Add(photo);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            // roll back the written file if the insert fails
            fileStorage.Delete(fileName);
            throw;
        }
        return photo;
    }

    public async Task PhotoRemoveAsync(string photoId, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var photo = await db.PersonPhotos.Include(f => f.Person).FirstOrDefaultAsync(f => f.Id == photoId, cancellationToken);
        if (photo is null)
        {
            return;
        }
        if (photo.Person is { } photoPerson)
        {
            await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(Person), photoPerson.Id, photoPerson.SecrecyLevel, cancellationToken);
        }
        // remove the DB row (source of truth) before the file
        db.PersonPhotos.Remove(photo);
        await db.SaveChangesAsync(cancellationToken);
        fileStorage.Delete(photo.FileNameSaved);
    }

    public async Task PhotoSetFocalPointAsync(string photoId, int x, int y, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);
        x = Math.Clamp(x, 0, 100);
        y = Math.Clamp(y, 0, 100);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        // tracked save (not ExecuteUpdate) so the change is audited and surfaces on the timeline
        var photo = await db.PersonPhotos.FirstOrDefaultAsync(p => p.Id == photoId, cancellationToken);
        if (photo is null)
        {
            return;
        }
        await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(Person), photo.PersonId, cancellationToken);
        photo.FocalPointX = x;
        photo.FocalPointY = y;
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<PersonPhoto?> GetPhotoWithPersonAsync(string photoId, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var photo = await db.PersonPhotos.Include(f => f.Person).FirstOrDefaultAsync(f => f.Id == photoId, cancellationToken);
        if (photo?.Person is null)
        {
            return null;
        }
        if (scope.PartnerAgency is { } agency)
        {
            // partners: parent visible AND (whole-record or this photo released)
            return await PartnerVisibility.IsChildVisibleToPartnerAsync(db, nameof(Person), photo.PersonId, nameof(PersonPhoto), photoId, agency, scope.MeId, cancellationToken)
                ? photo
                : null;
        }
        return await RecordVisibility.CanSeeLoadedAsync(db, nameof(Person), photo.PersonId, photo.Person.SecrecyLevel,
            scope.Clearance, cancellationToken) ? photo : null;
    }

    public async Task<List<AuditLog>> GetHistoryAsync(string personId, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await Visibility.IsRecordVisibleAsync(db, nameof(Person), personId, scope, cancellationToken))
        {
            return new();
        }
        // partners: hide audit
        if (scope.IsPartner)
        {
            return new();
        }
        // collect doc ids so their audit entries appear in the record history
        var docIds = await db.PersonDocs.IgnoreQueryFilters()
            .Where(d => d.PersonId == personId)
            .Select(d => d.Id)
            .ToListAsync(cancellationToken);

        var ids = new HashSet<string>(docIds) { personId };
        var types = new[] { nameof(Person), nameof(PersonDoc), nameof(SapGrant) };

        // links may leak
        var hidden = await LogVisibility.HiddenAsync(db, scope, cancellationToken);
        return await db.AuditLogs.OnlyReadableHistory(db, hidden)
            .Where(a => types.Contains(a.EntityType) && ids.Contains(a.EntityId))
            .OrderByDescending(a => a.Timestamp)
            .ToListAsync(cancellationToken);
    }

    private static readonly PersonField[] ProfileLists =
        [PersonField.Aliases, PersonField.PhoneNumbers, PersonField.Vehicles, PersonField.Locations, PersonField.Weapons];

    private static IReadOnlyList<object> RowsOf(Person person, PersonField list) => list switch
    {
        PersonField.Aliases => [.. person.Aliases],
        PersonField.PhoneNumbers => [.. person.PhoneNumbers],
        PersonField.Vehicles => [.. person.Vehicles],
        PersonField.Locations => [.. person.Locations],
        PersonField.Weapons => [.. person.Weapons],
        _ => [],
    };

    /// <summary>Fills one profile list from the form.</summary>
    private static void ChildrenMap(Person person, PersonInput input, PersonField list)
    {
        switch (list)
        {
            case PersonField.Aliases:
                person.Aliases = input.Aliases
                    .Where(a => !string.IsNullOrWhiteSpace(a.AliasName))
                    .Select(a => new PersonAlias { PersonId = person.Id, AliasName = a.AliasName.Trim() })
                    .ToList();
                break;
            case PersonField.PhoneNumbers:
                person.PhoneNumbers = input.PhoneNumbers
                    .Where(t => !string.IsNullOrWhiteSpace(t.Number))
                    .Select(t => new PersonPhone { PersonId = person.Id, Number = t.Number.Trim(), Designation = t.Designation.TrimToNull() })
                    .ToList();
                break;
            case PersonField.Vehicles:
                person.Vehicles = input.Vehicles
                    .Where(f => !string.IsNullOrWhiteSpace(f.Designation) || !string.IsNullOrWhiteSpace(f.LicensePlate))
                    .Select(f => new PersonVehicle { PersonId = person.Id, Designation = (f.Designation ?? string.Empty).Trim(), LicensePlate = f.LicensePlate.TrimToNull() })
                    .ToList();
                break;
            case PersonField.Locations:
                person.Locations = input.Locations
                    .Where(o => !string.IsNullOrWhiteSpace(o.Text))
                    .Select(o => new PersonLocation { PersonId = person.Id, Text = o.Text.Trim(), Note = o.Note.TrimToNull() })
                    .ToList();
                break;
            case PersonField.Weapons:
                person.Weapons = input.Weapons
                    .Where(w => !string.IsNullOrWhiteSpace(w.Text))
                    .Select(w => new PersonWeapon { PersonId = person.Id, Text = w.Text.Trim() })
                    .ToList();
                break;
        }
    }

    /// <summary>Stage profile values (weapons/vehicles/locations) for the shared suggestion catalog; classified records excluded. Caller persists it.</summary>
    private async Task SuggestionsStageAsync(AppDbContext db, Person person, CancellationToken cancellationToken)
    {
        if (DocumentClassificationRules.IsRestricted(person.SecrecyLevel))
        {
            return;
        }
        await suggestion.StageAsync(db, SuggestionType.Weapon, person.Weapons.Select(w => w.Text), cancellationToken);
        await suggestion.StageAsync(db, SuggestionType.Vehicle, person.Vehicles.Select(f => f.Designation), cancellationToken);
        await suggestion.StageAsync(db, SuggestionType.Location, person.Locations.Select(o => o.Text), cancellationToken);
    }

    private static string? Empty(string? s) => s.TrimToNull();

    // scope-filtered people query
    private static IQueryable<Person> VisiblePeople(AppDbContext db, ViewerScope scope)
        => scope.PartnerAgency is { } agency
            ? db.People.OnlyPartnerVisible(db, agency, scope.MeId)
            : db.People.OnlyVisible(db, scope);
}
