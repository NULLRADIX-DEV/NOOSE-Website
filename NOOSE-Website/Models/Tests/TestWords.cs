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

    /// <summary>What is still open, beside the hand-in.</summary>
    public static string Closing(TestPaper paper)
    {
        var open = paper.OpenRequired.Count;
        if (open > 0)
        {
            return $"{NumberWords.Start(NumberWords.Count(open, "eine Pflichtfrage", "Pflichtfragen"))} {(open == 1 ? "ist" : "sind")} noch offen.";
        }
        return paper.Count - paper.Answered == 0 ? "Alle Fragen sind beantwortet." : "Alle Pflichtfragen sind beantwortet.";
    }

    /// <summary>Why the test cannot be handed in yet; null when it can.</summary>
    public static string? Missing(TestPaper paper)
        => paper.OpenRequired is { Count: > 0 } open ? $"Beantworte zuerst {Places(open)}." : null;

    public static string Day(DateTime utc) => MonthWords.Local(utc).ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);

    public static string Time(DateTime utc) => MonthWords.Local(utc).ToString("HH:mm", CultureInfo.InvariantCulture);

    /// <summary>"zugewiesen am 03.12.2026 von Luchs", without a name where there is none.</summary>
    public static string Assigned(AgentTestRow row)
        => $"zugewiesen am {Day(row.AssignedAt)}{(string.IsNullOrWhiteSpace(row.AssignedByName) ? string.Empty : $" von {row.AssignedByName}")}";

    /// <summary>What one attempt can bring: "75", or "60 bis 90, je nach Ziehung".</summary>
    public static string Attainable(int least, int most) => least == most ? $"{most}" : $"{least} bis {most}, je nach Ziehung";
}
