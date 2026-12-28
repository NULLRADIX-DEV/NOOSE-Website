using System.Linq.Expressions;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Abductions;
using NOOSE_Website.Data.Entities.Activities;
using NOOSE_Website.Data.Entities.Jobs;
using NOOSE_Website.Data.Entities.DrugRoutes;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.Financing;
using NOOSE_Website.Data.Entities.Food;
using NOOSE_Website.Data.Entities.Groups;
using NOOSE_Website.Data.Entities.Operations;
using NOOSE_Website.Data.Entities.Parties;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Data.Entities.Public;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Taskforces;
using NOOSE_Website.Data.Entities.Appointments;
using NOOSE_Website.Data.Entities.Cases;
using NOOSE_Website.Data.Entities.Meetings;
using NOOSE_Website.Data.Entities.Presentations;
using NOOSE_Website.Data.Entities.Warrants;
using NOOSE_Website.Infrastructure.Audit;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.People;
using NOOSE_Website.Models.Timeline;
using NOOSE_Website.Services.Public;

namespace NOOSE_Website.Services;

/// <summary>Builds unified timeline from audit and semantic sources.</summary>
public class TimelineService(IDbContextFactory<AppDbContext> dbFactory) : ITimelineService
{
    private sealed record Raw(
        DateTime Timestamp, TimelineCategory Category, string Title, string? Detail,
        string? ActorName, string? ActorId, string? Href,
        IReadOnlyList<AuditDisplay.FieldChange>? Changes, DateTime? RecordedAt = null, string? ImageUrl = null,
        PhotoMarkSet? ImageMarks = null, bool HasTime = true);

    private sealed record TimelineWindow(DateTime SinceUtc);

    public Task<IReadOnlyList<TimelineEntry>> GetTimelineAsync(
        string entityType, string entityId, ClaimsPrincipal viewer,
        CancellationToken cancellationToken = default)
        => LoadAsync(entityType, entityId, viewer, null, cancellationToken);

    public async Task<IReadOnlyList<TimelineEntry>> GetNewestAsync(
        string entityType, string entityId, ClaimsPrincipal viewer, int count,
        CancellationToken cancellationToken = default)
    {
        var loaded = await LoadAsync(entityType, entityId, viewer, null, cancellationToken, count);
        return loaded.Take(count).ToList();
    }

    public async Task<IReadOnlyList<TimelineEntry>> GetNewSinceAsync(
        string entityType, string entityId, ClaimsPrincipal viewer, DateTime sinceUtc,
        CancellationToken cancellationToken = default)
    {
        var all = await LoadAsync(entityType, entityId, viewer, new TimelineWindow(sinceUtc), cancellationToken);
        var meId = viewer.GetAgentId();
        return all.Where(e => RecordVisits.IsNew(e, sinceUtc, meId)).ToList();
    }

    private async Task<IReadOnlyList<TimelineEntry>> LoadAsync(
        string entityType, string entityId, ClaimsPrincipal viewer, TimelineWindow? window,
        CancellationToken cancellationToken, int? newest = null)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var raw = new List<Raw>();
        var actorIds = new HashSet<string>();
        await BuildAsync(db, entityType, entityId, viewer, raw, actorIds, cancellationToken, window, newest);
        return await MaterializeAsync(db, raw, actorIds, cancellationToken);
    }

    public async Task<IReadOnlyList<TimelineEntry>> GetTimelineForRecordsAsync(
        IReadOnlyList<(string Type, string Id)> records, ClaimsPrincipal viewer,
        CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var raw = new List<Raw>();
        var actorIds = new HashSet<string>();
        // one context for the whole batch; each record keeps its own visibility gate
        foreach (var (type, id) in records)
        {
            await BuildAsync(db, type, id, viewer, raw, actorIds, cancellationToken);
        }
        return await MaterializeAsync(db, raw, actorIds, cancellationToken);
    }

    // appends the visible events of one record into raw/actorIds; no-op if the viewer may not see it
    private async Task BuildAsync(
        AppDbContext db, string entityType, string entityId, ClaimsPrincipal viewer,
        List<Raw> raw, HashSet<string> actorIds, CancellationToken cancellationToken, TimelineWindow? window = null,
        int? newest = null)
    {
        var scope = ViewerScope.From(viewer);
        var agency = scope.PartnerAgency;
        var isPartner = agency is not null;
        var mayAllTf = viewer.MayAllTaskforcesSee();
        var meId = viewer.GetAgentId();

        if (!await Visibility.IsRecordVisibleAsync(db, entityType, entityId, scope, cancellationToken))
        {
            return;
        }
        if (entityType == nameof(Job))
        {
            var visible = await JobVisibility.VisibleIdsAsync(db, new[] { entityId }, mayAllTf, meId, cancellationToken);
            if (!visible.Contains(entityId))
            {
                return;
            }
        }
        if (entityType == nameof(Appointment))
        {
            var visible = await AppointmentVisibility.VisibleIdsAsync(db, new[] { entityId }, mayAllTf, meId, cancellationToken);
            if (!visible.Contains(entityId))
            {
                return;
            }
        }

        // ---- 1) audit base ----
        var auditQuery = AuditQuery(db, entityType, entityId, selfOnly: isPartner, q =>
        {
            q = q.Where(a => a.EntityType != nameof(Link)
                // a written reason is for internal supervision, not for a partner agency
                && (!isPartner || a.Action != AuditAction.Justified));
            return window is null ? q : SinceWindow(q, window.SinceUtc);
        });
        var auditRows = await Newest(auditQuery, a => a.Timestamp, newest)
            .Select(a => new { a.Timestamp, a.EntityType, a.EntityId, a.Action, a.ChangesJson, a.AgentName, a.AgentId })
            .ToListAsync(cancellationToken);
        var (members, photos, marks) = await AuditSubjectsAsync(
            db, entityType, auditRows.Select(a => (a.EntityType, a.EntityId)).ToList(), scope,
            window is null, cancellationToken);
        foreach (var log in auditRows)
        {
            var (kat, title) = TimelineDisplay.MapAudit(log.EntityType, log.Action);
            // a tip carries the submitting account as its actor, and an agent may report through his civilian
            // identity — naming him on the file he reported about is exactly what the promise forbids
            var hidden = TipAnonymity.HidesActor(log.EntityType);
            string? href = null;
            if (members.TryGetValue((log.EntityType, log.EntityId), out var member))
            {
                title = $"{title}: {member.Name}";
                href = member.Href;
            }
            // a dok has a page of its own
            if (entityType == nameof(Person) && log.EntityType == nameof(PersonDoc))
            {
                href = PersonDocPage.Address(entityId, log.EntityId);
            }
            // hidden person's details
            raw.Add(new Raw(log.Timestamp, kat, title, null, hidden ? null : log.AgentName, hidden ? null : log.AgentId,
                href, window is null && !member.Hidden
                    ? AuditDisplay.Parse(log.ChangesJson, entityType: log.EntityType, withoutLevel: isPartner)
                        // shown elsewhere
                        .Where(c => log.EntityType != nameof(SapGrant) || c.Field != SapGrantService.RecordTypeField).ToList()
                    : null,
                ImageUrl: photos.GetValueOrDefault((log.EntityType, log.EntityId)),
                ImageMarks: marks.GetValueOrDefault((log.EntityType, log.EntityId))));
        }

        // ---- 2) classification history ----
        var history = db.ClassificationHistory.Where(e => e.EntityType == entityType && e.EntityId == entityId);
        if (window is not null)
        {
            history = SinceWindow(history, window.SinceUtc);
        }
        foreach (var e in await Newest(history, e => e.Timestamp, newest)
            .Select(e => new { e.Value, e.Justification, e.Timestamp, e.AgentName, e.AgentId })
            .ToListAsync(cancellationToken))
        {
            raw.Add(new Raw(e.Timestamp, TimelineCategory.Classification,
                $"Einstufung: {ClassificationDisplay.Name(e.Value)}", ClassificationHelper.JustificationFor(e.Justification, scope),
                e.AgentName, e.AgentId, null, null));
        }

        // ---- 3) comments ----
        var commentQuery = db.Comments.Where(k => k.EntityType == entityType && k.EntityId == entityId);
        if (window is not null)
        {
            commentQuery = SinceWindow(commentQuery, window.SinceUtc);
        }
        // a partner's release filter drops rows afterwards, so his are read whole
        var comments = await Newest(commentQuery, k => k.CreatedAt, isPartner ? null : newest)
            .Select(k => new { k.Id, k.Text, k.AuthorName, k.CreatedAt, k.CreatedById })
            .ToListAsync(cancellationToken);
        if (isPartner)
        {
            comments = await PartnerVisibility.FilterChildrenAsync(db, entityType, entityId, nameof(Comment), comments, k => k.Id, agency!.Value, meId, cancellationToken);
        }
        foreach (var k in comments)
        {
            raw.Add(new Raw(k.CreatedAt, TimelineCategory.Comment,
                "Notiz", TimelineDisplay.Truncate(k.Text), k.AuthorName, k.CreatedById, null, null));
        }

        // ---- 4) sources/attachments ----
        var sourceQuery = db.Sources.Where(q => q.EntityType == entityType && q.EntityId == entityId);
        if (window is not null)
        {
            sourceQuery = SinceWindow(sourceQuery, window.SinceUtc);
        }
        var sources = await Newest(sourceQuery, q => q.CreatedAt, isPartner ? null : newest)
            .Select(q => new { q.Id, q.Title, q.Type, q.TargetType, q.TargetId, q.CreatedAt, q.CreatedById })
            .ToListAsync(cancellationToken);
        if (isPartner)
        {
            // drop cross-ref source types, then child-release filter
            sources = sources.Where(q => q.Type != SourceType.Internal && q.Type != SourceType.Document).ToList();
            sources = await PartnerVisibility.FilterChildrenAsync(db, entityType, entityId, nameof(Source), sources, q => q.Id, agency!.Value, meId, cancellationToken);
        }
        HashSet<(string Type, string Id)> hiddenTargets = isPartner ? [] : await SourceVisibility.HiddenTargetsAsync(db,
            sources.Select(q => (q.TargetType, q.TargetId)), scope, cancellationToken);
        foreach (var q in sources)
        {
            Remember(actorIds, q.CreatedById);
            var closed = hiddenTargets.Points(q.TargetType, q.TargetId);
            if (!closed)
            {
                NamedRecords.Note(q.TargetType, q.TargetId);
            }
            var named = closed ? SourceVisibility.HiddenTarget : q.Title;
            var title = string.IsNullOrWhiteSpace(named) ? "Quelle hinzugefügt" : $"Quelle hinzugefügt: {named}";
            raw.Add(new Raw(q.CreatedAt, TimelineCategory.Source, title,
                SourceTypeDisplay.Name(q.Type), null, q.CreatedById, null, null));
        }

        // ---- 5) followups ----
        var followupQuery = db.Followups.Where(w => w.EntityType == entityType && w.EntityId == entityId);
        if (window is not null)
        {
            followupQuery = SinceWindow(followupQuery, window.SinceUtc);
        }
        var followups = await followupQuery
            .Select(w => new { w.Id, w.DueAt, w.HasTime, w.Note, w.Done, w.DoneAt, w.DoneById, w.CreatedAt, w.CreatedById })
            .ToListAsync(cancellationToken);
        if (isPartner)
        {
            followups = await PartnerVisibility.FilterChildrenAsync(db, entityType, entityId, nameof(Followup), followups, w => w.Id, agency!.Value, meId, cancellationToken);
        }
        foreach (var w in followups)
        {
            Remember(actorIds, w.CreatedById);
            var due = ReminderTimes.Stamp(w.DueAt, w.HasTime);
            var detail = string.IsNullOrWhiteSpace(w.Note) ? $"fällig am {due}" : $"fällig am {due} · {w.Note}";
            raw.Add(new Raw(w.CreatedAt, TimelineCategory.Followup, "Reminder angelegt",
                detail, null, w.CreatedById, null, null));
            if (w.Done && w.DoneAt is { } done)
            {
                Remember(actorIds, w.DoneById);
                raw.Add(new Raw(done, TimelineCategory.Followup, "Reminder erledigt",
                    w.Note, null, w.DoneById, null, null));
            }
        }

        // ---- 6) links ----
        // cross-ref: skip for partners
        var linkQuery = db.Links.IgnoreQueryFilters()
            .Where(v => !v.Automatic
                && ((v.SourceType == entityType && v.SourceId == entityId)
                 || (v.TargetType == entityType && v.TargetId == entityId)));
        if (window is not null)
        {
            linkQuery = SinceWindow(linkQuery, window.SinceUtc);
        }
        var link = isPartner ? null : await linkQuery
            .Select(v => new { v.SourceType, v.SourceId, v.TargetType, v.TargetId, v.Label, v.CreatedAt, v.CreatedById, v.IsDeleted, v.DeletedAt, v.DeletedById })
            .ToListAsync(cancellationToken);
        if (link is { Count: > 0 })
        {
            (string, string) Counterpart(string sourceType, string sourceId, string targetType, string targetId)
                => sourceType == entityType && sourceId == entityId ? (targetType, targetId) : (sourceType, sourceId);

            var refs = link.Select(v => Counterpart(v.SourceType, v.SourceId, v.TargetType, v.TargetId)).Distinct().ToList();
            var map = await RecordsReference.ResolveAsync(db, refs, cancellationToken, mayAllTf, meId, scope);
            var hiddenRefs = await RecordVisibility.HiddenRefsAsync(db, Unresolved(refs, map), scope, cancellationToken);
            // groups and invites decide; a hidden one is left out like on the link list, label and all
            var presentationIds = refs.Where(r => r.Item1 == nameof(Presentation)).Select(r => r.Item2).ToList();
            var presentations = await PresentationVisibility.VisibleTitlesAsync(db, presentationIds, scope, cancellationToken);
            foreach (var (id, title) in presentations)
            {
                map[(nameof(Presentation), id)] = new(title, false, $"/praesentationen/{id}");
            }
            // person and case decide
            var warrantIds = refs.Where(r => r.Item1 == nameof(Warrant)).Select(r => r.Item2).ToList();
            if (warrantIds.Count > 0)
            {
                foreach (var x in await db.Warrants.OnlyVisible(db, scope).Where(w => warrantIds.Contains(w.Id) && w.InvestigationId == null)
                             .Select(w => new { w.Id, w.CaseNumber }).ToListAsync(cancellationToken))
                {
                    map[(nameof(Warrant), x.Id)] = new($"Anordnung {x.CaseNumber}", false, $"/anordnungen/{x.Id}");
                }
            }
            foreach (var v in link)
            {
                var counterpart = Counterpart(v.SourceType, v.SourceId, v.TargetType, v.TargetId);
                if (counterpart.Item1 == nameof(Presentation) && !presentations.ContainsKey(counterpart.Item2))
                {
                    continue;
                }
                var (name, href) = CounterpartDisplay(map, counterpart, "Akte");
                // label may name
                var label = hiddenRefs.Contains(counterpart) ? null : v.Label;
                Remember(actorIds, v.CreatedById);
                raw.Add(new Raw(v.CreatedAt, TimelineCategory.Link, $"Verknüpft mit {name}",
                    label, null, v.CreatedById, href, null));
                if (v.IsDeleted && v.DeletedAt is { } removed)
                {
                    Remember(actorIds, v.DeletedById);
                    raw.Add(new Raw(removed, TimelineCategory.Link, $"Verknüpfung mit {name} entfernt",
                        label, null, v.DeletedById, href, null));
                }
            }
        }

        // ---- 7) person-specific ----
        if (entityType == nameof(Person))
        {
            var observationQuery = db.Observations.Where(o => o.PersonId == entityId);
            if (window is not null)
            {
                observationQuery = SinceWindow(observationQuery, window.SinceUtc);
            }
            var observations = await Newest(observationQuery, o => o.Start, isPartner ? null : newest)
                .Select(o => new { o.Id, o.Start, o.Location, o.Sighting, o.CreatedById, o.CreatedAt })
                .ToListAsync(cancellationToken);
            if (isPartner)
            {
                observations = await PartnerVisibility.FilterChildrenAsync(db, nameof(Person), entityId, nameof(Observation), observations, o => o.Id, agency!.Value, meId, cancellationToken);
            }
            foreach (var o in observations)
            {
                Remember(actorIds, o.CreatedById);
                var title = string.IsNullOrWhiteSpace(o.Location) ? "Observation" : $"Observation – {o.Location}";
                // placed by when it happened, judged new by when it was entered
                raw.Add(new Raw(o.Start, TimelineCategory.Observation, title,
                    TimelineDisplay.Truncate(o.Sighting), null, o.CreatedById, null, null, o.CreatedAt));
            }

            // photos now surface via the audit fan-out (Person → PersonPhoto)

            // cross-ref: skip for partners
            var relationQuery = db.PersonRelations.Where(b => b.PersonAId == entityId || b.PersonBId == entityId);
            if (window is not null)
            {
                relationQuery = SinceWindow(relationQuery, window.SinceUtc);
            }
            var bez = isPartner ? null : await Newest(relationQuery, b => b.CreatedAt, newest)
                .Select(b => new { b.PersonAId, b.PersonBId, b.Type, b.Note, b.CreatedAt, b.CreatedById })
                .ToListAsync(cancellationToken);
            if (bez is { Count: > 0 })
            {
                var refs = bez.Select(b => (nameof(Person), b.PersonAId == entityId ? b.PersonBId : b.PersonAId))
                    .Distinct().ToList();
                var map = await RecordsReference.ResolveAsync(db, refs, cancellationToken, mayAllTf, meId, scope);
                var hiddenRefs = await RecordVisibility.HiddenRefsAsync(db, Unresolved(refs, map), scope, cancellationToken);
                foreach (var b in bez)
                {
                    var otherId = b.PersonAId == entityId ? b.PersonBId : b.PersonAId;
                    var (name, href) = CounterpartDisplay(map, (nameof(Person), otherId), "Person");
                    Remember(actorIds, b.CreatedById);
                    raw.Add(new Raw(b.CreatedAt, TimelineCategory.Relation,
                        $"Beziehung ({RelationTypeDisplay.Name(b.Type)}): {name}",
                        hiddenRefs.Contains((nameof(Person), otherId)) ? null : b.Note, null, b.CreatedById, href, null));
                }
            }
        }

        // ---- 8) faction-specific: activities linked to this faction (internal only) ----
        if (entityType == nameof(Faction) && !isPartner)
        {
            var activityIds = await db.AgentActivityLinks
                .Where(l => l.TargetType == nameof(Faction) && l.TargetId == entityId)
                .Select(l => l.AgentActivityId)
                .ToListAsync(cancellationToken);
            var activityQuery = db.AgentActivities.Where(a => activityIds.Contains(a.Id));
            if (window is not null)
            {
                activityQuery = SinceWindow(activityQuery, window.SinceUtc);
            }
            var activities = await activityQuery
                .Select(a => new { a.Title, a.Kind, a.ActivityDate, a.ContentHtml, a.CreatedById, a.CreatedAt })
                .ToListAsync(cancellationToken);
            foreach (var a in activities)
            {
                Remember(actorIds, a.CreatedById);
                var title = string.IsNullOrWhiteSpace(a.Kind) ? $"Aktivität: {a.Title}" : $"Aktivität ({a.Kind}): {a.Title}";
                raw.Add(new Raw(a.ActivityDate, TimelineCategory.Activity, title, PlainSnippet(a.ContentHtml), null, a.CreatedById, null, null, a.CreatedAt,
                    HasTime: KnownTime.Of(a.ActivityDate, null)));
            }
        }
    }

    // followups, links and activities make several entries per row or lose some later: always whole
    private static IQueryable<T> Newest<T>(IQueryable<T> query, Expression<Func<T, DateTime>> time, int? newest)
        => newest is { } take ? query.OrderByDescending(time).Take(take) : query;

    // static for test
    public static IQueryable<AuditLog> SinceWindow(IQueryable<AuditLog> q, DateTime since)
        => q.Where(a => a.Timestamp > since);

    public static IQueryable<ClassificationHistory> SinceWindow(IQueryable<ClassificationHistory> q, DateTime since)
        => q.Where(e => e.Timestamp > since);

    public static IQueryable<Comment> SinceWindow(IQueryable<Comment> q, DateTime since)
        => q.Where(k => k.CreatedAt > since);

    public static IQueryable<Source> SinceWindow(IQueryable<Source> q, DateTime since)
        => q.Where(x => x.CreatedAt > since);

    public static IQueryable<Followup> SinceWindow(IQueryable<Followup> q, DateTime since)
        => q.Where(w => w.CreatedAt > since || (w.Done && w.DoneAt > since));

    public static IQueryable<Link> SinceWindow(IQueryable<Link> q, DateTime since)
        => q.Where(v => v.CreatedAt > since || (v.IsDeleted && v.DeletedAt > since));

    public static IQueryable<Observation> SinceWindow(IQueryable<Observation> q, DateTime since)
        => q.Where(o => o.CreatedAt > since || o.Start > since);

    public static IQueryable<PersonRelation> SinceWindow(IQueryable<PersonRelation> q, DateTime since)
        => q.Where(b => b.CreatedAt > since);

    public static IQueryable<AgentActivity> SinceWindow(IQueryable<AgentActivity> q, DateTime since)
        => q.Where(a => a.CreatedAt > since || a.ActivityDate > since);

    // resolves actor names once, projects + sorts newest first
    private async Task<IReadOnlyList<TimelineEntry>> MaterializeAsync(
        AppDbContext db, List<Raw> raw, HashSet<string> actorIds, CancellationToken cancellationToken)
    {
        var names = actorIds.Count == 0
            ? new Dictionary<string, string?>()
            : await db.Users.Where(u => actorIds.Contains(u.Id))
                .Select(u => new { u.Id, u.Codename })
                .ToDictionaryAsync(u => u.Id, u => (string?)u.Codename, cancellationToken);

        return raw
            .Select(r => new TimelineEntry(r.Timestamp, r.Category, r.Title, r.Detail,
                ActorName(r, names), r.Href, r.Changes, r.ActorId, r.RecordedAt, r.ImageUrl, r.ImageMarks, r.HasTime))
            .OrderByDescending(e => e.Timestamp)
            .ToList();
    }

    // strip HTML to a short plain-text timeline detail
    private static string? PlainSnippet(string? html, int max = 200)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return null;
        }
        var text = System.Net.WebUtility.HtmlDecode(System.Text.RegularExpressions.Regex.Replace(html, "<[^>]+>", " "));
        text = System.Text.RegularExpressions.Regex.Replace(text, "\\s+", " ").Trim();
        return text.Length == 0 ? null : text.Length > max ? text[..max] + "…" : text;
    }

    // per-type sub-queries
    public static IReadOnlyList<(string Type, IQueryable<string> Ids)> AuditChildren(AppDbContext db, string type, string id)
    {
        var branches = new List<(string Type, IQueryable<string> Ids)>();
        void Child(string childType, IQueryable<string> ids) => branches.Add((childType, ids));
        switch (type)
        {
            case nameof(Person):
                Child(nameof(PersonDoc), db.PersonDocs.IgnoreQueryFilters().Where(d => d.PersonId == id).Select(d => d.Id));
                Child(nameof(PersonPhoto), db.PersonPhotos.IgnoreQueryFilters().Where(f => f.PersonId == id).Select(f => f.Id));
                var noticeIds = db.OeffentlicheFahndungen.IgnoreQueryFilters()
                    .Where(f => f.PersonId == id).Select(f => f.Id);
                Child(nameof(OeffentlicheFahndung), noticeIds);
                // second hop: the money on a head hangs off the notice, not off the file
                var shareIds = db.FahndungKopfgeldAnteile
                    .Where(k => noticeIds.Contains(k.WantedId)).Select(k => k.Id);
                Child(nameof(FahndungKopfgeldAnteil), shareIds);
                // second hop as well; the messages are left out on purpose, a conversation is not file history
                Child(nameof(Hinweis), db.Hinweise.IgnoreQueryFilters()
                    .Where(h => h.WantedId != null && noticeIds.Contains(h.WantedId)).Select(h => h.Id));
                // second hop as well: an objection disputes the notice, so it belongs to the file behind it
                Child(nameof(FahndungEinspruch), db.FahndungEinsprueche.IgnoreQueryFilters()
                    .Where(e => noticeIds.Contains(e.WantedId)).Select(e => e.Id));
                // reward via share
                Child(nameof(HinweisBelohnung), db.HinweisBelohnungen
                    .Where(b => shareIds.Contains(b.ShareId)).Select(b => b.Id));
                break;
            case nameof(Faction):
                Child(nameof(FactionMember), db.FactionMembers.IgnoreQueryFilters().Where(m => m.FactionId == id).Select(m => m.Id));
                Child(nameof(FactionAgent), db.FactionAgents.IgnoreQueryFilters().Where(a => a.FactionId == id).Select(a => a.Id));
                Child(nameof(FactionPhoto), db.FactionPhotos.IgnoreQueryFilters().Where(f => f.FactionId == id).Select(f => f.Id));
                Child(nameof(OeffentlichesFraktionsprofil), db.OeffentlicheFraktionsprofile.IgnoreQueryFilters().Where(p => p.FactionId == id).Select(p => p.Id));
                break;
            case nameof(PersonGroup):
                Child(nameof(PersonGroupMember), db.PersonGroupMembers.IgnoreQueryFilters().Where(m => m.PersonGroupId == id).Select(m => m.Id));
                Child(nameof(PersonGroupAgent), db.PersonGroupAgents.IgnoreQueryFilters().Where(a => a.PersonGroupId == id).Select(a => a.Id));
                Child(nameof(PersonGroupPhoto), db.PersonGroupPhotos.IgnoreQueryFilters().Where(f => f.PersonGroupId == id).Select(f => f.Id));
                break;
            case nameof(Party):
                Child(nameof(PartyMember), db.PartyMembers.IgnoreQueryFilters().Where(m => m.PartyId == id).Select(m => m.Id));
                Child(nameof(PartyAgent), db.PartyAgents.IgnoreQueryFilters().Where(a => a.PartyId == id).Select(a => a.Id));
                Child(nameof(PartyPhoto), db.PartyPhotos.IgnoreQueryFilters().Where(f => f.PartyId == id).Select(f => f.Id));
                break;
            case nameof(DrugRoute):
                Child(nameof(DrugRouteStation), db.DrugRouteStations.IgnoreQueryFilters().Where(s => s.DrugRouteId == id).Select(s => s.Id));
                Child(nameof(DrugRouteSighting), db.DrugRouteSightings.IgnoreQueryFilters().Where(s => s.DrugRouteId == id).Select(s => s.Id));
                Child(nameof(DrugRoutePerson), db.DrugRoutePeople.IgnoreQueryFilters().Where(p => p.DrugRouteId == id).Select(p => p.Id));
                Child(nameof(DrugRoutePhoto), db.DrugRoutePhotos.IgnoreQueryFilters().Where(f => f.DrugRouteId == id).Select(f => f.Id));
                break;
            case nameof(Operation):
                Child(nameof(OperationAgent), db.OperationAgents.IgnoreQueryFilters().Where(a => a.OperationId == id).Select(a => a.Id));
                // items: change log
                Child(nameof(OperationEvidenceProtocol), db.OperationEvidenceProtocols.IgnoreQueryFilters().Where(p => p.OperationId == id).Select(p => p.Id));
                break;
            case nameof(AgentAbduction):
                Child(nameof(AbductionCompromise), db.AbductionCompromises.Where(c => c.AbductionId == id).Select(c => c.Id));
                break;
            case nameof(Case):
                Child(nameof(CaseAgent), db.CaseAgents.IgnoreQueryFilters().Where(a => a.CaseId == id).Select(a => a.Id));
                break;
            case nameof(Taskforce):
                Child(nameof(TaskforceAgent), db.TaskforceAgents.IgnoreQueryFilters().Where(a => a.TaskforceId == id).Select(a => a.Id));
                break;
            case nameof(Job):
                Child(nameof(JobAssignment), db.JobAssignments.IgnoreQueryFilters().Where(z => z.JobId == id).Select(z => z.Id));
                break;
            case nameof(Appointment):
                Child(nameof(AppointmentAssignment), db.AppointmentAssignments.IgnoreQueryFilters().Where(z => z.AppointmentId == id).Select(z => z.Id));
                break;
            case nameof(Meeting):
                Child(nameof(MeetingAgendaItem), db.MeetingAgendaItems.IgnoreQueryFilters().Where(x => x.MeetingId == id).Select(x => x.Id));
                Child(nameof(MeetingAttendance), db.MeetingAttendances.Where(x => x.MeetingId == id).Select(x => x.Id));
                Child(nameof(MeetingSignOff), db.MeetingSignOffs.Where(x => x.MeetingId == id).Select(x => x.Id));
                break;
            case nameof(FinancingRequest):
                // lines are not soft-deletable, so no filter to ignore; quantity cuts show as line changes
                Child(nameof(FinancingRequestLine), db.FinancingRequestLines.Where(l => l.RequestId == id).Select(l => l.Id));
                break;
            case nameof(FoodRequest):
                // lines never soft-deleted
                Child(nameof(FoodRequestLine), db.FoodRequestLines.Where(l => l.RequestId == id).Select(l => l.Id));
                break;
            // the workspace gathers its registers; proceedings keep their own timeline and stay out
            case nameof(Data.Entities.Administration.AdministrationWorkspace):
                Child(nameof(Data.Entities.Administration.TransferRequest), db.TransferRequests.IgnoreQueryFilters().Select(t => t.Id));
                Child(nameof(Data.Entities.Administration.ServiceReference), db.ServiceReferences.IgnoreQueryFilters().Select(r => r.Id));
                Child(nameof(Data.Entities.Administration.AgentRelationship), db.AgentRelationships.IgnoreQueryFilters().Select(r => r.Id));
                Child(nameof(Data.Entities.Administration.DecorationProposal), db.DecorationProposals.IgnoreQueryFilters().Select(p => p.Id));
                Child(nameof(Data.Entities.Administration.ParliamentaryInquiry), db.ParliamentaryInquiries.IgnoreQueryFilters().Select(p => p.Id));
                break;
        }

        // polymorphic attachment: custom-field values on any record type
        Child(nameof(CustomFieldValue), db.CustomFieldValues
            .Where(v => v.EntityType == type && v.EntityId == id)
            .Select(v => v.Id));
        return branches;
    }

    /// <summary>Audit rows of a record and its children as UNION ALL branches, one per type.</summary>
    public static IQueryable<AuditLog> AuditQuery(AppDbContext db, string type, string id, bool selfOnly,
        Func<IQueryable<AuditLog>, IQueryable<AuditLog>> refine)
    {
        var all = refine(db.AuditLogs.Where(a => a.EntityType == type && a.EntityId == id));
        if (selfOnly)
        {
            return all;
        }
        if (RecordVisibility.CarriesLevel(type))
        {
            // keyed by record
            all = all.Concat(refine(db.AuditLogs.Where(a => a.EntityType == nameof(SapGrant) && a.EntityId == id)));
        }
        foreach (var (childType, ids) in AuditChildren(db, type, id))
        {
            var branchType = childType;
            all = all.Concat(refine(db.AuditLogs.Where(a => a.EntityType == branchType && ids.Contains(a.EntityId))));
        }
        return all;
    }

    // the person behind a membership row and the photo behind a photo row; the audit row only carries ids
    private static async Task<(Dictionary<(string, string), (string Name, string? Href, bool Hidden)> Members, Dictionary<(string, string), string> Photos, Dictionary<(string, string), PhotoMarkSet> Marks)>
        AuditSubjectsAsync(AppDbContext db, string recordType, IReadOnlyList<(string Type, string Id)> rows,
            ViewerScope scope, bool withPhotos, CancellationToken ct)
    {
        var members = new Dictionary<(string, string), (string Name, string? Href, bool Hidden)>();
        var photos = new Dictionary<(string, string), string>();
        var marks = new Dictionary<(string, string), PhotoMarkSet>();
        var byType = rows.GroupBy(r => r.Type).ToDictionary(g => g.Key, g => g.Select(r => r.Id).Distinct().ToList());
        List<string> Ids(string type) => byType.TryGetValue(type, out var list) ? list : [];

        // a removed member still names who left
        var people = new List<(string Type, string Id, string PersonId)>();
        async Task AddPeople(string type, Func<List<string>, Task<List<(string Id, string PersonId)>>> load)
        {
            if (Ids(type) is { Count: > 0 } ids)
            {
                people.AddRange((await load(ids)).Select(m => (type, m.Id, m.PersonId)));
            }
        }
        await AddPeople(nameof(FactionMember), async ids => (await db.FactionMembers.IgnoreQueryFilters()
            .Where(m => ids.Contains(m.Id)).Select(m => new { m.Id, m.PersonId }).ToListAsync(ct)).Select(m => (m.Id, m.PersonId)).ToList());
        await AddPeople(nameof(PersonGroupMember), async ids => (await db.PersonGroupMembers.IgnoreQueryFilters()
            .Where(m => ids.Contains(m.Id)).Select(m => new { m.Id, m.PersonId }).ToListAsync(ct)).Select(m => (m.Id, m.PersonId)).ToList());
        await AddPeople(nameof(PartyMember), async ids => (await db.PartyMembers.IgnoreQueryFilters()
            .Where(m => ids.Contains(m.Id)).Select(m => new { m.Id, m.PersonId }).ToListAsync(ct)).Select(m => (m.Id, m.PersonId)).ToList());
        await AddPeople(nameof(DrugRoutePerson), async ids => (await db.DrugRoutePeople.IgnoreQueryFilters()
            .Where(m => ids.Contains(m.Id)).Select(m => new { m.Id, m.PersonId }).ToListAsync(ct)).Select(m => (m.Id, m.PersonId)).ToList());
        await AddPeople(nameof(OperationEvidenceProtocol), async ids => (await db.OperationEvidenceProtocols.IgnoreQueryFilters()
            .Where(p => ids.Contains(p.Id) && p.PersonId != null).Select(p => new { p.Id, PersonId = p.PersonId! }).ToListAsync(ct)).Select(p => (p.Id, p.PersonId)).ToList());
        if (people.Count > 0)
        {
            var refs = people.Select(m => (nameof(Person), m.PersonId)).Distinct().ToList();
            var map = await RecordsReference.ResolveAsync(db, refs, ct, viewer: scope);
            var hiddenRefs = await RecordVisibility.HiddenRefsAsync(db, Unresolved(refs, map), scope, ct);
            foreach (var m in people)
            {
                var (name, href) = CounterpartDisplay(map, (nameof(Person), m.PersonId), "Person");
                members[(m.Type, m.Id)] = (name, href, hiddenRefs.Contains((nameof(Person), m.PersonId)));
            }
        }

        // only photos still in the gallery; a removed one is gone from its endpoint as well
        async Task AddPhotos(string type, Func<List<string>, Task<List<string>>> live)
        {
            if (Ids(type) is not { Count: > 0 } ids)
            {
                return;
            }
            foreach (var id in await live(ids))
            {
                if (RecordAvatar.GalleryUrl(recordType, id) is { } url)
                {
                    photos[(type, id)] = url;
                }
            }
        }
        if (!withPhotos)
        {
            return (members, photos, marks);
        }
        await AddPhotos(nameof(PersonPhoto), async ids =>
        {
            var found = await db.PersonPhotos.Where(p => ids.Contains(p.Id)).Select(p => new { p.Id, p.PhotoMarks }).ToListAsync(ct);
            foreach (var photo in found.Where(p => p.PhotoMarks != null))
            {
                marks[(nameof(PersonPhoto), photo.Id)] = PhotoMarkSet.Parse(photo.PhotoMarks);
            }
            return found.Select(p => p.Id).ToList();
        });
        await AddPhotos(nameof(FactionPhoto), ids => db.FactionPhotos.Where(p => ids.Contains(p.Id)).Select(p => p.Id).ToListAsync(ct));
        await AddPhotos(nameof(PersonGroupPhoto), ids => db.PersonGroupPhotos.Where(p => ids.Contains(p.Id)).Select(p => p.Id).ToListAsync(ct));
        await AddPhotos(nameof(PartyPhoto), ids => db.PartyPhotos.Where(p => ids.Contains(p.Id)).Select(p => p.Id).ToListAsync(ct));
        await AddPhotos(nameof(DrugRoutePhoto), ids => db.DrugRoutePhotos.Where(p => ids.Contains(p.Id)).Select(p => p.Id).ToListAsync(ct));

        return (members, photos, marks);
    }

    // hidden or gone
    private static List<(string, string)> Unresolved(List<(string, string)> refs,
        Dictionary<(string, string), RecordsReference.Resolution> map)
        => refs.Where(r => !map.ContainsKey(r)).ToList();

    private static (string Name, string? Href) CounterpartDisplay(
        Dictionary<(string, string), RecordsReference.Resolution> map, (string, string) target, string covertNoun)
    {
        if (!map.TryGetValue(target, out var on))
        {
            return ($"nicht verfügbare {covertNoun}", null);
        }
        return on.IsCovert ? ($"verdeckte {covertNoun}", null) : (on.Display, on.Href);
    }

    private static void Remember(HashSet<string> ids, string? id)
    {
        if (!string.IsNullOrEmpty(id))
        {
            ids.Add(id);
        }
    }

    private static string? ActorName(Raw r, Dictionary<string, string?> names)
    {
        if (!string.IsNullOrWhiteSpace(r.ActorName))
        {
            return r.ActorName;
        }
        if (r.ActorId is { } id && names.TryGetValue(id, out var name) && !string.IsNullOrWhiteSpace(name))
        {
            return name;
        }
        return null;
    }
}
