using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Own;

/// <summary>One kind of notification with what can be chosen about it.</summary>
/// <param name="Bell">It may stay silent in the app; the others always ring.</param>
/// <param name="Ping">When Discord and the phone say it is open to choice.</param>
public sealed record NoticeChoice(NotificationType Type, bool Bell, bool Ping);

/// <summary>Kinds of notifications that belong together.</summary>
/// <param name="Short">One word for the row of topics.</param>
public sealed record NoticeTopic(string Name, string Short, IReadOnlyList<NoticeChoice> Choices);

/// <summary>The kinds of notifications of the profile, one line each for the app and for Discord.</summary>
/// <remarks>Which kinds exist and what is open to choice stays with <see cref="NotificationMutes"/> and <see cref="DiscordPings"/>.</remarks>
public static class NoticeChoices
{
    /// <summary>What speaks to the agent directly first, then the groups of the bell.</summary>
    public static IReadOnlyList<NoticeTopic> Topics { get; } = Build();

    /// <summary>Rings and pings whatever is chosen.</summary>
    public static IReadOnlyList<NotificationType> Always { get; } = NotificationMutes.Locked.Where(t => !DiscordPings.IsChoosable(t)).ToList();

    private static List<NoticeTopic> Build()
    {
        var topics = NotificationMutes.Groups.Select(g => Topic(g)).ToList();
        // the groups of the pings hold one more, the kinds whose bell never stays silent
        var direct = DiscordPings.Groups.Where(g => topics.All(t => t.Name != g.Label)).Select(Topic);
        return [.. direct, .. topics];
    }

    private static NoticeTopic Topic(NotificationMutes.Group group) => new(group.Label, group.Label switch
    {
        "Direkt an dich" => "Direkt",
        "Meine Arbeit" => "Arbeit",
        "Termine und Besprechungen" => "Termine",
        "Behörde und Personal" => "Behörde",
        "Öffentlichkeit und Bürgerkontakt" => "Bürger",
        _ => group.Label,
    }, group.Types.Select(Choice).ToList());

    private static NoticeChoice Choice(NotificationType type) => new(type, NotificationMutes.IsMutable(type), DiscordPings.IsChoosable(type));
}
