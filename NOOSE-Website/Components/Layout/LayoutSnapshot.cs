using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Navigation;

namespace NOOSE_Website.Components.Layout;

/// <summary>What the layout shows its own viewer, carried from the prerender into the circuit.</summary>
/// <remarks>Display only: the circuit takes the partner fields from the services again, never from the page.</remarks>
public sealed record LayoutSnapshot(
    SystemConfiguration Configuration,
    string? AvatarUrl,
    bool IsPartner,
    string[]? AllowedPartnerTypes,
    PartnerFeature PartnerFeatures,
    NavPreferences Prefs,
    int Unread)
{
    /// <summary>Viewer it was loaded for; empty when signed out.</summary>
    public string AgentId { get; init; } = string.Empty;

    /// <summary>When the load started.</summary>
    public DateTime TakenAtUtc { get; init; }
}
