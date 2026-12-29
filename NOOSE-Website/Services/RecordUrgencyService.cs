using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Cases;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.DrugRoutes;
using NOOSE_Website.Data.Entities.Jobs;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.Groups;
using NOOSE_Website.Data.Entities.Parties;
using NOOSE_Website.Data.Entities.Operations;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Data.Entities.Taskforces;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Operations;
using NOOSE_Website.Models.Timeline;
using NOOSE_Website.Services.Public;

namespace NOOSE_Website.Services;

/// <inheritdoc cref="IRecordUrgencyService" />
public class RecordUrgencyService(IDbContextFactory<AppDbContext> dbFactory, IPartnerVisibilityPolicyService partnerPolicy,
    IAccessLogService accessLog, ITimelineService timeline, IPublicWantedService publicWanted) : IRecordUrgencyService
{
    /// <summary>Most follow-up lines, the most overdue first.</summary>
    public const int FollowupLimit = 3;

    private const int SubLimit = 120;

    // null loads them
    private sealed record News(IReadOnlyList<TimelineEntry>? Entries, DateTime? Since);

    public Task<IReadOnlyList<UrgentView>> GetAsync(string entityType, string entityId, ClaimsPrincipal viewer,
        CancellationToken cancellationToken = default)
        => BuildAsync(entityType, entityId, viewer, null, cancellationToken);

    public Task<IReadOnlyList<UrgentView>> GetWithNewsAsync(string entityType, string entityId, ClaimsPrincipal viewer,
        IReadOnlyList<TimelineEntry>? news, DateTime? since = null, CancellationToken cancellationToken = default)
        => BuildAsync(entityType, entityId, viewer, new News(news, since), cancellationToken);

    private Task<IReadOnlyList<UrgentView>> BuildAsync(string entityType, string entityId, ClaimsPrincipal viewer,
        News? news, CancellationToken cancellationToken)
        => entityType switch
        {
            nameof(Person) => PersonAsync(entityId, viewer, news, cancellationToken),
            nameof(Operation) => OperationAsync(entityId, viewer, news, cancellationToken),
            nameof(Faction) => OrgAsync(entityType, "/fraktionen", entityId, viewer, news, cancellationToken),
            nameof(PersonGroup) => OrgAsync(entityType, "/personengruppen", entityId, viewer, news, cancellationToken),
            nameof(Party) => OrgAsync(entityType, "/parteien", entityId, viewer, news, cancellationToken),
            nameof(Case) => CaseAsync(entityId, viewer, news, cancellationToken),
            nameof(DrugRoute) => RouteAsync(entityId, viewer, news, cancellationToken),
            // follow-ups, tasks and news, like a case
            nameof(Taskforce) => FileAsync(nameof(Taskforce), "/taskforces", entityId, true, viewer, news, cancellationToken),
            _ => Task.FromResult<IReadOnlyList<UrgentView>>([]),
        };

    private async Task<IReadOnlyList<UrgentView>> PersonAsync(string id, ClaimsPrincipal viewer,
        News? news, CancellationToken cancellationToken)
    {
        if (viewer.IsCitizen())
        {
            return [];
        }

        var scope = ViewerScope.From(viewer);
        var now = DateTime.UtcNow;
        var address = $"/personen/{Uri.EscapeDataString(id)}?tab=";
        var lines = new List<UrgentView>();

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await Visibility.IsRecordVisibleAsync(db, nameof(Person), id, scope, cancellationToken))
        {
            return [];
        }

        var tabs = scope.IsPartner
            ? await partnerPolicy.GetVisibleTabsAsync(viewer, nameof(Person), id, cancellationToken)
            : null;
        bool Shows(string tab) => tabs is null || tabs.Contains(tab);

        if (Shows("wiedervorlagen"))
        {
            lines.AddRange(await FollowupsAsync(db, nameof(Person), id, scope, now, address, cancellationToken));
        }

        // orders and public notices never reach partners
        if (!scope.IsPartner)
        {
            var soon = now + UrgencyRules.WarrantSoon;
            // orders of an investigation have a finer gate, so they stay out
            var orders = await db.Warrants.AsNoTracking().OnlyVisible(db, scope)
                .Where(w => w.PersonId == id && w.InvestigationId == null && w.Status == WarrantStatus.Signed
                    && w.ValidUntil != null && w.ValidUntil > now && w.ValidUntil <= soon)
                .OrderBy(w => w.ValidUntil)
                .Select(w => new { w.Type, Until = w.ValidUntil!.Value })
                .ToListAsync(cancellationToken);
            lines.AddRange(orders.Select(w => new UrgentView(UrgencyRules.WarrantRunsOut(w.Until, now),
                $"{WarrantTypeDisplay.Name(w.Type)} noch nicht vollstreckt", address + "anordnungen", true)));
        }

        if (Shows("historie"))
        {
            var fresh = news ?? await NewsAsync(nameof(Person), id, viewer, cancellationToken);
            AddNews(lines, fresh, address, scope.IsPartner);
        }

        if (!scope.IsPartner
            && await publicWanted.GetBannerForPersonAsync(id, cancellationToken) is { Status: PublicWantedStatus.Beantragt })
        {
            lines.Add(new UrgentView("Öffentliche Ausschreibung ist beantragt", "Wartet auf eine Entscheidung",
                address + "oeffentlich", false));
        }

        return lines;
    }

    private async Task<IReadOnlyList<UrgentView>> OperationAsync(string id, ClaimsPrincipal viewer,
        News? news, CancellationToken cancellationToken)
    {
        if (viewer.IsCitizen())
        {
            return [];
        }

        var scope = ViewerScope.From(viewer);
        var now = DateTime.UtcNow;
        var address = $"/operationen/{Uri.EscapeDataString(id)}?tab=";
        var lines = new List<UrgentView>();

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await Visibility.IsRecordVisibleAsync(db, nameof(Operation), id, scope, cancellationToken))
        {
            return [];
        }

        var tabs = scope.IsPartner
            ? await partnerPolicy.GetVisibleTabsAsync(viewer, nameof(Operation), id, cancellationToken)
            : null;
        bool Shows(string tab) => tabs is null || tabs.Contains(tab);

        if (Shows("wiedervorlagen"))
        {
            lines.AddRange(await FollowupsAsync(db, nameof(Operation), id, scope, now, address, cancellationToken));
        }

        // grounds and timing of a planned operation are internal matters, as on the list
        if (!scope.IsPartner)
        {
            var planned = await db.Operations.AsNoTracking()
                .Where(o => o.Id == id && o.Status == OperationStatus.Planned)
                .Select(o => new { o.Legitimation, o.Start })
                .FirstOrDefaultAsync(cancellationToken);
            if (planned is not null)
            {
                if (string.IsNullOrWhiteSpace(planned.Legitimation))
                {
                    lines.Add(new UrgentView(UrgencyRules.LegitimationMissing, "Vor dem Einsatz eintragen", address + "stammdaten", true));
                }
                if (planned.Start is { } start && start > now && start <= now + UrgencyRules.OperationSoon)
                {
                    lines.Add(new UrgentView(UrgencyRules.StartsSoon, $"Beginn {OperationFacts.Moment(start)}", address + "stammdaten", false));
                }
            }
        }

        if (Shows("historie"))
        {
            var fresh = news ?? await NewsAsync(nameof(Operation), id, viewer, cancellationToken);
            AddNews(lines, fresh, address, scope.IsPartner);
        }

        return lines;
    }

    // factions, person groups and parties: follow-ups and news
    private async Task<IReadOnlyList<UrgentView>> OrgAsync(string type, string listAddress, string id, ClaimsPrincipal viewer,
        News? news, CancellationToken cancellationToken)
    {
        if (viewer.IsCitizen())
        {
            return [];
        }

        var scope = ViewerScope.From(viewer);
        var address = $"{listAddress}/{Uri.EscapeDataString(id)}?tab=";
        var lines = new List<UrgentView>();

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await Visibility.IsRecordVisibleAsync(db, type, id, scope, cancellationToken))
        {
            return [];
        }

        var tabs = scope.IsPartner
            ? await partnerPolicy.GetVisibleTabsAsync(viewer, type, id, cancellationToken)
            : null;
        bool Shows(string tab) => tabs is null || tabs.Contains(tab);

        if (Shows("wiedervorlagen"))
        {
            lines.AddRange(await FollowupsAsync(db, type, id, scope, DateTime.UtcNow, address, cancellationToken));
        }
        if (Shows("historie"))
        {
            var fresh = news ?? await NewsAsync(type, id, viewer, cancellationToken);
            AddNews(lines, fresh, address, scope.IsPartner);
        }

        return lines;
    }

    // overdue follow-ups, overdue tasks and news
    private Task<IReadOnlyList<UrgentView>> CaseAsync(string id, ClaimsPrincipal viewer,
        News? news, CancellationToken cancellationToken)
        => FileAsync(nameof(Case), "/vorgaenge", id, true, viewer, news, cancellationToken);

    // a route has no follow-ups: overdue tasks and news
    private Task<IReadOnlyList<UrgentView>> RouteAsync(string id, ClaimsPrincipal viewer,
        News? news, CancellationToken cancellationToken)
        => FileAsync(nameof(DrugRoute), "/drogenrouten", id, false, viewer, news, cancellationToken);

    private async Task<IReadOnlyList<UrgentView>> FileAsync(string type, string listAddress, string id, bool followups,
        ClaimsPrincipal viewer, News? news, CancellationToken cancellationToken)
    {
        if (viewer.IsCitizen())
        {
            return [];
        }

        var scope = ViewerScope.From(viewer);
        var now = DateTime.UtcNow;
        var address = $"{listAddress}/{Uri.EscapeDataString(id)}?tab=";
        var lines = new List<UrgentView>();

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await Visibility.IsRecordVisibleAsync(db, type, id, scope, cancellationToken))
        {
            return [];
        }

        var tabs = scope.IsPartner
            ? await partnerPolicy.GetVisibleTabsAsync(viewer, type, id, cancellationToken)
            : null;
        bool Shows(string tab) => tabs is null || tabs.Contains(tab);

        if (followups && Shows("wiedervorlagen"))
        {
            lines.AddRange(await FollowupsAsync(db, type, id, scope, now, address, cancellationToken));
        }
        // tasks are the team's own business
        if (!scope.IsPartner)
        {
            var late = await db.Jobs.AsNoTracking().OnlyVisible(db, scope.MayClassifiedRead, scope.MeId)
                .Where(j => (j.Status == JobStatus.Open || j.Status == JobStatus.InProcessing)
                    && j.DueDate != null && j.DueDate < now
                    && db.Links.Any(l => l.SourceType == nameof(Job) && l.SourceId == j.Id && l.TargetType == type && l.TargetId == id))
                .OrderBy(j => j.DueDate)
                .Take(FollowupLimit)
                .Select(j => new { j.Id, j.Title, j.DueDate })
                .ToListAsync(cancellationToken);
            lines.AddRange(late.Select(j => new UrgentView(UrgencyRules.TaskDue(j.DueDate!.Value, now), Cut(j.Title),
                $"/aufgaben/{Uri.EscapeDataString(j.Id)}", true)));
        }
        if (Shows("historie"))
        {
            var fresh = news ?? await NewsAsync(type, id, viewer, cancellationToken);
            AddNews(lines, fresh, address, scope.IsPartner);
        }

        return lines;
    }

    // most overdue first; a partner reads only released ones
    private static async Task<IEnumerable<UrgentView>> FollowupsAsync(AppDbContext db, string type, string id, ViewerScope scope,
        DateTime now, string address, CancellationToken cancellationToken)
    {
        var due = await db.Followups.AsNoTracking()
            .Where(f => f.EntityType == type && f.EntityId == id && !f.Done && f.DueAt <= now)
            .OrderBy(f => f.DueAt)
            .Select(f => new { f.Id, f.DueAt, f.HasTime, f.Note })
            .ToListAsync(cancellationToken);
        if (scope.PartnerAgency is { } agency)
        {
            due = await PartnerVisibility.FilterChildrenAsync(db, type, id, nameof(Followup), due, f => f.Id,
                agency, scope.MeId, cancellationToken);
        }

        return due.Take(FollowupLimit).Select(f => new UrgentView(
            UrgencyRules.FollowupDue(f.DueAt, now, f.HasTime), Note(f.Note), address + "wiedervorlagen", true));
    }

    private static void AddNews(List<UrgentView> lines, News fresh, string address, bool partner)
    {
        if (fresh.Entries is { Count: > 0 } entries)
        {
            var visit = fresh.Since is { } since
                ? $". {(partner ? "Sie waren" : "Du warst")} zuletzt {RecordVisits.VisitLabel(MeetingTime.Local(since), MeetingTime.Local(DateTime.UtcNow))} hier."
                : null;
            lines.Add(new UrgentView(NewsTitle(entries.Count, partner), RecordVisits.Summarise(entries) + visit, address + "historie", false));
        }
    }

    // reads the stamp, never writes it
    private async Task<News> NewsAsync(string type, string id, ClaimsPrincipal viewer,
        CancellationToken cancellationToken)
    {
        var since = await accessLog.PreviousVisitAsync(type, id, cancellationToken);
        return new News(since is { } visit
            ? await timeline.GetNewSinceAsync(type, id, viewer, visit, cancellationToken)
            : null, since);
    }

    private static string NewsTitle(int count, bool partner)
    {
        var since = $"seit {(partner ? "Ihrem" : "deinem")} letzten Besuch";
        if (count == 1)
        {
            return $"Ein neuer Eintrag {since}";
        }

        var number = ListWording.Count(count);
        return $"{char.ToUpperInvariant(number[0])}{number[1..]} neue Einträge {since}";
    }

    // mentions are dropped, a note never names a hidden record
    private static string Note(string? note)
    {
        var text = MentionParser.Strip(note).Trim();
        return text.Length == 0 ? "Ohne Notiz" : Cut(text);
    }

    private static string Cut(string text)
        => text.Length <= SubLimit
            ? text
            : text[..(char.IsHighSurrogate(text[SubLimit - 1]) ? SubLimit - 1 : SubLimit)].TrimEnd() + "…";
}
