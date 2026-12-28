using System.Globalization;
using NOOSE_Website.Data.Entities.Recruiting;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Models.Recruiting;

/// <summary>How far a step of the course is.</summary>
public enum CourseState
{
    Ahead,
    Now,
    Done,
}

/// <summary>One step of the course with the word that says what came of it.</summary>
public sealed record CourseStep(string Name, string? Word, CourseState State);

/// <summary>Where an application stands: every step once, with its result.</summary>
public static class ApplicationCourse
{
    public static IReadOnlyList<CourseStep> For(Bewerbung b, IReadOnlyList<BewerbungTestAssignment> attempts, DateTime now)
    {
        var ended = BewerbungStatusDisplay.IsTerminal(b.Status);
        var at = ApplicationSteps.Index(b.Status);
        // a rejected one keeps only what really happened
        CourseState State(int step, bool happened) => ended
            ? b.Status == BewerbungStatus.Angenommen || happened ? CourseState.Done : CourseState.Ahead
            : step < at ? CourseState.Done : step == at ? CourseState.Now : CourseState.Ahead;

        var check = State(1, b.SecurityCheckPassed is not null);
        var steps = new List<CourseStep>
        {
            new("Eingang", Day(b.SubmittedAt), State(0, true)),
            new("Sicherheit", b.SecurityCheckPassed switch
            {
                true => "bestanden",
                false => "nicht bestanden",
                null => check switch { CourseState.Now => "läuft", CourseState.Done => "ohne Ergebnis", _ => null },
            }, check),
        };
        if (b.Kind == BewerbungKind.Schriftlich)
        {
            var test = State(2, attempts.Count > 0);
            steps.Add(new("Test", TestWord(attempts, test, now), test));
        }
        var talk = State(3, false);
        steps.Add(new("Gespräch", talk == CourseState.Now ? "steht an" : null, talk));
        steps.Add(ended
            ? new(BewerbungStatusDisplay.Name(b.Status), b.DecidedAt is { } decided ? Day(decided) : null, CourseState.Now)
            : new("Entscheidung", null, CourseState.Ahead));
        return steps;
    }

    private static string? TestWord(IReadOnlyList<BewerbungTestAssignment> attempts, CourseState state, DateTime now)
    {
        if (attempts.Count == 0)
        {
            return state switch { CourseState.Now => "zuweisen", CourseState.Done => "ohne Test", _ => null };
        }
        return ApplicationOverview.TestStage(attempts.OrderBy(a => a.CreatedAt).Last(), now) switch
        {
            ApplicationTestStage.Passed => "bestanden",
            ApplicationTestStage.Failed => "nicht bestanden",
            ApplicationTestStage.Graded => "bewertet",
            ApplicationTestStage.ToGrade => "zu korrigieren",
            ApplicationTestStage.Expired => "abgelaufen",
            ApplicationTestStage.Running => "läuft",
            _ => "zugewiesen",
        };
    }

    private static string Day(DateTime utc)
        => DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime().ToString("dd.MM.", CultureInfo.InvariantCulture);
}
