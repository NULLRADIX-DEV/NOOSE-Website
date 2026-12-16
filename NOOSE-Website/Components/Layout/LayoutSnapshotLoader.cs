using System.Diagnostics.CodeAnalysis;
using System.Security.Claims;
using NOOSE_Website.Authorization;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Navigation;
using NOOSE_Website.Services;

namespace NOOSE_Website.Components.Layout;

/// <summary>Loads the layout's data once per scope; the circuit adopts the prerender's copy.</summary>
public sealed class LayoutSnapshotLoader(ISystemSettingService settings, INavPreferencesService navPrefs,
    IAgentManagementService agents, INotificationService notifications, IPartnerVisibilityPolicyService partnerPolicy,
    IPartnerAgencyProfileService partnerProfiles, TimeProvider clock)
{
    /// <summary>Age past which an adopted copy is loaded again.</summary>
    public static readonly TimeSpan MaxAge = TimeSpan.FromSeconds(30);

    private Task<LayoutSnapshot>? _current;
    private string? _currentFor;
    private bool _adopted;

    /// <summary>Only a signed-in agent's copy goes into the page, never an anonymous or demo visitor's.</summary>
    public static bool Persistable(ClaimsPrincipal user) => !string.IsNullOrEmpty(user.GetAgentId()) && !user.IsDemo();

    /// <summary>Starts a fresh load in order settings, preferences, avatar, unread count; children join it.</summary>
    public Task<LayoutSnapshot> LoadAsync(ClaimsPrincipal user, CancellationToken cancellationToken = default)
    {
        var agentId = user.GetAgentId() ?? string.Empty;
        _currentFor = agentId;
        _current = FetchAsync(user, agentId, cancellationToken);
        return _current;
    }

    /// <summary>Takes the prerender's copy once per circuit if it is this viewer's; otherwise loads fresh.</summary>
    public Task<LayoutSnapshot> AdoptAsync(LayoutSnapshot? persisted, ClaimsPrincipal user, CancellationToken cancellationToken = default)
    {
        var agentId = user.GetAgentId();
        if (_adopted || persisted is null || !Persistable(user)
            || !string.Equals(persisted.AgentId, agentId, StringComparison.Ordinal))
        {
            return LoadAsync(user, cancellationToken);
        }
        _adopted = true;
        _currentFor = agentId;
        _current = WithRightsAsync(persisted, user, cancellationToken);
        return _current;
    }

    /// <summary>Loads again, for a copy older than <see cref="MaxAge"/>.</summary>
    public Task<LayoutSnapshot> RefreshAsync(ClaimsPrincipal user, CancellationToken cancellationToken = default)
        => LoadAsync(user, cancellationToken);

    /// <summary>The load the layout started for this viewer, if there is one.</summary>
    public bool TryJoin(ClaimsPrincipal user, [NotNullWhen(true)] out Task<LayoutSnapshot>? load)
    {
        load = _current is not null && string.Equals(_currentFor, user.GetAgentId() ?? string.Empty, StringComparison.Ordinal)
            ? _current
            : null;
        return load is not null;
    }

    /// <summary>Older than <see cref="MaxAge"/>.</summary>
    public bool IsStale(LayoutSnapshot snapshot) => clock.GetUtcNow().UtcDateTime - snapshot.TakenAtUtc > MaxAge;

    private async Task<LayoutSnapshot> FetchAsync(ClaimsPrincipal user, string agentId, CancellationToken cancellationToken)
    {
        var takenAt = clock.GetUtcNow().UtcDateTime;
        var configuration = await settings.GetAsync(cancellationToken);
        var prefs = new NavPreferences();
        string? avatarUrl = null;
        var unread = 0;
        if (agentId.Length > 0)
        {
            prefs = await navPrefs.GetAsync(agentId, cancellationToken);
            try { avatarUrl = AgentAvatar.Url((await agents.FindAsync(agentId, cancellationToken))?.AvatarFileName); }
            catch { /* best effort */ }
            unread = await notifications.GetUnreadCountAsync(user, cancellationToken);
        }
        var (isPartner, allowed, features) = await RightsAsync(user, cancellationToken);
        return new LayoutSnapshot(configuration, avatarUrl, isPartner, allowed, features, prefs, unread)
        {
            AgentId = agentId,
            TakenAtUtc = takenAt,
        };
    }

    private async Task<LayoutSnapshot> WithRightsAsync(LayoutSnapshot persisted, ClaimsPrincipal user, CancellationToken cancellationToken)
    {
        var (isPartner, allowed, features) = await RightsAsync(user, cancellationToken);
        return persisted with { IsPartner = isPartner, AllowedPartnerTypes = allowed, PartnerFeatures = features };
    }

    // never from page
    private async Task<(bool IsPartner, string[]? Allowed, PartnerFeature Features)> RightsAsync(ClaimsPrincipal user,
        CancellationToken cancellationToken)
    {
        if (!user.IsPartner())
        {
            return (false, null, PartnerFeature.None);
        }
        var allowed = await partnerPolicy.GetAllowedTypesAsync(user, cancellationToken);
        return (true, allowed?.ToArray(), await partnerProfiles.GetFeaturesAsync(user, cancellationToken));
    }
}
