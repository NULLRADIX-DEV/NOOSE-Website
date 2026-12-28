using NOOSE_Website.Models.Recruiting;
using NOOSE_Website.Models.Tests;

namespace NOOSE_Website.Models.Scenes;

/// <summary>Pictures of a correction; they know every verdict, so only for who may grade.</summary>
public static class GradeScenes
{
    /// <summary>One arc per question around the reached sum: full, half, hollow or waiting for points.</summary>
    /// <param name="current">Place of the open question, -1 for none.</param>
    public static Scene Sheet(TestEvaluation evaluation, int current = -1)
        => new("statistik", new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["bild"] = "testbogen",
            // a letter each, so a long test stays short
            ["stand"] = string.Concat(evaluation.Items.Select(Sign)),
            ["current"] = current,
            ["wert"] = $"{evaluation.TotalPoints} von {evaluation.MaxPoints}",
            ["text"] = evaluation.GradedAt is null && evaluation.OpenCount > 0 ? "Punkten bis jetzt" : $"Punkten, {evaluation.Percent}\u00a0%",
        });

    private static char Sign(TestEvaluationItem item) => TestGradingWords.StateOf(item) switch
    {
        "richtig" => 'r',
        "teilweise" => 't',
        "falsch" => 'f',
        TestGradingWords.Open => 'o',
        _ => 'n',
    };
}
