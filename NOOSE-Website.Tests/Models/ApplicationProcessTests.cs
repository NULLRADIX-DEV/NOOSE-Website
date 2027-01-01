using System.Text.Json;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Recruiting;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Recruiting;
using NOOSE_Website.Models.Tests;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Models;

/// <summary>Rows, facts and filters of the process pages.</summary>
public sealed class ApplicationProcessTests
{
    private static TestQuestionEdit Question(string prompt, TestQuestionType type = TestQuestionType.YesNo, string? category = null,
        bool? yes = true, int points = 1, params (string Label, bool Correct)[] options)
        => new(new BewerbungTestQuestion { Id = prompt, Prompt = prompt, Type = type, Category = category, CorrectYesNo = yes, Points = points },
            options.Select((o, i) => new BewerbungTestOption { Id = $"{prompt}-{i}", Label = o.Label, IsCorrect = o.Correct }).ToList());

    private static readonly TestQuestionEdit[] Pool =
    [
        Question("Funkruf", category: "Funk"),
        Question("Beschluss", TestQuestionType.MultipleChoice, "Recht", null, 2, ("Richterin", true), ("Presse", false)),
        Question("Geisel", TestQuestionType.FreeText, null, null, 4),
        Question("Offen", category: "funk", yes: null),
    ];

    [Fact]
    public void Only_active_applicant_tests_not_yet_held_can_be_assigned()
    {
        BewerbungTest[] tests =
        [
            new() { Id = "frei", Title = "Frei", IsActive = true },
            new() { Id = "vergeben", Title = "Vergeben", IsActive = true },
            new() { Id = "aus", Title = "Aus", IsActive = false },
            new() { Id = "intern", Title = "Intern", IsActive = true, Usage = TestUsage.Intern },
        ];

        var free = ApplicationProcess.Assignable(tests, [new BewerbungTestAssignment { TestId = "vergeben" }]);

        Assert.Equal("frei", Assert.Single(free).Id);
    }

    [Theory]
    [InlineData(null, "Funk")]
    [InlineData(1, "Funk, 1 Minute")]
    [InlineData(45, "Funk, 45 Minuten")]
    public void The_dropdown_names_the_time_limit(int? minutes, string expected)
        => Assert.Equal(expected, ApplicationProcess.TestOption(new BewerbungTest { Title = "Funk", TimeLimitMinutes = minutes }));

    [Fact]
    public void The_ring_of_a_test_shows_its_own_figures()
    {
        var test = new BewerbungTest { Title = "Funk", PassPercent = 80 };

        var all = ApplicationProcess.Test(new TestCatalogRow(test, 20, 25, null));
        var drawn = ApplicationProcess.Test(new TestCatalogRow(test, 20, 25, 12));

        Assert.Equal(80, all.Data!["percent"]);
        Assert.Equal("20", all.Data!["middle"]);
        Assert.Equal("12", drawn.Data!["middle"]);
        Assert.Equal("frage", ApplicationProcess.Test(null).Kind);
    }

    [Fact]
    public void A_letter_is_previewed_from_its_greeting()
    {
        var letter = new DocumentTemplate { Name = "Einladung", ContentHtml = "<p>Federal Investigation Bureau</p><p>Sehr geehrte Damen</p>" };

        Assert.StartsWith("Sehr geehrte Damen", ApplicationProcess.Template(letter).More, StringComparison.Ordinal);
    }

    [Fact]
    public void The_pool_is_narrowed_and_keeps_the_places()
    {
        static int[] Places(PoolFilter filter) => ApplicationProcess.FilterPool(Pool, filter).Select(x => x.Number).ToArray();

        Assert.Equal([1, 2, 3, 4], Places(new PoolFilter()));
        Assert.Equal([2], Places(new PoolFilter(Kind: TestQuestionType.MultipleChoice)));
        Assert.Equal([1, 4], Places(new PoolFilter(Category: "Funk")));
        Assert.Equal([3], Places(new PoolFilter(Category: "")));
        Assert.Equal([4], Places(new PoolFilter(OnlyIncomplete: true)));
        Assert.Equal([2], Places(new PoolFilter(Search: " richterin ")));
        Assert.Equal(["Funk", "Recht"], ApplicationProcess.PoolCategories(Pool));
    }

    [Fact]
    public void A_question_shows_its_key()
    {
        Assert.Equal(["Eine Antwort", "Recht"], ApplicationProcess.PoolNotes(Pool[1].Question));
        Assert.Equal(["Freitext"], ApplicationProcess.PoolNotes(Pool[2].Question));
        Assert.Equal([("Richterin", true), ("Presse", false)], AnswerMarks.Of(Pool[1]).Select(m => (m.Label, m.Right == true)));
        Assert.Equal([("Ja", true), ("Nein", false)], AnswerMarks.Of(Pool[0]).Select(m => (m.Label, m.Right == true)));
        Assert.Empty(AnswerMarks.Of(Pool[2]));
        Assert.All(AnswerMarks.Of(Pool[3]), m => Assert.Null(m.Right));
        Assert.Equal("Wird von Hand bewertet.", ApplicationProcess.Solution(Pool[2]));
        Assert.Empty(ApplicationProcess.Solution(Pool[1]));
    }

    [Fact]
    public void Draw_rules_count_categories_first()
    {
        Assert.Equal(3, ApplicationProcess.Drawn([new DrawRuleSpec("Funk", 1), new DrawRuleSpec(string.Empty, 10)], Pool));
        Assert.Equal(4, ApplicationProcess.Drawn([], Pool));
    }

    [Fact]
    public void Points_are_those_of_one_attempt()
    {
        static string? Points(params BewerbungTestDrawRule[] rules)
            => ApplicationProcess.DrawFacts(new TestEditModel(new BewerbungTest { Title = "Eignung" }, Pool, rules))
                .Single(f => f.Label == "Punkte je Versuch").Value;

        Assert.Equal("8", Points());
        Assert.Equal("1", Points(new BewerbungTestDrawRule { Category = "Funk", DrawCount = 1 }));
        Assert.Equal("3 bis 6, je nach Ziehung", Points(new BewerbungTestDrawRule { Category = string.Empty, DrawCount = 2 }));

        var entry = ApplicationProcess.CatalogTest(new TestCatalogRow(new BewerbungTest { Title = "Eignung" }, 500, 75, 75));
        Assert.Equal("75 zufällig aus 500", entry.Meta);
        Assert.Contains("Punkte je Versuch: 75.", entry.More, StringComparison.Ordinal);
    }

    [Fact]
    public void Facts_name_what_the_template_names()
    {
        var model = new TestEditModel(new BewerbungTest { Title = "Eignung", PassPercent = 70, TimeLimitMinutes = 60 }, Pool, []);

        var facts = ApplicationProcess.TestFacts(model, null);

        var draw = ApplicationProcess.DrawFacts(model);

        Assert.Equal("4", draw.Single(f => f.Label == "Fragen").Value);
        Assert.Equal("Alle Fragen", draw.Single(f => f.Label == "Gezogen").Value);
        Assert.Equal("60 Minuten", facts.Single(f => f.Label == "Zeit").Value);
        Assert.Equal("70 %", facts.Single(f => f.Label == "Bestanden ab").Value);
        // applicants never locked
        Assert.Null(facts.Single(f => f.Label == "Gesperrt im Test").Value);
    }

    [Fact]
    public void A_submission_has_nothing_that_could_name_the_applicant()
    {
        Assert.Equal(["AssignmentId", "AttemptCount", "Code", "CompletedAt", "TestTitle", "TimedOut"],
            typeof(BlindSubmission).GetProperties().Select(p => p.Name).Order(StringComparer.Ordinal));

        var row = ApplicationProcess.Submission(new BlindSubmission("a1", "7F0000", "Eignung", DateTime.UtcNow, true, 2));

        Assert.Equal("Abgabe 7F0000", row.Title);
        Assert.Equal("/bewerbungen/korrektur/a1", row.Href);
        Assert.Equal("Zeit abgelaufen, 2. Versuch", row.More);
        var scene = row.Scene!.ToAttribute();
        Assert.DoesNotContain("profil", scene, StringComparison.Ordinal);
        Assert.DoesNotContain("look", JsonSerializer.Serialize(row), StringComparison.OrdinalIgnoreCase);
    }
}
