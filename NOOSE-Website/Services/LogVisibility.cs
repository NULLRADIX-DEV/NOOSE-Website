using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Abductions;
using NOOSE_Website.Data.Entities.Agents;
using NOOSE_Website.Data.Entities.Cases;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.DrugRoutes;
using NOOSE_Website.Data.Entities.Evidence;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.Groups;
using NOOSE_Website.Data.Entities.Informants;
using NOOSE_Website.Data.Entities.Investigations;
using NOOSE_Website.Data.Entities.Llm;
using NOOSE_Website.Data.Entities.Operations;
using NOOSE_Website.Data.Entities.Parties;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Data.Entities.Personnel;
using NOOSE_Website.Data.Entities.Public;
using NOOSE_Website.Data.Entities.Requests;
using NOOSE_Website.Data.Entities.Warrants;
using NOOSE_Website.Data.Entities.Watchlist;
using NOOSE_Website.Infrastructure.Audit;
using NOOSE_Website.Models.Abstractions;

namespace NOOSE_Website.Services;

/// <summary>Which change-log and access-log rows a viewer may read: never further than the record behind a row.</summary>
/// <remarks>
/// <para>Leadership reads both logs, a wider circle than the audience of a restricted record, and the field values of
/// a change are the record's content. A row of a child follows its record; the child's own table says which.</para>
/// <para>A child that carries record content and is gone from its table resolves to nothing and stays hidden. A plain
/// agent assignment carries none, so its rows stay once it is gone. Types that follow no record are left alone.</para>
/// <para>What is hidden is loaded first and written into the statement: asking the rule per child type made it grow
/// to hundreds of subqueries.</para>
/// </remarks>
public static class LogVisibility
{
    /// <summary>One reference a child row makes to a record; an empty one hides nothing.</summary>
    private sealed class ChildRef
    {
        public string Id { get; init; } = string.Empty;
        public string? RecordType { get; init; }
        public string? RecordId { get; init; }
    }

    /// <summary>Audit rows without the ones that name a SAP list, unless the viewer sees every level.</summary>
    public static IQueryable<AuditLog> WithoutSapLists(this IQueryable<AuditLog> rows, ClearanceScope scope)
        => scope.SeesAll ? rows : rows.Where(a => a.EntityType != nameof(SapGrant));

    /// <summary>Audit rows without the clearance grants, unless the viewer reads those of others.</summary>
    public static IQueryable<AuditLog> WithoutClearanceGrants(this IQueryable<AuditLog> rows, ClearanceGrantAudience audience)
        => audience.ReadsOthers ? rows : rows.Where(a => a.EntityType != nameof(AgentClearanceGrant));

    /// <summary>What this viewer may not read, trash included, in one round trip; none for who sees every level.</summary>
    public static async Task<HiddenRecords> HiddenAsync(AppDbContext db, ViewerScope scope, CancellationToken cancellationToken = default)
        => scope.Clearance.SeesAll
            ? HiddenRecords.None
            : HiddenRecords.Of(await HiddenQuery(db, scope).ToListAsync(cancellationToken), ClearanceGrantAudience.Of(scope));

    /// <summary>The query behind <see cref="HiddenAsync"/>: one UNION ALL branch per type.</summary>
    public static IQueryable<HiddenRecords.Reference> HiddenQuery(AppDbContext db, ViewerScope scope)
    {
        var parents = Parents(db, scope);
        IQueryable<HiddenRecords.Reference>? all = null;
        foreach (var (type, ids) in Tables(db))
        {
            var readable = parents[type];
            var hidden = ids.Where(id => !readable.Contains(id)).Select(id => new HiddenRecords.Reference { Type = type, Id = id });
            all = all is null ? hidden : all.Concat(hidden);
        }
        return all!;
    }

    /// <summary>Change-log rows of records the viewer may open; SAP list rows only for who sees every level.</summary>
    public static IQueryable<AuditLog> OnlyReadable(this IQueryable<AuditLog> rows, AppDbContext db, HiddenRecords hidden)
        => hidden.SeesAll ? rows : Filter(rows.Where(a => a.EntityType != nameof(SapGrant)), db, hidden);

    /// <summary>The same for the history of one record the viewer already sees; its own SAP list rows stay.</summary>
    public static IQueryable<AuditLog> OnlyReadableHistory(this IQueryable<AuditLog> rows, AppDbContext db, HiddenRecords hidden)
        => hidden.SeesAll ? rows : Filter(rows, db, hidden);

    /// <summary>Access-log rows of records the viewer may open, exports and shares of a record included.</summary>
    public static IQueryable<AccessLog> OnlyReadable(this IQueryable<AccessLog> rows, AppDbContext db, HiddenRecords hidden)
    {
        if (hidden.SeesAll)
        {
            return rows;
        }
        // logged as type:id
        foreach (var type in Tables(db).Keys)
        {
            var gone = hidden.Ids(type);
            if (gone.Count > 0)
            {
                var prefix = type + ":";
                var start = prefix.Length;
                rows = rows.Where(a => !a.EntityId.StartsWith(prefix) || !gone.Contains(a.EntityId.Substring(start)));
            }
        }
        foreach (var (type, left) in Entries(db, hidden))
        {
            var prefix = type + ":";
            var start = prefix.Length;
            rows = rows.Where(a => !a.EntityId.StartsWith(prefix) || left.Contains(a.EntityId.Substring(start)));
        }
        return Filter(rows, db, hidden);
    }

    /// <summary>Ids of one type the viewer may read, trashed ones included; null for a type that follows no record.</summary>
    /// <remarks>Covers the nine record types and the entries on them that carry links, sources or comments of their own.</remarks>
    public static IQueryable<string>? ReadableIds(AppDbContext db, string type, ViewerScope scope)
        => Parents(db, scope).GetValueOrDefault(type);

    /// <summary>True for a type <see cref="ReadableIds"/> covers.</summary>
    public static bool IsParent(string type)
        => RecordVisibility.CarriesLevel(type) || type is nameof(PersonDoc) or nameof(Observation) or nameof(Warrant)
            or nameof(Informant) or nameof(EvidenceEntry) or nameof(AgentAbduction);

    /// <summary>Rows of any table whose reference is no hidden record and no entry on a hidden person.</summary>
    /// <remarks>For counts over links, tags and the like. A reference to anything else stays, a missing one too.
    /// Live rows only, and no other soft-deleted table may join the same statement.</remarks>
    public static IQueryable<T> WithoutHidden<T>(this IQueryable<T> rows, AppDbContext db, HiddenRecords hidden,
        Expression<Func<T, string>> type, Expression<Func<T, string>> id)
    {
        IQueryable<T> Keep(IQueryable<T> source, Expression<Func<string, string, bool>> rule)
        {
            var row = type.Parameters[0];
            var body = ReplacingExpressionVisitor.Replace(rule.Parameters[0], type.Body, rule.Body);
            body = ReplacingExpressionVisitor.Replace(rule.Parameters[1],
                ReplacingExpressionVisitor.Replace(id.Parameters[0], row, id.Body), body);
            return source.Where(Expression.Lambda<Func<T, bool>>(body, row));
        }

        foreach (var recordType in hidden.Types)
        {
            var gone = hidden.Ids(recordType);
            rows = Keep(rows, (t, i) => t != recordType || !gone.Contains(i));
        }
        var people = hidden.Ids(nameof(Person));
        if (people.Count > 0)
        {
            // the trashed entries below switch the filter off for the whole statement
            if (typeof(ISoftDelete).IsAssignableFrom(typeof(T)))
            {
                var row = type.Parameters[0];
                rows = rows.Where(Expression.Lambda<Func<T, bool>>(
                    Expression.Not(Expression.Property(row, nameof(ISoftDelete.IsDeleted))), row));
            }
            var docs = db.PersonDocs.IgnoreQueryFilters().Where(x => people.Contains(x.PersonId)).Select(x => x.Id);
            var observations = db.Observations.IgnoreQueryFilters().Where(x => people.Contains(x.PersonId)).Select(x => x.Id);
            rows = Keep(rows, (t, i) => t != nameof(PersonDoc) || !docs.Contains(i));
            rows = Keep(rows, (t, i) => t != nameof(Observation) || !observations.Contains(i));
        }
        return rows;
    }

    /// <summary>Links with no hidden record at either end.</summary>
    public static IQueryable<Link> WithoutHidden(this IQueryable<Link> links, AppDbContext db, HiddenRecords hidden)
        => links.WithoutHidden(db, hidden, l => l.SourceType, l => l.SourceId)
            .WithoutHidden(db, hidden, l => l.TargetType, l => l.TargetId);

    private static Dictionary<string, IQueryable<string>> Records(AppDbContext db, ViewerScope scope)
    {
        // the trash keeps its audience
        IQueryable<string> Ids<T>(IQueryable<T> set) where T : class, IClassifiableRecord
            => set.IgnoreQueryFilters().OnlyVisible(db, scope.Clearance).Select(x => x.Id);

        return new Dictionary<string, IQueryable<string>>(StringComparer.Ordinal)
        {
            [nameof(Person)] = Ids(db.People),
            [nameof(Faction)] = Ids(db.Factions),
            [nameof(PersonGroup)] = Ids(db.PersonGroups),
            [nameof(Party)] = Ids(db.Parties),
            [nameof(DrugRoute)] = Ids(db.DrugRoutes),
            [nameof(Operation)] = Ids(db.Operations),
            [nameof(Case)] = Ids(db.Cases),
            [nameof(LibraryFile)] = Ids(db.LibraryFiles),
            // all three layers
            [nameof(Document)] = db.Documents.IgnoreQueryFilters().OnlyVisible(db, scope).Select(d => d.Id),
        };
    }

    /// <summary>The records plus the entries that follow them and have children of their own.</summary>
    private static Dictionary<string, IQueryable<string>> Parents(AppDbContext db, ViewerScope scope)
    {
        var records = Records(db, scope);
        var people = records[nameof(Person)];
        var factions = records[nameof(Faction)];
        var groups = records[nameof(PersonGroup)];
        var cases = records[nameof(Case)];
        // as InvestigationAccess: leadership reads every investigation
        var allInvestigations = !scope.IsPartner && scope.MayAllTaskforces;
        return new Dictionary<string, IQueryable<string>>(records, StringComparer.Ordinal)
        {
            [nameof(PersonDoc)] = db.PersonDocs.IgnoreQueryFilters().Where(d => people.Contains(d.PersonId)).Select(d => d.Id),
            [nameof(Observation)] = db.Observations.IgnoreQueryFilters().Where(o => people.Contains(o.PersonId)).Select(o => o.Id),
            [nameof(Warrant)] = db.Warrants.IgnoreQueryFilters()
                .Where(w => people.Contains(w.PersonId) && (w.CaseId == null || cases.Contains(w.CaseId))
                    && (allInvestigations || w.InvestigationId == null)).Select(w => w.Id),
            [nameof(Informant)] = db.Informants.IgnoreQueryFilters()
                .Where(i => (i.PersonId == null || people.Contains(i.PersonId)) && (i.FactionId == null || factions.Contains(i.FactionId)))
                .Select(i => i.Id),
            [nameof(EvidenceEntry)] = db.EvidenceEntries.IgnoreQueryFilters()
                .Where(e => e.OwnerType != nameof(Person) || people.Contains(e.OwnerId!)).Select(e => e.Id),
            [nameof(AgentAbduction)] = db.AgentAbductions.IgnoreQueryFilters()
                .Where(a => (a.PerpetratorType != nameof(Person) || people.Contains(a.PerpetratorId))
                    && (a.PerpetratorType != nameof(Faction) || factions.Contains(a.PerpetratorId))
                    && (a.PerpetratorType != nameof(PersonGroup) || groups.Contains(a.PerpetratorId))).Select(a => a.Id),
        };
    }

    /// <summary>Every stored id of the types a hidden list is loaded for, trash included.</summary>
    private static Dictionary<string, IQueryable<string>> Tables(AppDbContext db) => new(StringComparer.Ordinal)
    {
        [nameof(Person)] = db.People.IgnoreQueryFilters().Select(x => x.Id),
        [nameof(Faction)] = db.Factions.IgnoreQueryFilters().Select(x => x.Id),
        [nameof(PersonGroup)] = db.PersonGroups.IgnoreQueryFilters().Select(x => x.Id),
        [nameof(Party)] = db.Parties.IgnoreQueryFilters().Select(x => x.Id),
        [nameof(DrugRoute)] = db.DrugRoutes.IgnoreQueryFilters().Select(x => x.Id),
        [nameof(Operation)] = db.Operations.IgnoreQueryFilters().Select(x => x.Id),
        [nameof(Case)] = db.Cases.IgnoreQueryFilters().Select(x => x.Id),
        [nameof(LibraryFile)] = db.LibraryFiles.IgnoreQueryFilters().Select(x => x.Id),
        [nameof(Document)] = db.Documents.IgnoreQueryFilters().Select(x => x.Id),
        [nameof(Warrant)] = db.Warrants.IgnoreQueryFilters().Select(x => x.Id),
        [nameof(Informant)] = db.Informants.IgnoreQueryFilters().Select(x => x.Id),
        [nameof(EvidenceEntry)] = db.EvidenceEntries.IgnoreQueryFilters().Select(x => x.Id),
        [nameof(AgentAbduction)] = db.AgentAbductions.IgnoreQueryFilters().Select(x => x.Id),
    };

    /// <summary>The entries a reference is looked up for in their table: many per person, or deletable for good.</summary>
    /// <remarks>Everything else is only ever soft-deleted, so an id that is not hidden is a readable one.</remarks>
    private static Dictionary<string, IQueryable<string>> Entries(AppDbContext db, HiddenRecords hidden)
    {
        var evidence = hidden.Ids(nameof(EvidenceEntry));
        var left = new Dictionary<string, IQueryable<string>>(StringComparer.Ordinal)
        {
            // a cancelled food issue removes its entry
            [nameof(EvidenceEntry)] = db.EvidenceEntries.IgnoreQueryFilters().Where(x => !evidence.Contains(x.Id)).Select(x => x.Id),
        };
        var people = hidden.Ids(nameof(Person));
        if (people.Count > 0)
        {
            left[nameof(PersonDoc)] = db.PersonDocs.IgnoreQueryFilters().Where(x => !people.Contains(x.PersonId)).Select(x => x.Id);
            left[nameof(Observation)] = db.Observations.IgnoreQueryFilters().Where(x => !people.Contains(x.PersonId)).Select(x => x.Id);
        }
        return left;
    }

    private static IQueryable<T> Filter<T>(IQueryable<T> rows, AppDbContext db, HiddenRecords hidden)
        where T : class, IRecordLogRow
    {
        var people = hidden.Ids(nameof(Person));
        var factions = hidden.Ids(nameof(Faction));
        var groups = hidden.Ids(nameof(PersonGroup));
        var parties = hidden.Ids(nameof(Party));
        var routes = hidden.Ids(nameof(DrugRoute));
        var operations = hidden.Ids(nameof(Operation));
        var cases = hidden.Ids(nameof(Case));
        var documents = hidden.Ids(nameof(Document));
        var informants = hidden.Ids(nameof(Informant));
        var abductions = hidden.Ids(nameof(AgentAbduction));

        // ---- clearance grants ----
        if (hidden.Grants == default)
        {
            rows = rows.Where(a => a.EntityType != nameof(AgentClearanceGrant));
        }
        else if (!hidden.Grants.All)
        {
            rows = rows.Follow(nameof(AgentClearanceGrant),
                db.AgentClearanceGrants.IgnoreQueryFilters().OnlyReadable(hidden.Grants).Select(g => g.Id));
        }

        // ---- the records and entries themselves; one that is gone for good stays hidden ----
        foreach (var (type, ids) in Tables(db))
        {
            var gone = hidden.Ids(type);
            rows = rows.Follow(type, gone.Count == 0 ? ids : ids.Where(id => !gone.Contains(id)));
        }
        rows = rows
            .Follow(nameof(PersonDoc), db.PersonDocs.IgnoreQueryFilters().Where(x => !people.Contains(x.PersonId)).Select(x => x.Id))
            .Follow(nameof(Observation), db.Observations.IgnoreQueryFilters().Where(x => !people.Contains(x.PersonId)).Select(x => x.Id));

        // ---- fixed parent; a membership names two records ----
        rows = rows
            .Follow(nameof(PersonPhoto), db.PersonPhotos.IgnoreQueryFilters().Where(x => !people.Contains(x.PersonId)).Select(x => x.Id))
            .Follow(nameof(PersonRelation), db.PersonRelations.IgnoreQueryFilters()
                .Where(x => !people.Contains(x.PersonAId) && !people.Contains(x.PersonBId)).Select(x => x.Id))
            .Follow(nameof(FactionMember), db.FactionMembers.IgnoreQueryFilters()
                .Where(x => !factions.Contains(x.FactionId) && !people.Contains(x.PersonId)).Select(x => x.Id))
            .Follow(nameof(FactionPhoto), db.FactionPhotos.IgnoreQueryFilters().Where(x => !factions.Contains(x.FactionId)).Select(x => x.Id))
            .Follow(nameof(OeffentlichesFraktionsprofil), db.OeffentlicheFraktionsprofile.IgnoreQueryFilters()
                .Where(x => !factions.Contains(x.FactionId)).Select(x => x.Id))
            .Follow(nameof(PersonGroupMember), db.PersonGroupMembers.IgnoreQueryFilters()
                .Where(x => !groups.Contains(x.PersonGroupId) && !people.Contains(x.PersonId)).Select(x => x.Id))
            .Follow(nameof(PersonGroupPhoto), db.PersonGroupPhotos.IgnoreQueryFilters()
                .Where(x => !groups.Contains(x.PersonGroupId)).Select(x => x.Id))
            .Follow(nameof(PartyMember), db.PartyMembers.IgnoreQueryFilters()
                .Where(x => !parties.Contains(x.PartyId) && !people.Contains(x.PersonId)).Select(x => x.Id))
            .Follow(nameof(PartyPhoto), db.PartyPhotos.IgnoreQueryFilters().Where(x => !parties.Contains(x.PartyId)).Select(x => x.Id))
            .Follow(nameof(DrugRouteStation), db.DrugRouteStations.IgnoreQueryFilters()
                .Where(x => !routes.Contains(x.DrugRouteId)).Select(x => x.Id))
            .Follow(nameof(DrugRoutePerson), db.DrugRoutePeople.IgnoreQueryFilters()
                .Where(x => !routes.Contains(x.DrugRouteId) && !people.Contains(x.PersonId)).Select(x => x.Id))
            .Follow(nameof(DrugRoutePhoto), db.DrugRoutePhotos.IgnoreQueryFilters()
                .Where(x => !routes.Contains(x.DrugRouteId)).Select(x => x.Id))
            .Follow(nameof(OperationLogEntry), db.OperationLogEntries.IgnoreQueryFilters()
                .Where(x => !operations.Contains(x.OperationId)).Select(x => x.Id))
            // its text became the operation's title
            .Follow(nameof(EmergencyAlarm), db.EmergencyAlarms
                .Where(x => x.OperationId == null || !operations.Contains(x.OperationId)).Select(x => x.Id));

        // ---- entries of an entry ----
        var suspects = db.InvestigationPeople.IgnoreQueryFilters()
            .Where(x => x.PersonId == null || !people.Contains(x.PersonId)).Select(x => x.Id);
        rows = rows
            .Follow(nameof(InformantMeeting), db.InformantMeetings.IgnoreQueryFilters()
                .Where(x => !informants.Contains(x.InformantId)).Select(x => x.Id))
            .Follow(nameof(AbductionCompromise), db.AbductionCompromises
                .Where(x => !abductions.Contains(x.AbductionId)).Select(x => x.Id))
            .Follow(nameof(InvestigationPerson), suspects)
            .Follow(nameof(InvestigationInterrogation), db.InvestigationInterrogations.IgnoreQueryFilters()
                .Where(x => x.InvestigationPersonId == null || suspects.Contains(x.InvestigationPersonId)).Select(x => x.Id));

        // ---- public notices and what hangs on them ----
        var notices = db.OeffentlicheFahndungen.IgnoreQueryFilters()
            .Where(x => (x.PersonId == null || !people.Contains(x.PersonId)) && (x.FactionId == null || !factions.Contains(x.FactionId)))
            .Select(x => x.Id);
        rows = rows
            .Follow(nameof(OeffentlicheFahndung), notices)
            .Follow(nameof(FahndungEinspruch), db.FahndungEinsprueche.IgnoreQueryFilters().Where(x => notices.Contains(x.WantedId)).Select(x => x.Id))
            .Follow(nameof(Hinweis), db.Hinweise.IgnoreQueryFilters()
                .Where(x => x.WantedId == null || notices.Contains(x.WantedId)).Select(x => x.Id));

        // ---- carry no content: hidden only while the hidden record is known ----
        var hiddenNotices = db.OeffentlicheFahndungen.IgnoreQueryFilters()
            .Where(x => people.Contains(x.PersonId!) || factions.Contains(x.FactionId!)).Select(x => x.Id);
        var anyNotice = people.Count > 0 || factions.Count > 0;
        rows = rows
            .Except(factions.Count > 0, nameof(FactionAgent), db.FactionAgents.Where(x => factions.Contains(x.FactionId)).Select(x => x.Id))
            .Except(groups.Count > 0, nameof(PersonGroupAgent), db.PersonGroupAgents.Where(x => groups.Contains(x.PersonGroupId)).Select(x => x.Id))
            .Except(parties.Count > 0, nameof(PartyAgent), db.PartyAgents.Where(x => parties.Contains(x.PartyId)).Select(x => x.Id))
            .Except(operations.Count > 0, nameof(OperationAgent), db.OperationAgents.Where(x => operations.Contains(x.OperationId)).Select(x => x.Id))
            .Except(cases.Count > 0, nameof(CaseAgent), db.CaseAgents.Where(x => cases.Contains(x.CaseId)).Select(x => x.Id))
            .Except(documents.Count > 0, nameof(DocumentAccessExclusion), db.DocumentAccessExclusions.IgnoreQueryFilters()
                .Where(x => documents.Contains(x.DocumentId)).Select(x => x.Id))
            .Except(documents.Count > 0, nameof(TrainingModuleDocument), db.TrainingModuleDocuments.IgnoreQueryFilters()
                .Where(x => documents.Contains(x.DocumentId)).Select(x => x.Id))
            .Except(anyNotice, nameof(FahndungKopfgeldAnteil), db.FahndungKopfgeldAnteile
                .Where(x => hiddenNotices.Contains(x.WantedId)).Select(x => x.Id))
            .Except(anyNotice, nameof(HinweisBelohnung), db.HinweisBelohnungen
                .Where(x => hiddenNotices.Contains(x.Share!.WantedId)).Select(x => x.Id));

        // ---- polymorphic; a link and a source may name two records ----
        var entries = Entries(db, hidden);
        var listed = Tables(db).Keys.Where(type => !entries.ContainsKey(type) && hidden.Ids(type).Count > 0).ToList();
        IQueryable<string> Open(IQueryable<ChildRef> refs)
        {
            foreach (var type in listed)
            {
                var gone = hidden.Ids(type);
                refs = refs.Where(r => r.RecordType != type || !gone.Contains(r.RecordId!));
            }
            foreach (var (type, left) in entries)
            {
                refs = refs.Where(r => r.RecordType != type || left.Contains(r.RecordId!));
            }
            return refs.Select(r => r.Id);
        }
        return rows
            .Follow(nameof(Comment), Open(db.Comments.IgnoreQueryFilters()
                .Select(x => new ChildRef { Id = x.Id, RecordType = x.EntityType, RecordId = x.EntityId })))
            .Follow(nameof(Source), Open(db.Sources.IgnoreQueryFilters()
                .Select(x => new ChildRef { Id = x.Id, RecordType = x.EntityType, RecordId = x.EntityId })))
            .Follow(nameof(Source), Open(db.Sources.IgnoreQueryFilters()
                .Select(x => new ChildRef { Id = x.Id, RecordType = x.TargetType, RecordId = x.TargetId })))
            .Follow(nameof(TextImage), Open(db.TextImages.IgnoreQueryFilters()
                .Select(x => new ChildRef { Id = x.Id, RecordType = x.EntityType, RecordId = x.EntityId })))
            .Follow(nameof(PartnerShare), Open(db.PartnerShares.IgnoreQueryFilters()
                .Select(x => new ChildRef { Id = x.Id, RecordType = x.EntityType, RecordId = x.EntityId })))
            .Follow(nameof(PartnerUnitShare), Open(db.PartnerUnitShares.IgnoreQueryFilters()
                .Select(x => new ChildRef { Id = x.Id, RecordType = x.EntityType, RecordId = x.EntityId })))
            .Follow(nameof(WatchlistEntry), Open(db.Watchlists.IgnoreQueryFilters()
                .Select(x => new ChildRef { Id = x.Id, RecordType = x.EntityType, RecordId = x.EntityId })))
            .Follow(nameof(NooseiConversation), Open(db.NooseiConversations.IgnoreQueryFilters()
                .Select(x => new ChildRef { Id = x.Id, RecordType = x.AnchorEntityType, RecordId = x.AnchorEntityId })))
            .Follow(nameof(AbductionCompromise), Open(db.AbductionCompromises
                .Select(x => new ChildRef { Id = x.Id, RecordType = x.TargetType, RecordId = x.TargetId })))
            .Follow(nameof(InvestigationLink), Open(db.InvestigationLinks.IgnoreQueryFilters()
                .Select(x => new ChildRef { Id = x.Id, RecordType = x.RecordType, RecordId = x.RecordId })))
            .Follow(nameof(Followup), Open(db.Followups.IgnoreQueryFilters()
                .Select(x => new ChildRef { Id = x.Id, RecordType = x.EntityType, RecordId = x.EntityId })))
            .Follow(nameof(CustomFieldValue), Open(db.CustomFieldValues
                .Select(x => new ChildRef { Id = x.Id, RecordType = x.EntityType, RecordId = x.EntityId })))
            .Follow(nameof(Request), Open(db.Requests.IgnoreQueryFilters()
                .Select(x => new ChildRef { Id = x.Id, RecordType = x.TargetType, RecordId = x.TargetId })))
            .Follow(nameof(Link), Open(db.Links.IgnoreQueryFilters()
                .Select(x => new ChildRef { Id = x.Id, RecordType = x.SourceType, RecordId = x.SourceId })))
            .Follow(nameof(Link), Open(db.Links.IgnoreQueryFilters()
                .Select(x => new ChildRef { Id = x.Id, RecordType = x.TargetType, RecordId = x.TargetId })));
    }

    /// <summary>Rows of one type only where the id is readable.</summary>
    private static IQueryable<T> Follow<T>(this IQueryable<T> rows, string type, IQueryable<string> readable)
        where T : class, IRecordLogRow
        => rows.Where(a => a.EntityType != type || readable.Contains(a.EntityId));

    /// <summary>Rows of one type except the ids known to be hidden.</summary>
    private static IQueryable<T> Except<T>(this IQueryable<T> rows, bool any, string type, IQueryable<string> hidden)
        where T : class, IRecordLogRow
        => !any ? rows : rows.Where(a => a.EntityType != type || !hidden.Contains(a.EntityId));
}
