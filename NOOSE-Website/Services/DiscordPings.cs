using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Navigation;

namespace NOOSE_Website.Services;

/// <summary>Which Discord pings an agent chooses, their defaults, and when each goes out.</summary>
/// <remarks>Only default-on categories may ping in a channel; the rest come as DMs.</remarks>
public static class DiscordPings
{
    /// <summary>Local hour the daily digest goes out.</summary>
    public const int DigestHour = 18;

    /// <summary>Default-on categories with a recipient channel, in display order.</summary>
    public static readonly IReadOnlyList<NotificationType> Personal =
    [
        NotificationType.Mention,
        NotificationType.JobAssigned,
        NotificationType.JobDueSoon,
        NotificationType.AppointmentAssigned,
        NotificationType.Followup,
        NotificationType.AcknowledgmentReminder,
        NotificationType.SavedSearchHit,
        NotificationType.TestAssigned,
        NotificationType.TestDueReminder,
        NotificationType.TaskforceChat,
    ];

    /// <summary>Citizen bell categories; the portal has its own DM.</summary>
    public static readonly IReadOnlyList<NotificationType> CitizenOnly =
    [
        NotificationType.PublicTicketAnswered,
        NotificationType.PublicTipAnswered,
        NotificationType.PublicRewardPaid,
        NotificationType.PublicObjectionDecided,
    ];

    // always pinged
    private static readonly NotificationType[] Fixed = [NotificationType.InactivityNudge, NotificationType.EmergencyAlarm];

    /// <summary>Profile sections: always-ringing categories first, then the bell groups.</summary>
    public static readonly IReadOnlyList<NotificationMutes.Group> Groups =
    [
        new("Direkt an dich", MudBlazor.Icons.Material.Filled.PersonPin,
            NotificationMutes.Locked.Where(t => !Fixed.Contains(t)).ToList()),
        .. NotificationMutes.Groups
            .Select(g => g with { Types = g.Types.Where(t => !CitizenOnly.Contains(t)).ToList() })
            .Where(g => g.Types.Count > 0),
    ];

    private static readonly HashSet<NotificationType> Choosable = Groups.SelectMany(g => g.Types).ToHashSet();

    /// <summary>Whether this category pings by default and may ping in a channel.</summary>
    public static bool IsPersonal(NotificationType type) => Personal.Contains(type);

    /// <summary>Whether an agent decides if and when this category pings.</summary>
    public static bool IsChoosable(NotificationType type) => Choosable.Contains(type);

    /// <summary>Whether the ping may come in a channel; otherwise DM only.</summary>
    public static bool HasChannel(NotificationType type) => IsPersonal(type) && DiscordRouting.PingsRecipients(type);

    /// <summary>The agent's choice; opt-in categories stay off until switched on.</summary>
    public static DiscordPingMode ModeFor(NavPreferences prefs, NotificationType type)
    {
        if (!IsChoosable(type))
        {
            return DiscordPingMode.Instant;
        }
        var name = type.ToString();
        if (prefs.MutedPings.Contains(name))
        {
            return DiscordPingMode.Off;
        }
        if (prefs.DigestPings.Contains(name))
        {
            return DiscordPingMode.Digest;
        }
        return IsPersonal(type) || prefs.EnabledPings.Contains(name) ? DiscordPingMode.Instant : DiscordPingMode.Off;
    }

    /// <summary>Stores one mode and clears the others.</summary>
    public static void Set(NavPreferences prefs, NotificationType type, DiscordPingMode mode)
    {
        var name = type.ToString();
        prefs.DigestPings.Remove(name);
        prefs.MutedPings.Remove(name);
        prefs.EnabledPings.Remove(name);
        switch (mode)
        {
            case DiscordPingMode.Digest:
                prefs.DigestPings.Add(name);
                break;
            case DiscordPingMode.Off when IsPersonal(type):
                prefs.MutedPings.Add(name);
                break;
            case DiscordPingMode.Instant when !IsPersonal(type):
                prefs.EnabledPings.Add(name);
                break;
        }
    }
}
