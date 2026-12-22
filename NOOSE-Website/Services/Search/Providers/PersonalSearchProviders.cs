using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Llm;
using NOOSE_Website.Data.Entities.Notifications;
using NOOSE_Website.Data.Entities.Watchlist;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services.Public;

namespace NOOSE_Website.Services.Search.Providers;

/// <summary>The viewer's own NOOSEI conversations, by title.</summary>
/// <remarks>
/// Titles only. The messages themselves are deliberately out: a stored tool answer can be stale with respect to
/// the owner's current scope (that is what the conversation's rights stamp exists for), so replaying one through
/// the search would hand back something the owner may no longer see. There is no AI-owner arm either — reading a
/// specific conversation on a concrete suspicion is a targeted power, and a dragnet is not.
/// Never in a Discord channel: the title is the first question, and it may name any record.
/// </remarks>
public sealed class NooseiConversationSearchProvider(IDbContextFactory<AppDbContext> dbFactory) : ISearchProvider
{
    public string Category => nameof(NooseiConversation);

    public PartnerAccess Partner => PartnerAccess.Never;

    public bool AppliesTo(SearchViewer viewer) => !viewer.IsPartner && viewer.MeId is { Length: > 0 }
        && !viewer.Scope.Clearance.ChannelOnly;

    public async Task<IReadOnlyList<SearchHit>> SearchAsync(SearchQuery query, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var meId = query.Scope.MeId;
        var q = db.NooseiConversations.Where(u => u.AgentId == meId);
        if (query.HasText)
        {
            var s = query.Text;
            q = q.Where(u => u.Title.Contains(s));
        }
        return await q.OrderByDescending(u => u.LastMessageAt).Take(query.PerCategory)
            .Select(u => new SearchHit(nameof(NooseiConversation), u.Id, u.Title, string.Empty, string.Empty)
            {
                Timestamp = u.LastMessageAt,
                Href = "/ki-assistent",
            })
            .ToListAsync(cancellationToken);
    }
}

/// <summary>The viewer's own notifications, without those about a record they may not see here and now.</summary>
/// <remarks>A title outlives the right to its record, and in a Discord channel fewer records may be named at all. A
/// saved-search report names its hits without a link: on the site the closed names are cut as in the bell, a channel
/// leaves the report out, because <see cref="HiddenNames"/> misses one-word and cut-off names.</remarks>
public sealed class NotificationSearchProvider(IDbContextFactory<AppDbContext> dbFactory) : ISearchProvider
{
    public string Category => nameof(Notification);

    public PartnerAccess Partner => PartnerAccess.Never;

    public bool AppliesTo(SearchViewer viewer) => viewer.MeId is { Length: > 0 };

    public async Task<IReadOnlyList<SearchHit>> SearchAsync(SearchQuery query, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var meId = query.Scope.MeId;
        var q = db.Notifications.Where(n => n.RecipientId == meId);
        if (query.Scope.Clearance.ChannelOnly)
        {
            q = q.Where(n => n.Type != NotificationType.SavedSearchHit);
        }
        if (query.HasText)
        {
            var s = query.Text;
            q = q.Where(n => n.Title.Contains(s));
        }
        // over-fetched: hidden ones drop out below
        var rows = await q.OrderByDescending(n => n.CreatedAt).Take(query.PerCategory * 4)
            .Select(n => new { n.Id, n.Type, n.Title, n.CreatedAt, n.Href })
            .ToListAsync(cancellationToken);
        var hidden = await RecordVisibility.HiddenRefsAsync(db,
            rows.Select(n => LinkedRecords.Of(n.Href)).OfType<(string Type, string Id)>().ToList(), query.Scope, cancellationToken);
        // an expired notice is named without a link to its file
        var closed = rows.Count == 0 ? [] : await PublicNoticeNames.ClosedNumbersAsync(db, query.Scope.Clearance, cancellationToken);
        var names = rows.Any(n => n.Type == NotificationType.SavedSearchHit)
            ? await HiddenNames.LoadAsync(db, query.Scope, cancellationToken)
            : null;
        return rows
            .Where(n => LinkedRecords.Of(n.Href) is not { } record || !hidden.Contains(record))
            .Where(n => !PublicNoticeNames.Quotes(closed, n.Title))
            .Select(n => (Row: n, Shown: names is not null && n.Type == NotificationType.SavedSearchHit
                ? SavedSearchRules.WithoutHits(n.Title, names)
                : n.Title))
            // matched only the cut names
            .Where(n => n.Shown == n.Row.Title || !query.HasText || n.Shown.Contains(query.Text, StringComparison.OrdinalIgnoreCase))
            .Take(query.PerCategory)
            .Select(n => new SearchHit(nameof(Notification), n.Row.Id, n.Shown, string.Empty, string.Empty)
            {
                Timestamp = n.Row.CreatedAt,
                Href = n.Row.Href,
            })
            .ToList();
    }
}

/// <summary>The viewer's own saved searches, by name; never in a Discord channel. The stored criteria are not a match field.</summary>
public sealed class SavedSearchSearchProvider(IDbContextFactory<AppDbContext> dbFactory) : ISearchProvider
{
    public string Category => nameof(SavedSearch);

    public PartnerAccess Partner => PartnerAccess.Never;

    public bool AppliesTo(SearchViewer viewer) => viewer.MeId is { Length: > 0 } && !viewer.Scope.Clearance.ChannelOnly;

    public async Task<IReadOnlyList<SearchHit>> SearchAsync(SearchQuery query, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var meId = query.Scope.MeId;
        var q = db.SavedSearch.Where(g => g.AgentId == meId);
        if (query.HasText)
        {
            var s = query.Text;
            q = q.Where(g => g.Name.Contains(s));
        }
        return await q.OrderBy(g => g.Name).Take(query.PerCategory)
            .Select(g => new SearchHit(nameof(SavedSearch), g.Id, g.Name, string.Empty, string.Empty)
            {
                Href = "/suche",
            })
            .ToListAsync(cancellationToken);
    }
}

/// <summary>The viewer's own graph layouts, by name; never in a Discord channel. The layout JSON holds record ids and is not a match field.</summary>
public sealed class GraphCanvasLayoutSearchProvider(IDbContextFactory<AppDbContext> dbFactory) : ISearchProvider
{
    public string Category => nameof(GraphCanvasLayout);

    public PartnerAccess Partner => PartnerAccess.Never;

    public bool AppliesTo(SearchViewer viewer) => viewer.MeId is { Length: > 0 } && !viewer.Scope.Clearance.ChannelOnly;

    public async Task<IReadOnlyList<SearchHit>> SearchAsync(SearchQuery query, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var meId = query.Scope.MeId;
        var q = db.GraphCanvasLayouts.Where(l => l.AgentId == meId);
        if (query.HasText)
        {
            var s = query.Text;
            q = q.Where(l => l.Name.Contains(s));
        }
        return await q.OrderBy(l => l.Name).Take(query.PerCategory)
            .Select(l => new SearchHit(nameof(GraphCanvasLayout), l.Id, l.Name, string.Empty, string.Empty)
            {
                Href = "/graph",
            })
            .ToListAsync(cancellationToken);
    }
}

/// <summary>The viewer's own watchlist. Only the resolved record title, and only while it stays resolvable.</summary>
/// <remarks>An entry whose record the viewer may no longer see is dropped entirely rather than shown as
/// "(nicht mehr zugänglich)" — on the watchlist page that label is fine, but in a keyword search it would confirm
/// a match against a record they have lost access to.</remarks>
public sealed class WatchlistEntrySearchProvider(IDbContextFactory<AppDbContext> dbFactory) : ISearchProvider
{
    public string Category => nameof(WatchlistEntry);

    public PartnerAccess Partner => PartnerAccess.Never;

    public bool AppliesTo(SearchViewer viewer) => viewer.MeId is { Length: > 0 };

    public async Task<IReadOnlyList<SearchHit>> SearchAsync(SearchQuery query, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var meId = query.Scope.MeId;
        var raw = await db.Watchlists.Where(w => w.AgentId == meId)
            .OrderByDescending(w => w.CreatedAt)
            .Select(w => new { w.Id, w.EntityType, w.EntityId, w.CreatedAt })
            .Take(query.PerCategory * 4)
            .ToListAsync(cancellationToken);
        if (raw.Count == 0)
        {
            return [];
        }

        var parents = await SearchParentResolver.ResolveVisibleAsync(db,
            raw.Select(w => (w.EntityType, w.EntityId)).Distinct().ToList(), query.Viewer,
            query.HasTags ? query.TagIds : null, cancellationToken, query.IncludeArchived);

        var hits = new List<SearchHit>();
        foreach (var w in raw)
        {
            if (!parents.TryGetValue((w.EntityType, w.EntityId), out var record))
            {
                continue;
            }
            // matched on the resolved title, because that is the only text this row has
            if (query.HasText && !record.Title.Contains(query.Text, StringComparison.CurrentCultureIgnoreCase))
            {
                continue;
            }
            hits.Add(new SearchHit(nameof(WatchlistEntry), record.Id, record.Title,
                SearchCatalog.German(record.Type), record.CaseNumber, record.Type)
            {
                Timestamp = w.CreatedAt,
            });
            if (hits.Count >= query.PerCategory)
            {
                break;
            }
        }
        return hits;
    }
}

/// <summary>The viewer's own text snippets, by name and by the phrase itself.</summary>
/// <remarks>
/// Unlike the saved search's stored criteria, the text IS a match field: it is what the agent typed, and it is the
/// only way back to a snippet whose name they have forgotten. The preview is clipped after the query rather than
/// inside it, so the row stays a plain projection no provider has to translate. Never in a Discord channel.
/// </remarks>
public sealed class TextSnippetSearchProvider(IDbContextFactory<AppDbContext> dbFactory) : ISearchProvider
{
    /// <summary>Longest preview a result row carries.</summary>
    private const int PreviewLength = 160;

    public string Category => nameof(TextSnippet);

    public PartnerAccess Partner => PartnerAccess.Never;

    public bool AppliesTo(SearchViewer viewer) => viewer.MeId is { Length: > 0 } && !viewer.Scope.Clearance.ChannelOnly;

    public async Task<IReadOnlyList<SearchHit>> SearchAsync(SearchQuery query, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var meId = query.Scope.MeId;
        // the owner is part of every query, never a check afterwards
        var q = db.Textbausteine.Where(t => t.AgentId == meId);
        if (query.HasText)
        {
            var s = query.Text;
            q = q.Where(t => t.Name.Contains(s) || t.Text.Contains(s));
        }
        var rows = await q.OrderBy(t => t.Sorting).ThenBy(t => t.Name).Take(query.PerCategory)
            .Select(t => new { t.Id, t.Name, t.Text })
            .ToListAsync(cancellationToken);
        // the snippets are managed as a section of the own profile, so that is where a hit leads
        return rows
            .Select(t => new SearchHit(nameof(TextSnippet), t.Id, t.Name, Preview(t.Text), string.Empty)
            {
                Href = "/profil",
            })
            .ToList();
    }

    private static string Preview(string text)
        => text.Length <= PreviewLength ? text : text[..PreviewLength] + "…";
}
