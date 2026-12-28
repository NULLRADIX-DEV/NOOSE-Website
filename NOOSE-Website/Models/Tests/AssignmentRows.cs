using NOOSE_Website.Models.Analysis;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Nr;

namespace NOOSE_Website.Models.Tests;

/// <summary>Which assignments the desk of the tests shows.</summary>
public sealed record AssignmentFilter(AgentTestFilter Slice = AgentTestFilter.ZuKorrigieren);

/// <summary>Rows, orders and sentences of the assignments; for the Administration and the supervision.</summary>
public static class AssignmentRows
{
    public const string DefaultOrder = "dringend";
    private const string ByAgent = "agent";
    private const string ByTest = "test";

    /// <summary>What waits for points stands first and is the page's first view.</summary>
    public static IReadOnlyList<FilterPreset<AssignmentFilter>> Presets { get; } =
    [
        new("korrigieren", "Zu korrigieren", new()),
        new("offen", "Noch offen", new(AgentTestFilter.Offen)),
        new("ueberfaellig", "Überfällig", new(AgentTestFilter.Ueberfaellig)),
        new("korrigiert", "Korrigiert", new(AgentTestFilter.Erledigt)),
        new("alle", "Alle", new(AgentTestFilter.Alle)),
    ];

    public static IReadOnlyList<ListPreset> Orders { get; } =
    [
        new(DefaultOrder, "Das Nächste zuerst"),
        new(ByAgent, "Nach Agent"),
        new(ByTest, "Nach Test"),
    ];

    /// <summary>The address value of a filter; the first view has none.</summary>
    public static string? KeyOf(AssignmentFilter filter)
        => filter == Presets[0].Filter ? null : Presets.FirstOrDefault(p => p.Filter == filter)?.Key;

    public static AssignmentFilter Read(string? key) => Presets.FirstOrDefault(p => p.Key == key)?.Filter ?? Presets[0].Filter;

    public static bool Found(AgentTestRow row, string? search)
        => string.IsNullOrWhiteSpace(search)
            || new[] { row.AgentCodename, row.TestTitle, row.AssignedByName }
                .Any(t => t?.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase) == true);

    /// <summary>The service already sorts by urgency.</summary>
    public static IReadOnlyList<AgentTestRow> Ordered(IEnumerable<AgentTestRow> rows, string order) => order switch
    {
        ByAgent => rows.OrderBy(r => r.AgentCodename, StringComparer.CurrentCultureIgnoreCase).ToList(),
        ByTest => rows.OrderBy(r => r.TestTitle, StringComparer.CurrentCultureIgnoreCase).ThenBy(r => r.AgentCodename, StringComparer.CurrentCultureIgnoreCase).ToList(),
        _ => rows.ToList(),
    };

    /// <summary>What waits, in one sentence.</summary>
    public static string Sentence(int waiting, int open, int late)
    {
        var first = waiting == 0 ? "Nichts wartet auf Punkte" : waiting == 1 ? "Eine Abgabe wartet auf Punkte" : $"{NumberWords.Start(NumberWords.Of(waiting))} Abgaben warten auf Punkte";
        var second = open == 0 ? "und kein Test ist offen" : open == 1 ? "ein Test ist noch offen" : $"{NumberWords.Of(open)} Tests sind noch offen";
        var third = late == 0 ? string.Empty
            : open == 1 ? " und überfällig"
            : late == 1 ? ", einer davon ist überfällig" : $", {NumberWords.Of(late)} davon sind überfällig";
        return open == 0 ? $"{first} {second}." : $"{first}, {second}{third}.";
    }

    /// <summary>How many hand-ins wait for the viewer's own points.</summary>
    public static string Desk(int waiting)
        => waiting == 1 ? "Eine Abgabe wartet auf deine Punkte." : $"{NumberWords.Start(NumberWords.Of(waiting))} Abgaben warten auf deine Punkte.";

    /// <summary>Hand-ins as short lines that lead to their correction.</summary>
    public static IReadOnlyList<EntryView> DeskLines(IReadOnlyList<AgentTestRow> rows)
        => rows.Select(r => new EntryView(r.AgentCodename, RecordEntries.Date(r.CompletedAt!.Value), r.TestTitle,
                $"Abgegeben am {MonthWords.Moment(r.CompletedAt!.Value)}{(r.TimedOut ? ", als die Zeit abgelaufen war" : string.Empty)}.",
                TestPages.Grade(r.AssignmentId), Scene: Scenes.Scenes.Figure("umschlag")))
            .ToList();

    public static RowView View(AgentTestRow row, string order, DateTime nowUtc)
    {
        var late = row.IsOverdue(nowUtc);
        var status = row.State switch
        {
            AgentTestState.Korrigiert => TestWords.Outcome(row)!,
            AgentTestState.ZuKorrigieren => $"{ListWording.Day(row.CompletedAt!.Value, nowUtc)} abgegeben",
            _ => TestWords.When(row, nowUtc),
        };
        return new RowView(row.AssignmentId, TestPages.Grade(row.AssignmentId), row.AgentCodename,
            order == ByTest ? null : row.TestTitle, NumberWords.Start(TestWords.Assigned(row)), null, status, late,
            order == ByTest ? row.TestTitle : null, OwnTests.Picture(row),
            new PreviewView($"{row.AgentCodename}, {row.TestTitle}", row.TimedOut ? "Die Bearbeitungszeit war abgelaufen." : null,
            [
                ("Fällig", row.DueAt is { } due ? RecordEntries.Date(due) : string.Empty),
                ("Zeit", row.TimeLimitMinutes is { } minutes ? TestWords.Minutes(minutes) : string.Empty),
                ("Punkte", row.State == AgentTestState.Korrigiert && row.MaxPoints is { } most ? $"{row.Points} von {most}" : string.Empty),
            ]) { Agents = NamedAgent.Of(row.AgentId, row.AgentCodename) })
        {
            Short = string.Empty,
        };
    }
}
