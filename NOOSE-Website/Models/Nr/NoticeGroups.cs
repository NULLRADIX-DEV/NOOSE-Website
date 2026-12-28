using System.Globalization;
using NOOSE_Website.Data.Entities.Notifications;

namespace NOOSE_Website.Models.Nr;

/// <summary>Notifications under one heading; <paramref name="Name"/> is "Neu", "Heute", "Gestern" or "Früher".</summary>
public sealed record NoticeGroup(string Name, IReadOnlyList<NoticeLine> Lines);

/// <summary>One notification with its time in the words of its group.</summary>
public sealed record NoticeLine(Notification Notice, string When);

/// <summary>Sorts the notifications of the header: what is unread first, the rest by day.</summary>
public static class NoticeGroups
{
    public const string New = "Neu";

    public static IReadOnlyList<NoticeGroup> Of(IEnumerable<Notification> notices, DateTime nowUtc)
    {
        var today = MonthWords.Local(nowUtc).Date;
        return notices.OrderByDescending(n => n.CreatedAt)
            .GroupBy(n => n.ReadAt is null ? New : Day(n.CreatedAt, today))
            // unread leads, the days follow from newest to oldest
            .OrderBy(g => g.Key == New ? 0 : 1)
            .Select(g => new NoticeGroup(g.Key, g.Select(n => new NoticeLine(n, When(n.CreatedAt, today, g.Key))).ToList()))
            .ToList();
    }

    private static string Day(DateTime utc, DateTime today)
        => (today - MonthWords.Local(utc).Date).Days switch { <= 0 => "Heute", 1 => "Gestern", _ => "Früher" };

    // the heading already names the day
    private static string When(DateTime utc, DateTime today, string group)
    {
        var local = MonthWords.Local(utc);
        var clock = local.ToString("HH:mm", CultureInfo.InvariantCulture);
        return (today - local.Date).Days switch
        {
            <= 0 => clock,
            1 => group == New ? $"Gestern {clock}" : clock,
            _ => local.Year == today.Year ? $"{local:dd.MM.} {clock}" : $"{local:dd.MM.yyyy}",
        };
    }
}
