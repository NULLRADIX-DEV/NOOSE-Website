using System.Globalization;
using NOOSE_Website.Models.Tests;

namespace NOOSE_Website.Models.Scenes;

/// <summary>Pictures of the tests and of the radio plan: the way through the questions and the dial.</summary>
public static class ExamScenes
{
    /// <summary>Marks the dial draws besides the pointed one.</summary>
    public const int MarkLimit = 60;

    private static Scene Drawing(string name, params (string Key, object? Value)[] values)
    {
        var data = new Dictionary<string, object?>(StringComparer.Ordinal) { ["bild"] = name };
        foreach (var (key, value) in values)
        {
            data[key] = value;
        }
        return new Scene("statistik", data);
    }

    /// <summary>One knot per question; it says only what the taker did, never what a question is or is worth.</summary>
    public static Scene Way(TestPaper paper)
        => Drawing("fragenweg", ("stand", Enumerable.Range(0, paper.Count).Select(i => (paper.IsAnswered(i) ? 1 : 0) + (paper.IsMarked(i) ? 2 : 0)).ToArray()),
            ("current", paper.Closing ? -1 : paper.At), ("fertig", paper.Answered), ("ruhe", true));

    /// <summary>The way before a test began: nothing on it yet.</summary>
    public static Scene Gate(int? minutes)
        => minutes is { } limit ? Drawing("sanduhr", ("minuten", limit)) : Scenes.Figure("stift");

    /// <summary>One knot per answer of a hand-in, the ones with points full.</summary>
    public static Scene Graded(IReadOnlyList<bool> done, int current)
        => Drawing("fragenweg", ("stand", done.Select(d => d ? 1 : 0).ToArray()), ("current", current), ("fertig", done.Count(d => d)), ("wort", "bewertet"));

    /// <summary>The dial with a mark per frequency, turned to one of them.</summary>
    /// <param name="marks">Places of all frequencies from 0 to 1000, null where a text is no number.</param>
    public static Scene Dial(IReadOnlyList<int?> marks, int? at, string frequency, string label)
        => Drawing("skala", ("marken", marks.OfType<int>().Distinct().Take(MarkLimit).ToArray()), ("stelle", at ?? -1), ("wert", frequency), ("name", label));

    /// <summary>The number in a frequency written by hand, "Funk 12.4" included; null when there is none.</summary>
    public static double? Number(string? frequency)
    {
        var text = new string((frequency ?? string.Empty).Replace(',', '.').SkipWhile(c => !char.IsAsciiDigit(c))
            .TakeWhile(c => char.IsAsciiDigit(c) || c == '.').ToArray()).TrimEnd('.');
        return double.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number) ? number : null;
    }

    /// <summary>Where each number stands on the dial; equal steps, so one far away does not squeeze the others.</summary>
    public static IReadOnlyList<int?> Places(IReadOnlyList<double?> numbers)
    {
        var ordered = numbers.OfType<double>().Distinct().Order().ToList();
        return numbers.Select(n => n is not { } number ? (int?)null
                : ordered.Count == 1 ? 500
                : (int)Math.Round(1000.0 * ordered.IndexOf(number) / (ordered.Count - 1)))
            .ToList();
    }
}
