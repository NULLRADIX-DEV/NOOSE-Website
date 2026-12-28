using System.Globalization;
using NOOSE_Website.Models.Analysis;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Tests;

/// <summary>What the clock of a running attempt shows and what became of the draft.</summary>
/// <param name="Left">Time left; null without a limit.</param>
/// <param name="Spoken">Read out at a few marks, empty between them.</param>
/// <param name="Saved">What happened to the draft, empty before the first save.</param>
public sealed record TestClockView(TimeSpan? Left, string Spoken, string Saved, bool Failed);

/// <summary>How much the clock stands out.</summary>
public enum TestClockTone
{
    Calm,
    Soon,
    Last,
}

/// <summary>The sentences of the internal tests.</summary>
public static class TestWords
{
    /// <summary>Whole minutes until the last ones, seconds from there.</summary>
    public static string Clock(TimeSpan? left)
    {
        if (left is not { } time)
        {
            return "Ohne Zeitlimit";
        }
        if (time <= TimeSpan.Zero)
        {
            return "Zeit abgelaufen";
        }
        if (Tone(left) != TestClockTone.Calm)
        {
            return $"Noch {TestAttemptLogic.Clock(time)}";
        }
        return $"Noch {(int)Math.Ceiling(time.TotalMinutes)} Minuten";
    }

    /// <summary>Calm until the last five minutes, loud in the last one.</summary>
    public static TestClockTone Tone(TimeSpan? left)
        => left is not { } time || time > TimeSpan.FromMinutes(5) ? TestClockTone.Calm
            : time > TimeSpan.FromMinutes(1) ? TestClockTone.Soon
            : TestClockTone.Last;

    /// <summary>"30 Minuten Zeit" or "ohne Zeitlimit".</summary>
    public static string Limit(int? minutes) => minutes is { } m ? $"{Minutes(m)} Zeit" : "ohne Zeitlimit";

    public static string Minutes(int minutes) => minutes == 1 ? "eine Minute" : $"{minutes} Minuten";

    /// <summary>"Frage 3" or "Frage 3, 7 und 9"; places are counted from zero.</summary>
    public static string Places(IReadOnlyList<int> places)
        => $"Frage {NumberWords.Join(places.Select(p => (p + 1).ToString(CultureInfo.InvariantCulture)).ToList())}";

    /// <summary>What is left before the test can be handed in.</summary>
    public static string Closing(TestPaper paper)
    {
        var open = paper.OpenRequired.Count;
        if (open > 0)
        {
            return $"{NumberWords.Start(NumberWords.Count(open, "eine Pflichtfrage", "Pflichtfragen"))} {(open == 1 ? "ist" : "sind")} noch offen.";
        }
        var blank = paper.Count - paper.Answered;
        return blank switch
        {
            0 => paper.Count == 1 ? "Die Frage ist beantwortet." : $"Alle {NumberWords.Of(paper.Count)} Fragen sind beantwortet.",
            1 => "Alles Nötige ist beantwortet, eine freiwillige Frage ist offen.",
            _ => $"Alles Nötige ist beantwortet, {NumberWords.Of(blank)} freiwillige Fragen sind offen.",
        };
    }

    /// <summary>Why the test cannot be handed in yet; null when it can.</summary>
    public static string? Missing(TestPaper paper)
        => paper.OpenRequired is { Count: > 0 } open ? $"Beantworte zuerst {Places(open)}." : null;

    /// <summary>The verdict as a heading.</summary>
    public static string Verdict(bool? passed) => passed switch { true => "Bestanden", false => "Nicht bestanden", _ => "Dein Ergebnis" };

    public static string Result(AgentTestResult result)
        => $"{result.Percent} %, {result.Points} von {OfPoints(result.MaxPoints)}{(result.PassPercent is { } limit ? $", nötig waren {limit} %" : string.Empty)}.";

    /// <summary>The result of a list row in a few words; null while it waits for its points.</summary>
    public static string? Outcome(AgentTestRow row)
        => row.State != AgentTestState.Korrigiert ? null
            : string.Join(", ", new[]
            {
                row.Percent is { } percent ? $"{percent} %" : null,
                row.Passed switch { true => "bestanden", false => "nicht bestanden", _ => null },
            }.Where(x => x is not null)) is { Length: > 0 } words ? words : "Korrigiert";

    /// <summary>Where an unfinished assignment stands in time.</summary>
    public static string When(AgentTestRow row, DateTime nowUtc)
    {
        if (row.HasClock)
        {
            return row.DeadlineAt <= nowUtc ? "Zeit abgelaufen" : $"Läuft, noch bis {Time(row.DeadlineAt!.Value)}";
        }
        if (row.IsOverdue(nowUtc))
        {
            return $"Überfällig {ListWording.Since(row.DueAt!.Value, nowUtc)}";
        }
        var due = row.DueAt is { } day ? $"fällig {ListWording.Until(day, nowUtc)}" : "ohne Frist";
        return row.State == AgentTestState.Laeuft ? $"Begonnen, {due}" : NumberWords.Start(due);
    }

    public static string Time(DateTime utc) => MonthWords.Local(utc).ToString("HH:mm", CultureInfo.InvariantCulture);

    /// <summary>"zugewiesen am 03.12.2026 von Luchs", without a name where there is none.</summary>
    public static string Assigned(AgentTestRow row)
        => $"zugewiesen am {MonthWords.Local(row.AssignedAt).ToString("dd.MM.yyyy", CultureInfo.InvariantCulture)}{(string.IsNullOrWhiteSpace(row.AssignedByName) ? string.Empty : $" von {row.AssignedByName}")}";

    /// <summary>What one attempt can bring: "75", or "60 bis 90, je nach Ziehung".</summary>
    public static string Attainable(int least, int most) => least == most ? $"{most}" : $"{least} bis {most}, je nach Ziehung";

    private static string OfPoints(int points) => points == 1 ? "einem Punkt" : $"{points} Punkten";
}
