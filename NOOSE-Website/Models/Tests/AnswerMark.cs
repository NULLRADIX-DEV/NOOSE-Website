using NOOSE_Website.Models.Analysis;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Recruiting;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Tests;

/// <summary>One possible answer with what is right and what was ticked; only for who may see the key.</summary>
/// <param name="Right">Null where the question has no key.</param>
/// <param name="Ticked">Null where nobody answered yet, as in the test editor.</param>
public sealed record AnswerMark(string Label, bool? Right, bool? Ticked = null)
{
    /// <summary>Ticked although it is wrong.</summary>
    public bool Slip => Ticked is true && Right is false;
}

/// <summary>The marks of a question and what they say together.</summary>
public static class AnswerMarks
{
    private const string Yes = "Ja";
    private const string No = "Nein";

    /// <summary>The answers of a handed-in question; none for a text.</summary>
    public static IReadOnlyList<AnswerMark> Of(TestEvaluationItem item) => item switch
    {
        { Type: TestQuestionType.MultipleChoice, Options: { Count: > 0 } options } => Choice(options, options.Any(o => o.IsCorrect)),
        { Type: TestQuestionType.YesNo } => new[] { Yes, No }
            .Select(w => new AnswerMark(w, item.CorrectAnswer is null ? null : Same(item.CorrectAnswer, w), Same(item.AnswerText, w)))
            .ToList(),
        _ => [],
    };

    /// <summary>The answers of a question in the editor; none for a text.</summary>
    public static IReadOnlyList<AnswerMark> Of(TestQuestionEdit edit) => edit.Question.Type switch
    {
        TestQuestionType.MultipleChoice => edit.Options.Select(o => new AnswerMark(o.Label, o.IsCorrect)).ToList(),
        TestQuestionType.YesNo => new[] { Yes, No }
            .Select(w => new AnswerMark(w, edit.Question.CorrectYesNo is { } yes ? yes == (w == Yes) : null))
            .ToList(),
        _ => [],
    };

    /// <summary>Whether ticks and key match, in one sentence; null without a key.</summary>
    public static string? Verdict(IReadOnlyList<AnswerMark> marks)
    {
        var right = marks.Count(m => m.Right is true);
        if (right == 0)
        {
            return null;
        }
        var hits = marks.Count(m => m is { Right: true, Ticked: true });
        var slips = marks.Count(m => m.Slip);
        if (hits == 0 && slips == 0)
        {
            return "Nichts angekreuzt.";
        }
        if (hits == right && slips == 0)
        {
            return "Richtig beantwortet.";
        }
        if (hits == 0)
        {
            return "Falsch beantwortet.";
        }
        var found = hits == right ? "Alle richtigen angekreuzt" : $"{NumberWords.Part(hits, right, "richtigen angekreuzt")}";
        return slips switch
        {
            0 => $"{found}.",
            1 => $"{found}, dazu eine falsche.",
            _ => $"{found}, dazu {NumberWords.Of(slips)} falsche.",
        };
    }

    private static List<AnswerMark> Choice(IReadOnlyList<TestEvaluationOption> options, bool keyed)
        => options.Select(o => new AnswerMark(o.Label, keyed ? o.IsCorrect : null, o.Ticked)).ToList();

    private static bool Same(string? text, string word) => string.Equals(text?.Trim(), word, StringComparison.OrdinalIgnoreCase);
}
