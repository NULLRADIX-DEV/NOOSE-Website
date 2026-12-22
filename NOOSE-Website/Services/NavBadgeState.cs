using System.Collections.Concurrent;
using System.Security.Claims;
using NOOSE_Website.Authorization;
using NOOSE_Website.Infrastructure.Announcements;
using NOOSE_Website.Infrastructure.Chat;
using NOOSE_Website.Infrastructure.Shares;
using NOOSE_Website.Navigation;
using NOOSE_Website.Services.Administration;
using NOOSE_Website.Services.Public;

namespace NOOSE_Website.Services;

/// <summary>Open-item counts behind the navigation badges, shared by drawer and app bar menus of one circuit.</summary>
public sealed class NavBadgeState(
    IAgentManagementService agentService,
    ITaskforceService taskforceService,
    IPersonnelFileService personnelFileService,
    IRequestService requestService,
    IPublicWantedService publicWanted,
    IBountyService bounty,
    IAnnouncementService boardService,
    IRegulationService regulationService,
    IWarrantService warrantService,
    IAdministrationChatService administrationChat,
    IBewerbungService applications,
    ITicketService tickets,
    SharesBroadcaster sharesBroadcaster,
    AcknowledgmentBroadcaster acknowledgmentBroadcaster,
    NavBadgeHub hub,
    AdministrationChatBroadcaster administrationChatBroadcaster,
    BewerbungBroadcaster applicationBroadcaster,
    TicketBroadcaster ticketBroadcaster,
    ILogger<NavBadgeState> logger) : IDisposable
{
    /// <summary>Badge key of new applications.</summary>
    public const string Applications = "applications";

    /// <summary>Badge key of tickets nobody took yet.</summary>
    public const string Tickets = "tickets";

    // guards counts
    private readonly SemaphoreSlim _gate = new(1, 1);
    // newest read
    private readonly Dictionary<string, long> _stored = new(StringComparer.Ordinal);
    private long _issued;
    private readonly ConcurrentDictionary<string, int> _counts = new(StringComparer.Ordinal);
    private ClaimsPrincipal? _user;
    private Task? _initialized;
    private bool _subscribed;

    /// <summary>Fired after any count changed; handlers marshal onto their own renderer.</summary>
    public event Action? Changed;

    /// <summary>Open items behind a catalog badge key, 0 when unknown.</summary>
    public int Count(string? badgeKey)
    {
        // gate per read
        if (badgeKey is null || _user is not { } user || !MayHave(badgeKey, user))
        {
            return 0;
        }
        return NavBadgeHub.Owns(badgeKey) ? hub.Count(badgeKey) : _counts.GetValueOrDefault(badgeKey);
    }

    /// <summary>Open items behind an entry; a bundle sums the pages the viewer may open.</summary>
    public int Count(NavEntry entry, Func<NavEntry, bool> allowed)
        => entry.Bundle is null ? Count(entry.BadgeKey) : NavAreaCatalog.Members(entry, allowed).Sum(e => Count(e.BadgeKey));

    /// <summary>Badge key that colours an entry; a bundle takes its first page with something open.</summary>
    public string? KeyOf(NavEntry entry, Func<NavEntry, bool> allowed)
        => entry.Bundle is null
            ? entry.BadgeKey
            : NavAreaCatalog.Members(entry, allowed).FirstOrDefault(e => Count(e.BadgeKey) > 0)?.BadgeKey;

    // per-viewer gate
    private static bool MayHave(string badgeKey, ClaimsPrincipal user) => badgeKey switch
    {
        NavBadgeHub.Financing or NavBadgeHub.Food => user.IsLeadership(),
        NavBadgeHub.Tips => user.IsInternalAgent(),
        "administration-chat" => user.MayAdministrationWrite(),
        Applications => user.MayStaffing(),
        Tickets => user.MayTicketRead(),
        "shares" => user.MayHighestClassification() || user.IsLeadership(),
        _ => true
    };

    /// <summary>Loads once per circuit; prerender (live false) loads and subscribes nothing.</summary>
    public Task InitializeAsync(ClaimsPrincipal user, bool live)
    {
        // partner, prerender: none
        if (user.IsPartner() || !live)
        {
            return Task.CompletedTask;
        }
        _user = user;
        if (!_subscribed)
        {
            _subscribed = true;
            sharesBroadcaster.Modified += OnSharesModified;
            acknowledgmentBroadcaster.Modified += OnAcknowledgmentModified;
            administrationChatBroadcaster.Modified += OnAdministrationChatModified;
            administrationChatBroadcaster.ReadMarked += OnAdministrationChatRead;
            applicationBroadcaster.Modified += OnApplicationModified;
            ticketBroadcaster.ListModified += OnTicketModified;
            hub.Changed += OnHubChanged;
        }
        return _initialized ??= ReloadAsync(LoadSharesAsync, LoadAcknowledgmentsAsync, LoadRegulationAsync,
            LoadFinancingAsync, LoadFoodAsync, LoadTipsAsync, LoadAdministrationChatAsync, LoadApplicationsAsync, LoadTicketsAsync);
    }

    // loaders run parallel
    private async Task ReloadAsync(params Func<ClaimsPrincipal, Task>[] loaders)
    {
        if (_user is not { } user)
        {
            return;
        }
        var before = _counts.ToArray();
        await Task.WhenAll(loaders.Select(load => load(user)));
        if (Differs(before))
        {
            RaiseChanged();
        }
    }

    private bool Differs(KeyValuePair<string, int>[] before)
    {
        var old = before.ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);
        return _counts.Any(p => old.GetValueOrDefault(p.Key) != p.Value);
    }

    // errors only logged
    private Task LoadAcknowledgmentsAsync(ClaimsPrincipal user)
        => Set("acknowledgments", () => boardService.GetOpenAcknowledgmentsCountAsync(user), "Quittierungs-Badge", true);

    private Task LoadRegulationAsync(ClaimsPrincipal user)
        => Set("regulation", () => regulationService.GetOpenCountAsync(user), "Badge der Dienstverordnung", true);

    // sums open inbox items (same sources as the shares page)
    private Task LoadSharesAsync(ClaimsPrincipal user) => Set("shares", async () =>
    {
        var parts = new List<Task<int>>();

        // classification-upgrade requests are decided from Senior Special Agent up
        if (user.MayHighestClassification())
        {
            parts.Add(requestService.GetOpenCountAsync(ViewerScope.From(user)));
            // added here rather than inside GetOpenCountAsync: the dashboard reads that one unconditionally for
            // every agent and labels the number "Hochstufung"
            parts.Add(publicWanted.GetPendingRequestCountAsync(ViewerScope.From(user)));
            parts.Add(bounty.GetPendingRequestCountAsync(ViewerScope.From(user)));
        }

        // registrations, name changes, profile pictures, taskforce and promotion requests are leadership-only
        if (user.IsLeadership())
        {
            parts.Add(CountOfAsync(agentService.GetPendingAsync()));
            parts.Add(CountOfAsync(agentService.GetPendingNameChangesAsync()));
            parts.Add(CountOfAsync(agentService.GetPendingAvatarsAsync()));
            parts.Add(CountOfAsync(taskforceService.GetRequestedAsync()));
            parts.Add(personnelFileService.CountOpenPromotionRequestsAsync(user));
            // non-signers: zero
            parts.Add(warrantService.GetOpenCountAsync(user));
        }
        return (await Task.WhenAll(parts)).Sum();
    }, "Freigaben-Badge", MayHave("shares", user));

    private static async Task<int> CountOfAsync<T>(Task<List<T>> list) => (await list).Count;

    // the entry is visible to every agent, but only deciders get a count
    private Task LoadFinancingAsync(ClaimsPrincipal user)
        => LoadSharedAsync(NavBadgeHub.Financing, user, "Finanzierungs-Badge");

    // the entry is visible to every agent, but only deciders get a count
    private Task LoadFoodAsync(ClaimsPrincipal user)
        => LoadSharedAsync(NavBadgeHub.Food, user, "Verpflegungs-Badge");

    // all internal agents
    private Task LoadTipsAsync(ClaimsPrincipal user)
        => LoadSharedAsync(NavBadgeHub.Tips, user, "Hinweis-Badge");

    // members who may write carry a read mark
    private Task LoadAdministrationChatAsync(ClaimsPrincipal user)
        => Set("administration-chat", async () => (await administrationChat.GetReadStateAsync(user)).Unread,
            "Administration-Badge", MayHave("administration-chat", user));

    private Task LoadApplicationsAsync(ClaimsPrincipal user)
        => Set(Applications, () => applications.GetNewCountAsync(user), "Bewerbungs-Badge", MayHave(Applications, user));

    private Task LoadTicketsAsync(ClaimsPrincipal user)
        => Set(Tickets, () => tickets.GetNewCountAsync(user), "Ticket-Badge", MayHave(Tickets, user));

    private async Task LoadSharedAsync(string badgeKey, ClaimsPrincipal user, string what)
    {
        if (!MayHave(badgeKey, user))
        {
            return;
        }
        try
        {
            await hub.EnsureLoadedAsync(badgeKey);
        }
        catch (Exception ex)
        {
            /* best effort */
            logger.LogWarning(ex, "{Badge} konnte nicht geladen werden.", what);
        }
    }

    // gate before query
    private async Task Set(string key, Func<Task<int>> count, string what, bool allowed)
    {
        if (!allowed)
        {
            return;
        }
        try
        {
            // sequence before query
            var seq = Interlocked.Increment(ref _issued);
            var value = await count();
            await _gate.WaitAsync();
            try
            {
                if (_stored.GetValueOrDefault(key) < seq)
                {
                    _stored[key] = seq;
                    _counts[key] = value;
                }
            }
            finally
            {
                _gate.Release();
            }
        }
        catch (Exception ex)
        {
            /* best effort */
            logger.LogWarning(ex, "{Badge} konnte nicht geladen werden.", what);
        }
    }

    // a handler must never throw back into the broadcaster's invocation chain, or the live
    // subscribers later in the chain are skipped and the triggering page catches the fault
    private void Fire(params Func<ClaimsPrincipal, Task>[] loaders)
        => _ = Task.Run(async () =>
        {
            try { await ReloadAsync(loaders); }
            catch (Exception ex) { /* best effort */ logger.LogWarning(ex, "Navigations-Badges konnten nicht neu geladen werden."); }
        });

    private void OnSharesModified() => Fire(LoadSharesAsync);

    private void OnApplicationModified(string id) => FireAllowed(Applications, LoadApplicationsAsync);

    private void OnTicketModified(string id) => FireAllowed(Tickets, LoadTicketsAsync);

    private void FireAllowed(string badgeKey, Func<ClaimsPrincipal, Task> loader)
    {
        if (_user is { } user && MayHave(badgeKey, user))
        {
            Fire(loader);
        }
    }

    // forward visible only
    private void OnHubChanged(string badgeKey)
    {
        if (_user is { } user && MayHave(badgeKey, user))
        {
            RaiseChanged();
        }
    }

    // isolate handlers
    private void RaiseChanged()
    {
        var handlers = Changed;
        if (handlers is null)
        {
            return;
        }
        foreach (var handler in handlers.GetInvocationList().Cast<Action>())
        {
            try
            {
                handler();
            }
            catch (Exception ex)
            {
                /* best effort */
                logger.LogWarning(ex, "Ein Badge-Abonnent ist fehlgeschlagen.");
            }
        }
    }

    private void OnAdministrationChatModified(string room) => Fire(LoadAdministrationChatAsync);

    // only the own mark counts, another reader changes nothing here
    private void OnAdministrationChatRead(string agentId)
    {
        if (string.Equals(agentId, _user?.GetAgentId(), StringComparison.Ordinal))
        {
            Fire(LoadAdministrationChatAsync);
        }
    }

    // only react to this agent's own acknowledgment signal
    private void OnAcknowledgmentModified(string agentId)
    {
        if (string.Equals(agentId, _user?.GetAgentId(), StringComparison.Ordinal))
        {
            Fire(LoadAcknowledgmentsAsync, LoadRegulationAsync);
        }
    }

    public void Dispose()
    {
        sharesBroadcaster.Modified -= OnSharesModified;
        acknowledgmentBroadcaster.Modified -= OnAcknowledgmentModified;
        applicationBroadcaster.Modified -= OnApplicationModified;
        ticketBroadcaster.ListModified -= OnTicketModified;
        hub.Changed -= OnHubChanged;
        administrationChatBroadcaster.Modified -= OnAdministrationChatModified;
        administrationChatBroadcaster.ReadMarked -= OnAdministrationChatRead;
    }
}
