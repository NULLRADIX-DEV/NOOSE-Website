using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Recruiting;

namespace NOOSE_Website.Services;

/// <summary>What the test editor warns about before a question is used.</summary>
public static class TestQuestionChecks
{
    /// <summary>The one problem to show on the card, or null.</summary>
    public static string? Problem(TestQuestionEdit question)
    {
        var q = question.Question;
        if (string.IsNullOrWhiteSpace(q.Prompt))
        {
            return "Kein Fragetext.";
        }
        return q.Type switch
        {
            TestQuestionType.MultipleChoice when question.Options.Count < 2
                => "Weniger als zwei Antworten.",
            TestQuestionType.MultipleChoice when !question.Options.Any(o => o.IsCorrect)
                => "Keine richtige Antwort markiert: muss von Hand korrigiert werden und kommt in keiner Zufallsauswahl dran.",
            TestQuestionType.YesNo when q.CorrectYesNo is null
                => "Keine Lösung gewählt: muss von Hand korrigiert werden und kommt in keiner Zufallsauswahl dran.",
            _ => null,
        };
    }

    /// <summary>Same test as the draw: a choice needs a key.</summary>
    public static bool Drawable(TestQuestionEdit question)
        => Drawable(question.Question.Type, question.Options.Any(o => o.IsCorrect), question.Question.CorrectYesNo);

    /// <param name="keyed">An option is marked as right.</param>
    public static bool Drawable(TestQuestionType type, bool keyed, bool? correctYesNo) => type switch
    {
        TestQuestionType.MultipleChoice => keyed,
        TestQuestionType.YesNo => correctYesNo is not null,
        _ => true,
    };

    /// <summary>Draw view of the editor's questions.</summary>
    public static IReadOnlyList<DrawCandidate> Candidates(IEnumerable<TestQuestionEdit> questions)
        => questions.Select(q => new DrawCandidate(q.Question.Id, q.Question.Category, Drawable(q))).ToList();

    /// <summary>Warnings of an unsaved draft; empty when it is fine.</summary>
    public static IReadOnlyList<string> DraftWarnings(TestQuestionInput input)
    {
        var warnings = new List<string>();
        if (input.Type == TestQuestionType.MultipleChoice)
        {
            var filled = input.Options.Where(o => !string.IsNullOrWhiteSpace(o.Label)).ToList();
            var correct = filled.Count(o => o.IsCorrect);
            if (correct == 0)
            {
                warnings.Add("Keine Antwort ist als richtig markiert. Die Frage muss dann von Hand korrigiert werden.");
            }
            else if (correct > 1 && !input.AllowMultiple)
            {
                warnings.Add("Mehrere Antworten sind richtig, aber nur eine darf angekreuzt werden. Jede davon zählt dann als richtig.");
            }
        }
        else if (input.Type == TestQuestionType.YesNo && input.CorrectYesNo is null)
        {
            warnings.Add("Ohne Lösung muss die Frage von Hand korrigiert werden.");
        }
        else if (input.Type == TestQuestionType.FreeText && string.IsNullOrWhiteSpace(input.Keywords))
        {
            warnings.Add("Ohne Schlagwörter wird die Antwort von Hand bewertet.");
        }
        return warnings;
    }
}
