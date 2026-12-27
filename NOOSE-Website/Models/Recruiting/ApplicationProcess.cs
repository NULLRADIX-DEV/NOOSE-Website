using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Recruiting;

/// <summary>Rows, facts and pictures of the process pages of the applications.</summary>
public static class ApplicationProcess
{
    public const string CorrectionRoute = "/bewerbungen/korrektur";

    /// <summary>A figure in the colour the page gives it.</summary>
    public static Scene Tinted(Scene scene, string colour)
    {
        var data = scene.Data is null
            ? new Dictionary<string, object?>(StringComparer.Ordinal)
            : new Dictionary<string, object?>(scene.Data, StringComparer.Ordinal);
        data["color"] = colour;
        return scene with { Data = data };
    }

    public static Scene Bans => Tinted(Scenes.Scenes.Figure("schloss"), "clay");

    public static Scene Templates => Tinted(Scenes.Scenes.Figure("schrift"), "sky");

    public static Scene Requirements => Tinted(Scenes.Scenes.Figure("haken"), "sage");

    public static Scene Automation => Tinted(Scenes.Scenes.Figure("zahnrad"), "ocher");

    public static Scene Question => Tinted(Scenes.Scenes.Figure("frage"), "lilac");

    /// <summary>The ring of the test catalogue, then one line per test.</summary>
    public static Scene Test(int index) => index <= 0
        ? Tinted(Scenes.Scenes.Ring(70, [70], -1, "75"), "lilac")
        : Tinted(Scenes.Scenes.Lines(5, index), "lilac");

    /// <summary>One corner per category.</summary>
    public static Scene Categories(IReadOnlyList<string> names, int current)
    {
        int[] sample = [4, 3, 5, 4, 3];
        var corners = names.Select((n, i) => (n, sample[i % sample.Length])).ToList();
        return Tinted(Scenes.Scenes.Ratings(corners, current), "lilac");
    }

    /// <summary>How far the correction of one submission is.</summary>
    public static Scene Correction(int graded, int total, bool closed)
    {
        if (closed)
        {
            return Tinted(Scenes.Scenes.Figure("haken"), "sage");
        }
        var percent = total == 0 ? 100 : (int)Math.Round(100.0 * graded / total);
        return Tinted(Scenes.Scenes.Ring(Math.Max(2, percent), [100], -1, $"{graded}/{total}"), "clay");
    }

    public static EntryView Ban(BewerbungssperreInfo ban)
        => new(string.IsNullOrWhiteSpace(ban.ApplicantName) ? "Ohne Namen" : ban.ApplicantName,
            ban.IsBlacklist ? "Blacklist" : $"Bis {ban.BannedUntil?.ToLocalTime():dd.MM.yyyy}",
            $"Erstellt von {(string.IsNullOrWhiteSpace(ban.CreatedByName) ? "unbekannt" : ban.CreatedByName)}",
            ban.Reason,
            string.IsNullOrWhiteSpace(ban.BewerbungId) ? null : $"/bewerbungen/{ban.BewerbungId}",
            ban.IsBlacklist, Bans);

    public static EntryView Template(DocumentTemplate template)
        => new(template.Name, template.IsActive ? "Aktiv" : "Inaktiv", template.Description,
            RecordEntries.Plain(template.ContentHtml, 200), $"/bewerbungs-vorlagen/{template.Id}/bearbeiten",
            Scene: Templates);

    public static EntryView CatalogTest(TestCatalogRow row, int index)
    {
        var test = row.Test;
        var questions = row.DrawCount is { } drawn
            ? $"{drawn} zufällig aus {row.QuestionCount}"
            : Count(row.QuestionCount, "Frage", "Fragen");
        var time = test.TimeLimitMinutes is { } minutes ? $"{minutes} Minuten" : "Ohne Zeitlimit";
        var pass = test.PassPercent is { } percent ? $"bestanden ab {percent} %" : "ohne Bestehensgrenze";
        var more = string.Join(" ", new[]
        {
            test.IsActive ? null : "Inaktiv.",
            $"Verwendung: {TestUsageDisplay.Name(test.Usage)}.",
            $"{Count(row.MaxPoints, "Punkt", "Punkte")}.",
            test.Description,
        }.Where(x => !string.IsNullOrWhiteSpace(x)));
        return new EntryView(test.Title, questions, $"{time}, {pass}", more, $"/bewerbungs-tests/{test.Id}",
            Scene: Test(index));
    }

    public static EntryView Requirement(CareerRequirement requirement)
        => new(string.IsNullOrWhiteSpace(requirement.Text) ? "(noch ohne Text)" : requirement.Text,
            Sub: requirement.Alternatives.Count == 0 ? "Pflicht" : $"Oder: {string.Join(", oder ", requirement.Alternatives)}",
            Scene: Requirements);

    /// <summary>The kind of a question in words.</summary>
    public static string KindWord(TestQuestionType type, bool allowMultiple) => type switch
    {
        TestQuestionType.MultipleChoice => allowMultiple ? "Mehrere Antworten" : "Eine Antwort",
        TestQuestionType.YesNo => "Ja oder Nein",
        _ => "Freitext",
    };

    /// <summary>One question of the pool, the answer key included.</summary>
    public static EntryView PoolQuestion(TestQuestionEdit edit, int number)
    {
        var q = edit.Question;
        var problem = TestQuestionChecks.Problem(edit);
        var sub = string.Join(", ", new[]
        {
            $"Nr. {number}",
            KindWord(q.Type, q.AllowMultiple),
            string.IsNullOrWhiteSpace(q.Category) ? null : $"Kategorie {q.Category.Trim()}",
            string.IsNullOrWhiteSpace(q.Section) ? null : q.Section.Trim(),
            q.Required ? null : "freiwillig",
            q.Type == TestQuestionType.MultipleChoice && q.AllowMultiple && q.PartialCredit ? "Teilpunkte" : null,
            q.Type == TestQuestionType.MultipleChoice && q.KeepOptionOrder ? "feste Reihenfolge" : null,
        }.Where(x => x is not null));
        var more = string.Join(" ", new[] { Solution(edit), problem }.Where(x => !string.IsNullOrWhiteSpace(x)));
        var points = Count(q.Points, "Punkt", "Punkte");
        return new EntryView(string.IsNullOrWhiteSpace(q.Prompt) ? "(ohne Fragetext)" : q.Prompt,
            problem is null ? points : $"{points}, unvollständig", sub, more, Urgent: problem is not null, Scene: Question);
    }

    private static string Solution(TestQuestionEdit edit)
    {
        var q = edit.Question;
        switch (q.Type)
        {
            case TestQuestionType.MultipleChoice:
                var right = edit.Options.Where(o => o.IsCorrect).Select(o => o.Label).ToList();
                var wrong = edit.Options.Where(o => !o.IsCorrect).Select(o => o.Label).ToList();
                return string.Join(" ", new[]
                {
                    right.Count == 0 ? null : $"Richtig: {string.Join(", ", right)}.",
                    wrong.Count == 0 ? null : $"Falsch: {string.Join(", ", wrong)}.",
                }.Where(x => x is not null));
            case TestQuestionType.YesNo:
                return q.CorrectYesNo is { } yes ? $"Richtig: {(yes ? "Ja" : "Nein")}." : string.Empty;
            default:
                var words = TestGrading.SplitKeywords(q.Keywords);
                if (words.Count == 0)
                {
                    return "Wird von Hand bewertet.";
                }
                var least = q.MinKeywordHits is { } hits ? $" (mind. {hits})" : string.Empty;
                return $"Schlagwörter{least}: {string.Join(", ", words)}.";
        }
    }

    /// <summary>A handed-in test in the queue; nothing of it names the applicant.</summary>
    public static EntryView Submission(BlindSubmission submission)
    {
        var notes = string.Join(", ", new[]
        {
            submission.TimedOut ? "Zeit abgelaufen" : null,
            submission.AttemptCount > 1 ? $"{submission.AttemptCount}. Versuch" : null,
        }.Where(x => x is not null));
        return new EntryView(BlindGrading.Label(submission.Code), $"{submission.CompletedAt.ToLocalTime():dd.MM.yyyy}",
            submission.TestTitle, notes, $"{CorrectionRoute}/{submission.AssignmentId}", Scene: Correction(0, 1, false));
    }

    /// <summary>"1 Punkt" or "3 Punkte".</summary>
    public static string Count(int number, string one, string many) => $"{number} {(number == 1 ? one : many)}";
}
