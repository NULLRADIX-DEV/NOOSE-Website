using System.Globalization;
using NOOSE_Website.Models.Analysis;
using NOOSE_Website.Models.Changelog;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Navigation.Shell;

namespace NOOSE_Website.Models.Own;

/// <summary>Which lines of the updates are shown.</summary>
public sealed record UpdateFilter(ChangelogKind? Kind = null, string? Area = null)
{
    public bool Any => Kind is not null || Area is not null;
}

/// <summary>The updates one at a time; with a filter all lines it fits, whatever update they came with.</summary>
public static class UpdatePages
{
    /// <summary>Updates the side list names; older ones are reached by turning pages.</summary>
    public const int Named = 12;

    /// <summary>Lines a filter shows at first.</summary>
    public const int HitLimit = 60;

    public const string Address = "/neuerungen";

    /// <summary>Address of one update; the newest one has the plain one.</summary>
    public static string Of(IReadOnlyList<ChangelogUpdateView> updates, int index)
        => index == 0 ? Address : $"{Address}?stand={Uri.EscapeDataString(updates[index].Key)}";

    /// <summary>The updates of the side list; an older open one stands below them.</summary>
    public static IReadOnlyList<SideLink> Links(IReadOnlyList<ChangelogUpdateView> updates, int current)
        => Enumerable.Range(0, Math.Min(Named, updates.Count)).Concat(current >= Named ? [current] : [])
            .Select(i => new SideLink(updates[i].Date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture), Of(updates, i),
                updates[i].Unread > 0 ? updates[i].Unread : null, i == current, updates[i].Key)).ToList();

    public static string Day(ChangelogUpdateView update) => update.Date.ToString("d. MMMM yyyy", CultureInfo.GetCultureInfo("de-DE"));

    /// <summary>The update of a <c>?stand=</c> value, else the newest.</summary>
    public static int Find(IReadOnlyList<ChangelogUpdateView> updates, string? key)
    {
        for (var i = 0; i < updates.Count; i++)
        {
            if (updates[i].Key == key)
            {
                return i;
            }
        }
        return 0;
    }

    /// <summary>The updates with the lines a filter leaves over; empty ones are gone.</summary>
    public static IReadOnlyList<ChangelogUpdateView> Filtered(IReadOnlyList<ChangelogUpdateView> updates, UpdateFilter filter, DateTime? lastSeenUtc)
        => updates.Select(u =>
            {
                var lines = u.Entries.Where(e => filter.Kind is null || e.Kind == filter.Kind)
                    .Where(e => filter.Area is null || string.Equals(e.Area, filter.Area, StringComparison.OrdinalIgnoreCase)).ToList();
                return u with { Entries = lines, Unread = lines.Count(e => e.ArrivedAt > lastSeenUtc) };
            })
            .Where(u => u.Entries.Count > 0).ToList();

    /// <summary>Lines of one update under their kind, in the order of the kinds.</summary>
    public static IReadOnlyList<(ChangelogKind Kind, IReadOnlyList<ChangelogEntryView> Lines)> Kinds(ChangelogUpdateView update)
        => ChangelogKindDisplay.All.Select(k => (k, (IReadOnlyList<ChangelogEntryView>)update.Entries.Where(e => e.Kind == k).ToList()))
            .Where(g => g.Item2.Count > 0).ToList();

    public static IReadOnlyList<string> Areas(IReadOnlyList<ChangelogUpdateView> updates)
        => updates.SelectMany(u => u.Entries).Select(e => e.Area).Where(a => !string.IsNullOrWhiteSpace(a)).Select(a => a!)
            .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(a => a, StringComparer.CurrentCulture).ToList();

    /// <summary>What came since the last visit.</summary>
    public static string Sentence(int unread) => unread switch
    {
        0 => "Seit deinem letzten Besuch hat sich nichts geändert.",
        1 => "Seit deinem letzten Besuch ist eine Änderung dazugekommen.",
        _ => $"Seit deinem letzten Besuch sind {NumberWords.Of(unread)} Änderungen dazugekommen.",
    };

    /// <summary>"3.2.14" of "3.2.14, 3.2.13".</summary>
    public static string Newest(ChangelogUpdateView update) => update.Versions.Split(',')[0].Trim();
}
