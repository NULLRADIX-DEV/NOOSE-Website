using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Cases;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.DrugRoutes;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.Groups;
using NOOSE_Website.Data.Entities.Operations;
using NOOSE_Website.Data.Entities.Parties;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Models.Abstractions;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Common;

namespace NOOSE_Website.Services;

/// <summary>Moves a FAP record to Open on its way outside; never lowers any other level.</summary>
public static class ReleaseOpening
{
    private const string RuleReason = "Automatische Freigabe an Partner";

    /// <summary>Stages the move in the caller's save; false when the record is not on FAP.</summary>
    public static async Task<bool> StageAsync(AppDbContext db, string entityType, string entityId, string reason,
        ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        switch (entityType)
        {
            case nameof(Person): return Stage(db, await db.People.FirstOrDefaultAsync(x => x.Id == entityId, cancellationToken), reason, actor);
            case nameof(Faction): return Stage(db, await db.Factions.FirstOrDefaultAsync(x => x.Id == entityId, cancellationToken), reason, actor);
            case nameof(PersonGroup): return Stage(db, await db.PersonGroups.FirstOrDefaultAsync(x => x.Id == entityId, cancellationToken), reason, actor);
            case nameof(Party): return Stage(db, await db.Parties.FirstOrDefaultAsync(x => x.Id == entityId, cancellationToken), reason, actor);
            case nameof(DrugRoute): return Stage(db, await db.DrugRoutes.FirstOrDefaultAsync(x => x.Id == entityId, cancellationToken), reason, actor);
            case nameof(Operation): return Stage(db, await db.Operations.FirstOrDefaultAsync(x => x.Id == entityId, cancellationToken), reason, actor);
            case nameof(Case): return Stage(db, await db.Cases.FirstOrDefaultAsync(x => x.Id == entityId, cancellationToken), reason, actor);
            case nameof(Document): return Stage(db, await db.Documents.FirstOrDefaultAsync(x => x.Id == entityId, cancellationToken), reason, actor);
            default: return false;
        }
    }

    private static bool Stage<T>(AppDbContext db, T? record, string reason, ClaimsPrincipal actor)
        where T : class, IClassifiableRecord
    {
        if (record is null || record.SecrecyLevel != DocumentClassification.Fap)
        {
            return false;
        }
        CriticalChange.NoteSecrecy(db, typeof(T).Name, record.Id, DocumentClassification.Fap, DocumentClassification.None, reason, actor);
        // setter keeps mirrors
        db.Entry(record).Property(nameof(IClassifiableRecord.SecrecyLevel)).CurrentValue = DocumentClassification.None;
        return true;
    }

    /// <summary>Opens every FAP record a rule covers; returns how many.</summary>
    public static async Task<int> ForRuleAsync(AppDbContext db, string entityType, PartnerRuleScope scope, ClaimsPrincipal actor,
        CancellationToken cancellationToken = default)
        => scope switch
        {
            PartnerRuleScope.BadFactions => await FactionsAsync(db, BadFactions(db), actor, cancellationToken),
            // needs open faction
            PartnerRuleScope.BadFactionMembers => await FactionsAsync(db, BadFactions(db), actor, cancellationToken)
                + await PeopleAsync(db, BadFactionPeople(db), actor, cancellationToken),
            PartnerRuleScope.All when entityType == nameof(Document) => await OpenAsync(db, db.Documents, RuleReason, actor, cancellationToken),
            PartnerRuleScope.All => await AllAsync(db, entityType, RuleReason, actor, cancellationToken),
            _ => 0,
        };

    /// <summary>How many FAP records <see cref="ForRuleAsync"/> would open.</summary>
    public static async Task<int> CountForRuleAsync(AppDbContext db, string entityType, PartnerRuleScope scope,
        CancellationToken cancellationToken = default)
        => scope switch
        {
            PartnerRuleScope.BadFactions => await OnFap(BadFactions(db)).CountAsync(cancellationToken),
            PartnerRuleScope.BadFactionMembers => await OnFap(BadFactions(db)).CountAsync(cancellationToken)
                    + await OnFap(BadFactionPeople(db, includeFap: true)).CountAsync(cancellationToken),
            PartnerRuleScope.All when entityType == nameof(Document) => await OnFap(db.Documents).CountAsync(cancellationToken),
            PartnerRuleScope.All => await CountAsync(db, entityType, cancellationToken),
            _ => 0,
        };

    /// <summary>Refuses new rules that would open FAP records nobody confirmed.</summary>
    public static async Task RequireNoneOnFapAsync(AppDbContext db, IEnumerable<PartnerRuleView> rules, CancellationToken cancellationToken = default)
    {
        var count = 0;
        foreach (var rule in rules)
        {
            count += await CountForRuleAsync(db, rule.EntityType, rule.Scope, cancellationToken);
        }
        if (count > 0)
        {
            throw new ReleaseOpeningRequiredException(count);
        }
    }

    /// <summary>FAP records of one type a type-wide release covers.</summary>
    public static Task<int> CountAsync(AppDbContext db, string entityType, CancellationToken cancellationToken = default)
        => entityType switch
        {
            nameof(Person) => OnFap(db.People).CountAsync(cancellationToken),
            nameof(Faction) => OnFap(db.Factions).CountAsync(cancellationToken),
            nameof(PersonGroup) => OnFap(db.PersonGroups).CountAsync(cancellationToken),
            nameof(Party) => OnFap(db.Parties).CountAsync(cancellationToken),
            nameof(DrugRoute) => OnFap(db.DrugRoutes).CountAsync(cancellationToken),
            nameof(Operation) => OnFap(db.Operations).CountAsync(cancellationToken),
            nameof(Case) => OnFap(db.Cases).CountAsync(cancellationToken),
            nameof(Document) => OnFap(LibraryDocuments(db)).CountAsync(cancellationToken),
            _ => Task.FromResult(0),
        };

    /// <summary>Opens every FAP record of one type.</summary>
    public static Task<int> AllAsync(AppDbContext db, string entityType, string reason, ClaimsPrincipal actor,
        CancellationToken cancellationToken = default)
        => entityType switch
        {
            nameof(Person) => OpenAsync(db, db.People, reason, actor, cancellationToken),
            nameof(Faction) => OpenAsync(db, db.Factions, reason, actor, cancellationToken),
            nameof(PersonGroup) => OpenAsync(db, db.PersonGroups, reason, actor, cancellationToken),
            nameof(Party) => OpenAsync(db, db.Parties, reason, actor, cancellationToken),
            nameof(DrugRoute) => OpenAsync(db, db.DrugRoutes, reason, actor, cancellationToken),
            nameof(Operation) => OpenAsync(db, db.Operations, reason, actor, cancellationToken),
            nameof(Case) => OpenAsync(db, db.Cases, reason, actor, cancellationToken),
            nameof(Document) => OpenAsync(db, LibraryDocuments(db), reason, actor, cancellationToken),
            _ => Task.FromResult(0),
        };

    /// <summary>Opens people who just became covered by a rule on members of bad factions.</summary>
    public static async Task ForMembersAsync(AppDbContext db, IReadOnlyCollection<string> personIds, ClaimsPrincipal actor,
        CancellationToken cancellationToken = default)
    {
        if (personIds.Count == 0 || !await PartnerVisibility.HasMemberRuleAsync(db, cancellationToken))
        {
            return;
        }
        await PeopleAsync(db, BadFactionPeople(db).Where(p => personIds.Contains(p.Id)), actor, cancellationToken);
    }

    /// <summary>Opens a faction that just became bad, and its members, when a rule covers them.</summary>
    public static async Task ForFactionAsync(AppDbContext db, string factionId, ClaimsPrincipal actor,
        CancellationToken cancellationToken = default)
    {
        if (await PartnerVisibility.RulesCoverNewAsync(db, nameof(Faction), isBadFaction: true, cancellationToken))
        {
            await FactionsAsync(db, BadFactions(db).Where(f => f.Id == factionId), actor, cancellationToken);
        }
        var members = await db.FactionMembers.Where(m => m.FactionId == factionId).Select(m => m.PersonId).ToListAsync(cancellationToken);
        await ForMembersAsync(db, members, actor, cancellationToken);
    }

    private static IQueryable<Faction> BadFactions(AppDbContext db) => db.Factions.Where(f => f.IsBadFaction && !f.IsArchived);

    /// <summary>Current members of bad factions a member rule covers.</summary>
    public static IQueryable<Person> BadFactionPeople(AppDbContext db, bool includeFap = false)
        => db.People.Where(p => db.FactionMembers.Any(m => m.PersonId == p.Id && db.Factions.Any(f => f.Id == m.FactionId
            && f.IsBadFaction && !f.IsArchived && (f.SecrecyLevel == DocumentClassification.None
                || (includeFap && f.SecrecyLevel == DocumentClassification.Fap)))));

    // released singly
    private static IQueryable<Document> LibraryDocuments(AppDbContext db) => db.Documents.Where(d => d.OwnerTaskforceId == null);

    private static IQueryable<T> OnFap<T>(IQueryable<T> query) where T : class, IClassifiableRecord
        => query.Where(x => x.SecrecyLevel == DocumentClassification.Fap);

    private static Task<int> FactionsAsync(AppDbContext db, IQueryable<Faction> query, ClaimsPrincipal actor, CancellationToken ct)
        => OpenAsync(db, query, RuleReason, actor, ct);

    private static Task<int> PeopleAsync(AppDbContext db, IQueryable<Person> query, ClaimsPrincipal actor, CancellationToken ct)
        => OpenAsync(db, query, RuleReason, actor, ct);

    private static async Task<int> OpenAsync<T>(AppDbContext db, IQueryable<T> query, string reason, ClaimsPrincipal actor,
        CancellationToken cancellationToken)
        where T : class, IClassifiableRecord
    {
        // skips interceptors
        Permission.RequireWriteAccess(actor);
        var ids = await OnFap(query).Select(x => x.Id).ToListAsync(cancellationToken);
        foreach (var chunk in ids.Chunk(500))
        {
            // mirrors alike
            await db.Set<T>().Where(x => chunk.Contains(x.Id) && x.SecrecyLevel == DocumentClassification.Fap)
                .ExecuteUpdateAsync(s => s.SetProperty(
                    x => EF.Property<DocumentClassification>(x, nameof(IClassifiableRecord.SecrecyLevel)),
                    DocumentClassification.None), cancellationToken);
            foreach (var id in chunk)
            {
                CriticalChange.NoteSecrecy(db, typeof(T).Name, id, DocumentClassification.Fap, DocumentClassification.None, reason, actor);
            }
        }
        await db.SaveChangesAsync(cancellationToken);
        return ids.Count;
    }
}
