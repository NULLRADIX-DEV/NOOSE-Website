using NOOSE_Website.Models.Analysis;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Tests;

/// <summary>An agent's own tests: the next one, the other open ones and what was handed in.</summary>
public sealed record OwnTests(AgentTestRow? Next, IReadOnlyList<AgentTestRow> Others, IReadOnlyList<AgentTestRow> Done)
{
    /// <summary>Lines one step of a list shows.</summary>
    public const int Step = 5;

    public static OwnTests Empty { get; } = new(null, [], []);

    /// <summary>A running clock goes first, then the nearest day; the newest hand-in leads the finished ones.</summary>
    public static OwnTests Of(IReadOnlyList<AgentTestRow> rows)
    {
        var open = rows.Where(r => r.CompletedAt is null)
            .OrderByDescending(r => r.HasClock)
            .ThenBy(r => r.DueAt ?? DateTime.MaxValue)
            .ThenBy(r => r.AssignedAt)
            .ToList();
        return new OwnTests(open.FirstOrDefault(), open.Skip(1).ToList(),
            rows.Where(r => r.CompletedAt is not null).OrderByDescending(r => r.CompletedAt).ToList());
    }

    public string Sentence(DateTime nowUtc)
    {
        if (Next is null)
        {
            var waiting = Done.Count(r => r.State == AgentTestState.ZuKorrigieren);
            return Done.Count == 0 ? "Dir wurde noch kein Test zugewiesen."
                : waiting == 0 ? "Nichts ist offen."
                : waiting == 1 ? "Nichts ist offen, ein Ergebnis steht noch aus."
                : $"Nichts ist offen, {NumberWords.Of(waiting)} Ergebnisse stehen noch aus.";
        }
        if (Next.HasClock)
        {
            return Others.Count switch
            {
                0 => "Ein Test läuft, die Uhr zählt.",
                1 => "Ein Test läuft, die Uhr zählt. Ein weiterer wartet.",
                _ => $"Ein Test läuft, die Uhr zählt. {NumberWords.Start(NumberWords.Of(Others.Count))} weitere warten.",
            };
        }
        var open = Others.Count + 1;
        var late = Others.Prepend(Next).Count(r => r.IsOverdue(nowUtc));
        return (open, late) switch
        {
            (1, 0) => "Ein Test ist offen.",
            (1, _) => "Ein Test ist überfällig.",
            (_, 0) => $"{NumberWords.Start(NumberWords.Of(open))} Tests sind offen, keiner ist überfällig.",
            (_, 1) => $"{NumberWords.Start(NumberWords.Of(open))} Tests sind offen, einer davon ist überfällig.",
            _ => $"{NumberWords.Start(NumberWords.Of(open))} Tests sind offen, {NumberWords.Of(late)} davon sind überfällig.",
        };
    }

    /// <summary>The verb of the one button.</summary>
    public static string Verb(AgentTestRow row) => row.State == AgentTestState.Offen ? "Beginnen" : "Weitermachen";

    /// <summary>What to know before starting, in one line.</summary>
    public static string About(AgentTestRow row) => $"{NumberWords.Start(TestWords.Limit(row.TimeLimitMinutes))}, {TestWords.Assigned(row)}";

    /// <summary>The day it is due on the stage, else a pen.</summary>
    public static Scene Picture(AgentTestRow row)
        => row.Percent is { } percent && row.State == AgentTestState.Korrigiert ? Scenes.Scenes.Ring(percent, [percent], -1, $"{percent} %")
            : row.CompletedAt is null && row.DueAt is { } due ? DutyScenes.Day(MonthWords.Local(due), false, "Fällig")
            : Scenes.Scenes.Figure(row.CompletedAt is null ? "stift" : "umschlag");

    public static IReadOnlyList<EntryView> OpenLines(IReadOnlyList<AgentTestRow> rows, DateTime nowUtc)
        => rows.Select(r => new EntryView(r.TestTitle, Mark(r, nowUtc), r.TimeLimitMinutes is { } minutes ? TestWords.Minutes(minutes) : null,
                $"{TestWords.When(r, nowUtc)}, {TestWords.Assigned(r)}.", TestPages.Take(r.AssignmentId), r.IsOverdue(nowUtc), Picture(r)))
            .ToList();

    public static IReadOnlyList<EntryView> DoneLines(IReadOnlyList<AgentTestRow> rows)
        => rows.Select(r => new EntryView(r.TestTitle, RecordEntries.Date(r.CompletedAt!.Value), TestWords.Outcome(r) ?? "Wird korrigiert",
                Told(r), TestPages.Take(r.AssignmentId), Scene: Picture(r)))
            .ToList();

    private static string Mark(AgentTestRow row, DateTime nowUtc)
        => row.IsOverdue(nowUtc) ? "Überfällig"
            : row.State == AgentTestState.Laeuft ? "Begonnen"
            : row.DueAt is not { } due ? "Offen"
            : MeetingTime.Day(due) == MeetingTime.Day(nowUtc) ? "Heute"
            : RecordEntries.Date(due);

    private static string Told(AgentTestRow row)
    {
        var words = $"Abgegeben am {MonthWords.Moment(row.CompletedAt!.Value)}";
        if (row.TimedOut)
        {
            words += ", als die Zeit abgelaufen war";
        }
        return row is { State: AgentTestState.Korrigiert, Points: { } points, MaxPoints: { } most }
            ? $"{words}. {points} von {most} Punkten."
            : $"{words}. Du bekommst eine Nachricht, sobald das Ergebnis da ist.";
    }
}
