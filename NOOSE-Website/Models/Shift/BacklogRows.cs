using System.Globalization;
using NOOSE_Website.Models.Analysis;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Navigation.Shell;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Shift;

/// <summary>Which open reminders the backlog shows.</summary>
public enum BacklogLook
{
    Overdue,
    Open,
    Reported,
    Nobody,
}

/// <summary>The chosen part of the backlog; what is overdue comes first.</summary>
public sealed record BacklogFilter(BacklogLook Look = BacklogLook.Overdue);

/// <summary>One open reminder of the house with its note as this viewer reads it.</summary>
public sealed record BacklogLine(FollowupBacklogItem Item, string? Note);

/// <summary>What stays undone in the house, and since when.</summary>
public static class BacklogRows
{
    private const string ByAge = "alter";
    private const string ByAgent = "agent";
    private const string ByRecord = "akte";

    // longest delay in days
    private static readonly (string Group, string Short, int Until)[] Spans =
    [
        ("Kommt noch", "Geplant", -1),
        ("Heute", "Heute", 0),
        ("Bis zu einer Woche überfällig", "1 Woche", 7),
        ("Bis zu einem Monat überfällig", "1 Monat", 30),
        ("Länger als einen Monat überfällig", "Länger", int.MaxValue),
    ];

    public static IReadOnlyList<FilterPreset<BacklogFilter>> Presets { get; } =
    [
        new("ueberfaellig", "Überfällig", new()),
        new("alle", "Alle offenen", new(BacklogLook.Open)),
        new("gemeldet", "Der Führung gemeldet", new(BacklogLook.Reported)),
        new("niemand", "Ohne Zuständigen", new(BacklogLook.Nobody)),
    ];

    public static IReadOnlyList<ListPreset> Orders { get; } =
        [new(ByAge, "Am längsten"), new(ByAgent, "Nach Agent"), new(ByRecord, "Nach Akte")];

    public static string? KeyOf(BacklogFilter filter)
        => filter.Look == BacklogLook.Overdue ? null : Presets.First(p => p.Filter == filter).Key;

    public static BacklogFilter Read(string? key) => Presets.FirstOrDefault(p => p.Key == key)?.Filter ?? new();

    /// <summary>The own list and the backlog of the house, side by side.</summary>
    public static IReadOnlyList<SideLink> Pages(int? mine, int? house, bool backlog) =>
    [
        new("Meine", FollowupPlanRules.Route, mine, !backlog),
        new("Rückstand der Behörde", FollowupPlanRules.BacklogRoute, house, backlog),
    ];

    public static bool Matches(BacklogLine line, BacklogFilter filter, string? search)
        => filter.Look switch
            {
                BacklogLook.Overdue => line.Item.DaysOverdue > 0,
                BacklogLook.Reported => line.Item.EscalatedAt is not null,
                BacklogLook.Nobody => !line.Item.ResponsibleSelectable,
                _ => true,
            }
            && (string.IsNullOrWhiteSpace(search)
                || new[] { line.Item.Display, line.Item.RecordLabel, line.Item.ResponsibleCodename, line.Note }
                    .Any(t => t?.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase) == true));

    /// <summary>The oldest first, or by agent or record with the oldest of each first.</summary>
    public static IReadOnlyList<BacklogLine> Ordered(IEnumerable<BacklogLine> lines, string order) => order switch
    {
        // unnamed ones last
        ByAgent => lines.OrderBy(l => l.Item.ResponsibleCodename is null).ThenBy(l => l.Item.ResponsibleCodename, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(l => l.Item.DueAt).ToList(),
        ByRecord => lines.OrderBy(l => l.Item.Display is null).ThenBy(l => l.Item.Display, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(l => l.Item.DueAt).ToList(),
        _ => lines.OrderBy(l => l.Item.DueAt).ToList(),
    };

    /// <summary>How much waits and how long, in one or two sentences.</summary>
    public static string Sentence(FollowupBacklog backlog)
    {
        var late = backlog.Items.Where(i => i.DaysOverdue > 0).ToList();
        var nobody = late.Count(i => !i.ResponsibleSelectable);
        if (late.Count == 0)
        {
            return backlog.Items.Count switch
            {
                0 => "Gerade ist nichts offen.",
                1 => "Nichts ist überfällig, ein Reminder ist noch offen.",
                var open => $"Nichts ist überfällig, {open.ToString(CultureInfo.InvariantCulture)} Reminder sind noch offen.",
            };
        }
        var since = late.Max(i => i.DaysOverdue);
        var days = since == 1 ? "gestern" : $"{since.ToString(CultureInfo.InvariantCulture)} Tagen";
        var first = late.Count == 1
            ? $"1 Reminder ist seit {days} überfällig."
            : $"{late.Count.ToString(CultureInfo.InvariantCulture)} Reminder sind überfällig, der älteste seit {days}.";
        return nobody switch
        {
            0 => first,
            1 => $"{first} Um einen kümmert sich niemand.",
            _ => $"{first} Um {nobody.ToString(CultureInfo.InvariantCulture)} kümmert sich niemand.",
        };
    }

    /// <summary>All open ones by their delay, the span of one row lit.</summary>
    public static Scene Picture(IReadOnlyList<FollowupBacklogItem> items, FollowupBacklogItem? lit = null)
        => LeadScenes.Backlog(Spans.Select((s, i) => (s.Short, items.Count(item => SpanOf(item) == i))).ToList(), lit is null ? -1 : SpanOf(lit));

    /// <param name="all">Every open one, for the picture.</param>
    public static RowView View(BacklogLine line, string order, IReadOnlyList<FollowupBacklogItem> all, DateTime nowUtc)
    {
        var item = line.Item;
        var agent = item.ResponsibleCodename ?? "Niemand";
        var able = item.ResponsibleSelectable || item.ResponsibleCodename is null;
        return new RowView(item.Id, item.Href ?? string.Empty,
            item.RecordVisible ? RecordNames.Short(item.Display ?? string.Empty) : "Akte nicht einsehbar",
            item.RecordLabel is { } label ? $"{label}, {agent}" : agent,
            ListWording.Summary(line.Note) ?? string.Empty, null, Age(item, nowUtc), item.DaysOverdue > 0,
            order switch
            {
                ByAgent => agent,
                ByRecord => null,
                _ => Spans[SpanOf(item)].Group,
            },
            Picture(all, item),
            new PreviewView(line.Note ?? (item.RecordVisible ? $"{item.RecordLabel} wieder ansehen." : "Du bist zuständig, darfst die Akte aber nicht sehen."), null,
            [
                ("Fällig", ReminderTimes.Stamp(item.DueAt, item.HasTime)),
                ("Zuständig", able ? agent : $"{agent}, nicht mehr zuteilbar"),
                ("Der Führung gemeldet", item.EscalatedAt is { } told ? MeetingTime.Day(told).ToString("dd.MM.yyyy", CultureInfo.InvariantCulture) : string.Empty),
            ])
            {
                Agents = NamedAgent.Of(item.ResponsibleAgentId, item.ResponsibleCodename),
            });
    }

    /// <summary>How long it waits, or when it comes.</summary>
    public static string Age(FollowupBacklogItem item, DateTime nowUtc) => item.DaysOverdue switch
    {
        > 1 => $"Seit {item.DaysOverdue.ToString(CultureInfo.InvariantCulture)} Tagen überfällig",
        1 => "Seit gestern überfällig",
        0 when item.HasTime => item.DueAt > nowUtc ? $"Heute um {ReminderTimes.Clock(item.DueAt)}" : $"Heute seit {ReminderTimes.Clock(item.DueAt)} fällig",
        0 => "Heute fällig",
        -1 => item.HasTime ? $"Morgen um {ReminderTimes.Clock(item.DueAt)}" : "Morgen fällig",
        _ => $"In {(-item.DaysOverdue).ToString(CultureInfo.InvariantCulture)} Tagen fällig",
    };

    private static int SpanOf(FollowupBacklogItem item) => Array.FindIndex(Spans, s => item.DaysOverdue <= s.Until);
}
