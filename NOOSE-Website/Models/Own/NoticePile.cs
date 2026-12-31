using NOOSE_Website.Data.Entities.Notifications;
using NOOSE_Website.Models.Analysis;

namespace NOOSE_Website.Models.Own;

/// <summary>The notifications of the inbox page: everything unread and as many pages as were asked for.</summary>
public static class NoticePile
{
    /// <summary>Unread ones that move to the top at once; more follow with their pages.</summary>
    public const int UnreadLimit = 100;

    /// <summary>Both reads as one list; what is unread and on a page stands there once.</summary>
    public static IReadOnlyList<Notification> Merge(IEnumerable<Notification> unread, IEnumerable<Notification> page)
        => unread.Concat(page).DistinctBy(n => n.Id).ToList();

    /// <summary>What the page says first.</summary>
    /// <param name="total">Notifications the filter leaves over.</param>
    /// <param name="unread">Unread ones in all.</param>
    public static string Sentence(int total, int unread, bool filtered)
    {
        if (filtered)
        {
            return total == 0 ? "Dazu gibt es keine Meldung." : $"{NumberWords.Start(NumberWords.Count(total, "eine Meldung", "Meldungen"))} {NumberWords.Verb(total, "passt", "passen")} dazu.";
        }
        return (total, unread) switch
        {
            (0, _) => "Noch hat dich nichts erreicht.",
            (_, 0) => "Du hast alles gelesen.",
            (_, 1) => "Eine Meldung ist neu.",
            _ => $"{NumberWords.Start(NumberWords.Of(unread))} Meldungen sind neu.",
        };
    }
}
