using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Navigation;
using NOOSE_Website.Models.Shift;

namespace NOOSE_Website.Services;

/// <summary>Per-account navigation preferences: favorites, hidden/order, recents, drawer/group state.</summary>
public interface INavPreferencesService
{
    /// <summary>Fires after this circuit's user changed their preferences.</summary>
    event Action? Changed;

    /// <summary>Current preferences for an account (cached); empty defaults when unset.</summary>
    Task<NavPreferences> GetAsync(string agentId, CancellationToken cancellationToken = default);

    /// <summary>Pin or unpin a favorite (page or record), matched by its stable id.</summary>
    Task ToggleFavoriteAsync(string agentId, NavFavorite favorite, CancellationToken cancellationToken = default);

    /// <summary>Reorder favorites by their stable ids.</summary>
    Task ReorderFavoritesAsync(string agentId, IReadOnlyList<string> orderedIds, CancellationToken cancellationToken = default);

    /// <summary>Hide or show a catalog entry by key.</summary>
    Task SetHiddenAsync(string agentId, string key, bool hidden, CancellationToken cancellationToken = default);

    /// <summary>Set the personal entry order (catalog keys).</summary>
    Task SetOrderAsync(string agentId, IReadOnlyList<string> orderedKeys, CancellationToken cancellationToken = default);

    /// <summary>Set the custom landing route; null/empty clears it.</summary>
    Task SetStartRouteAsync(string agentId, string? route, CancellationToken cancellationToken = default);

    /// <summary>Remember the drawer open state.</summary>
    Task SetDrawerOpenAsync(string agentId, bool open, CancellationToken cancellationToken = default);

    /// <summary>Switch the drawer between the labelled list (null) and the classic icon rail.</summary>
    Task SetNavStyleAsync(string agentId, string? style, CancellationToken cancellationToken = default);

    /// <summary>Remember that a drawer group stays open beyond the page it belongs to.</summary>
    Task SetGroupOpenAsync(string agentId, string area, bool open, CancellationToken cancellationToken = default);

    /// <summary>Remember the drawer area the user last looked at.</summary>
    Task SetLastAreaAsync(string agentId, string? area, CancellationToken cancellationToken = default);

    /// <summary>Record a visited page/record (dedupes + caps).</summary>
    Task PushRecentAsync(string agentId, RecentItem item, CancellationToken cancellationToken = default);

    /// <summary>Stamp the chronicle as seen up to this instant.</summary>
    Task SetChronikLastSeenAsync(string agentId, DateTime seenUtc, CancellationToken cancellationToken = default);

    /// <summary>Stamp the changelog as seen up to this instant; the hint card appears only for what came after.</summary>
    Task SetNeuerungenLastSeenAsync(string agentId, DateTime seenUtc, CancellationToken cancellationToken = default);

    /// <summary>Stamp one source's findings as seen up to this instant; only ever moves forward.</summary>
    Task SetFindingsSeenAsync(string agentId, FindingSource source, DateTime seenUtc, CancellationToken cancellationToken = default);

    /// <summary>Turns the glossary explain-bubbles on or off for this agent.</summary>
    Task SetGlossarBlasenAsync(string agentId, bool enabled, CancellationToken cancellationToken = default);

    /// <summary>Sets how lively the interface moves for this agent.</summary>
    Task SetBewegungAsync(string agentId, FluidLevel level, CancellationToken cancellationToken = default);

    /// <summary>Leaves the agent out of (or back in) the anonymous usage statistics.</summary>
    Task SetUsageStatsOptOutAsync(string agentId, bool optOut, CancellationToken cancellationToken = default);

    /// <summary>Lets one notification category ring the bell or arrive already read; locked categories are ignored.</summary>
    Task SetNotificationMutedAsync(string agentId, NotificationType type, bool muted, CancellationToken cancellationToken = default);

    /// <summary>Keeps the bell quiet while a filed absence covers today.</summary>
    Task SetQuietDuringAbsenceAsync(string agentId, bool quiet, CancellationToken cancellationToken = default);

    /// <summary>Sets if and when a category pings on Discord; fixed ones are ignored.</summary>
    Task SetDiscordPingAsync(string agentId, NotificationType type, DiscordPingMode mode, CancellationToken cancellationToken = default);

    /// <summary>Pings with a channel go there instead of as a DM.</summary>
    Task SetChannelPingsAsync(string agentId, bool inChannel, CancellationToken cancellationToken = default);

    /// <summary>Records that an agent reached one onboarding step. Idempotent, and cheap enough to call blind.</summary>
    Task MarkOnboardingStepAsync(string agentId, string stepKey, CancellationToken cancellationToken = default);

    /// <summary>Saves a list view under a name; the same name overwrites. Rules in <see cref="SavedViewRules"/>.</summary>
    Task<SavedViewOutcome> SaveViewAsync(string agentId, string label, string route, string icon, CancellationToken cancellationToken = default);

    /// <summary>Deletes one saved list view by its id.</summary>
    Task RemoveViewAsync(string agentId, string viewId, CancellationToken cancellationToken = default);

    /// <summary>Remembers which columns one list shows on phones; an empty choice is refused.</summary>
    /// <exception cref="ArgumentException">No list key, or no column left after dropping blanks and duplicates.</exception>
    Task SetMobileColumnsAsync(string agentId, string listKey, IReadOnlyList<string> columns, CancellationToken cancellationToken = default);

    /// <summary>Remembers table or board on the personnel page and how the board groups its columns.</summary>
    Task SetPersonnelViewAsync(string agentId, bool asList, PersonnelBoardGrouping grouping, CancellationToken cancellationToken = default);

    /// <summary>Remembers list or room of the evidence store.</summary>
    Task SetEvidenceViewAsync(string agentId, bool asList, CancellationToken cancellationToken = default);

    /// <summary>Records a look at "Meine Schicht" and returns where its "since your last visit" block starts.</summary>
    Task<ShiftWindow> StampShiftVisitAsync(string agentId, DateTime nowUtc, CancellationToken cancellationToken = default);

    /// <summary>Stable id for a favorite (used for reordering).</summary>
    static string FavoriteId(NavFavorite f)
        => f.Kind == "page" ? $"page:{f.Key}" : $"record:{f.EntityType}:{f.EntityId}";
}
