using System.Globalization;
using NOOSE_Website.Models.Abstractions;
using NOOSE_Website.Models.Analysis;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Recruiting;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Tests;

/// <summary>Order, filters and sentences of a correction; only for who may grade, it knows the key.</summary>
public static class TestGradingWords
{
    public const string Everything = "alle";
    public const string Open = "offen";

    /// <summary>The filters over the answers of one hand-in.</summary>
    public static IReadOnlyList<(string Key, string Label)> Filters { get; } =
        [(Everything, "Alle"), (Open, "Offen"), ("falsch", "Falsch"), ("teilweise", "Teilweise"), ("richtig", "Richtig")];

    /// <summary>Filter key an answer falls under.</summary>
    public static string StateOf(TestEvaluationItem item) => item switch
    {
        { IsGraded: false } => Open,
        { Points: 0 } => "neutral",
        _ when item.AwardedPoints >= item.Points => "richtig",
        _ when item.AwardedPoints > 0 => "teilweise",
        _ => "falsch",
    };

    /// <summary>That state in a word.</summary>
    public static string StateWord(TestEvaluationItem item) => StateOf(item) switch
    {
        "richtig" => "Richtig",
        "teilweise" => "Teilweise",
        "falsch" => "Falsch",
        Open => "Offen",
        _ => "Ohne Punkte",
    };

    public static int CountOf(TestEvaluation evaluation, string filter)
        => filter == Everything ? evaluation.Items.Count : evaluation.Items.Count(i => StateOf(i) == filter);

    /// <summary>Places of the answers the filter lets through.</summary>
    public static IReadOnlyList<int> Places(TestEvaluation evaluation, string filter)
        => Enumerable.Range(0, evaluation.Items.Count).Where(i => filter == Everything || StateOf(evaluation.Items[i]) == filter).ToList();

    /// <summary>The same places with those of <paramref name="kept"/>, although the filter no longer lets them through.</summary>
    /// <param name="kept">Questions the filter showed when it was picked, so none vanishes while it gets its points.</param>
    public static IReadOnlyList<int> Places(TestEvaluation evaluation, string filter, IReadOnlySet<string> kept)
        => Enumerable.Range(0, evaluation.Items.Count)
            .Where(i => filter == Everything || StateOf(evaluation.Items[i]) == filter || kept.Contains(evaluation.Items[i].QuestionId))
            .ToList();

    /// <summary>The points at the end of a question's head.</summary>
    public static string PointsWord(TestEvaluationItem item) => item switch
    {
        { Points: 0 } => "zählt nicht",
        { IsGraded: false } => $"bis {item.Points}",
        _ => $"{item.AwardedPoints} von {item.Points}",
    };

    /// <summary>What is left, in one sentence.</summary>
    public static string Left(TestEvaluation evaluation) => evaluation.OpenCount switch
    {
        0 => $"Alles ist bewertet, {evaluation.TotalPoints} von {evaluation.MaxPoints} Punkten.",
        1 => "Eine Antwort braucht noch deine Punkte.",
        var open => $"{NumberWords.Start(NumberWords.Of(open))} Antworten brauchen noch deine Punkte.",
    };

    /// <summary>Where the attempt stands.</summary>
    public static string Sentence(ITestAttempt attempt, TestEvaluation? evaluation, DateTime? dueAt, bool mayGrade, DateTime nowUtc)
    {
        if (evaluation is not null && attempt.CompletedAt is not null)
        {
            if (evaluation.GradedAt is null)
            {
                return mayGrade ? Left(evaluation)
                    : evaluation.OpenCount == 0 ? "Alles ist bewertet, die Korrektur ist noch nicht abgeschlossen."
                    : "Abgegeben, die Korrektur läuft.";
            }
            return evaluation.Passed switch
            {
                true => $"Bestanden mit {evaluation.Percent} %.",
                false => $"Nicht bestanden, {evaluation.Percent} %.",
                _ => $"Korrigiert, {evaluation.Percent} %.",
            };
        }
        if (attempt.CompletedAt is not null)
        {
            return "Abgegeben, die Auswertung fehlt noch.";
        }
        if (attempt.StartedAt is not { } started)
        {
            return dueAt is { } due ? $"Zugewiesen, noch nicht begonnen, fällig {ListWording.Until(due, nowUtc)}." : "Zugewiesen, noch nicht begonnen.";
        }
        if (TestDeadline.IsExpired(attempt.DeadlineAt, nowUtc))
        {
            return "Die Zeit ist abgelaufen, die Abgabe wird gerade abgeschlossen.";
        }
        var left = TestAttemptLogic.RemainingMinutes(attempt.DeadlineAt, nowUtc) is { } minutes
            ? $"noch etwa {TestWords.Minutes(minutes)}"
            : "ohne Zeitlimit";
        return $"Läuft seit {MonthWords.Moment(started)}, {left}.";
    }

    /// <summary>What to know about a hand-in, as a word and its value; an attempt from before the clock existed has no duration.</summary>
    public static IReadOnlyList<(string Label, string Value)> Notes(TestEvaluation evaluation, ITestAttempt attempt)
        => new (string Label, string? Value)[]
            {
                ("Abgegeben", attempt.CompletedAt is { } handedIn ? MonthWords.Moment(handedIn) : null),
                ("Bestanden ab", evaluation.PassPercent is { } pass ? $"{pass}\u00a0%" : null),
                ("Dauer", Duration(attempt)),
                ("Versuch", attempt.AttemptCount > 1 ? attempt.AttemptCount.ToString(CultureInfo.InvariantCulture) : null),
            }
            .Where(n => n.Value is not null)
            .Select(n => (n.Label, n.Value!))
            .ToList();

    /// <summary>How much of a hand-in has its points, in percent.</summary>
    public static int Graded(TestEvaluation evaluation)
        => evaluation.Items.Count == 0 ? 100 : (int)Math.Round(100.0 * (evaluation.Items.Count - evaluation.OpenCount) / evaluation.Items.Count);

    // once time was granted the span also covers the hours the attempt sat expired, so nothing to compare with
    private static string? Duration(ITestAttempt attempt)
        => TestDeadline.UsedMinutes(attempt.StartedAt, attempt.CompletedAt) is not { } used ? null
            : attempt.ExtraMinutes == 0 && TestDeadline.AllowedMinutes(attempt) is { } allowed ? $"{used} von {allowed} Min"
            : $"{used} Min";
}
