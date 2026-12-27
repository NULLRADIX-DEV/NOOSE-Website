using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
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

    public Task<IReadOnlyList<UrgentView>> GetAsync(string entityType, string entityId, ClaimsPrincipal viewer,
        CancellationToken cancellationToken = default)
        => BuildAsync(entityType, entityId, viewer, null, true, cancellationToken);

    public Task<IReadOnlyList<UrgentView>> GetWithNewsAsync(string entityType, string entityId, ClaimsPrincipal viewer,
        IReadOnlyList<TimelineEntry>? news, CancellationToken cancellationToken = default)
        => BuildAsync(entityType, entityId, viewer, news, false, cancellationToken);

    private Task<IReadOnlyList<UrgentView>> BuildAsync(string entityType, string entityId, ClaimsPrincipal viewer,
        IReadOnlyList<TimelineEntry>? news, bool loadNews, CancellationToken cancellationToken)
        => entityType switch
        {
            nameof(Person) => PersonAsync(entityId, viewer, news, loadNews, cancellationToken),
            // operations and factions join here
            _ => Task.FromResult<IReadOnlyList<UrgentView>>([]),
        };

    private async Task<IReadOnlyList<UrgentView>> PersonAsync(string id, ClaimsPrincipal viewer,
        IReadOnlyList<TimelineEntry>? news, bool loadNews, CancellationToken cancellationToken)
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
            var due = await db.Followups.AsNoTracking()
                .Where(f => f.EntityType == nameof(Person) && f.EntityId == id && !f.Done && f.DueAt <= now)
                .OrderBy(f => f.DueAt)
                .Select(f => new { f.Id, f.DueAt, f.Note })
                .ToListAsync(cancellationToken);
            if (scope.PartnerAgency is { } agency)
            {
                due = await PartnerVisibility.FilterChildrenAsync(db, nameof(Person), id, nameof(Followup), due, f => f.Id,
                    agency, scope.MeId, cancellationToken);
            }

            lines.AddRange(due.Take(FollowupLimit).Select(f => new UrgentView(
                UrgencyRules.FollowupDue(f.DueAt, now), Note(f.Note), address + "wiedervorlagen", true)));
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
            var fresh = loadNews ? await NewsAsync(id, viewer, cancellationToken) : news;
            if (fresh is { Count: > 0 })
            {
                lines.Add(new UrgentView(NewsTitle(fresh.Count), $"Zuletzt: {Cut(fresh[0].Title)}", address + "historie", false));
            }
        }

        if (!scope.IsPartner
            && await publicWanted.GetBannerForPersonAsync(id, cancellationToken) is { Status: PublicWantedStatus.Beantragt })
        {
            lines.Add(new UrgentView("Öffentliche Ausschreibung ist beantragt", "Wartet auf eine Entscheidung",
                address + "oeffentlich", false));
        }

        return lines;
    }

    // reads the stamp, never writes it
    private async Task<IReadOnlyList<TimelineEntry>?> NewsAsync(string id, ClaimsPrincipal viewer,
        CancellationToken cancellationToken)
    {
        var since = await accessLog.PreviousVisitAsync(nameof(Person), id, cancellationToken);
        return since is { } visit
            ? await timeline.GetNewSinceAsync(nameof(Person), id, viewer, visit, cancellationToken)
            : null;
    }

    private static string NewsTitle(int count)
    {
        if (count == 1)
        {
            return "Ein neuer Eintrag seit deinem letzten Besuch";
        }

        var number = ListWording.Count(count);
        return $"{char.ToUpperInvariant(number[0])}{number[1..]} neue Einträge seit deinem letzten Besuch";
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
