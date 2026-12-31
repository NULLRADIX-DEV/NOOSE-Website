using NOOSE_Website.Data.Entities.Recruiting;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Recruiting;
using NOOSE_Website.Models.Scenes;

namespace NOOSE_Website.Tests.Models;

/// <summary>The one screen of an application: the course of steps, its topics and the short letter on the stage.</summary>
public sealed class ApplicationOverviewPageTests
{
    private static readonly DateTime Now = new(2026, 12, 27, 12, 0, 0, DateTimeKind.Utc);
    private static readonly ApplicationViewer Writer = new(Staff: true, Write: true, Leadership: false, Demo: false);

    private static Bewerbung B(BewerbungStatus status, BewerbungKind kind = BewerbungKind.Schriftlich, bool? passed = null) => new()
    {
        Id = "b1",
        Name = "Ada Muster",
        Kind = kind,
        Status = status,
        SecurityCheckPassed = passed,
        SubmittedAt = Now.AddDays(-10),
        DecidedAt = BewerbungStatusDisplay.IsTerminal(status) ? Now.AddDays(-1) : null,
        DecidedByName = BewerbungStatusDisplay.IsTerminal(status) ? "Adler" : null,
    };

    private static BewerbungTestAssignment Graded(int points) => new()
    {
        Test = new BewerbungTest { Title = "Eignungstest" },
        CreatedAt = Now.AddDays(-6),
        CompletedAt = Now.AddDays(-5),
        GradedAt = Now.AddDays(-4),
        GradedByName = "Falke",
        FinalPoints = points,
        FinalMaxPoints = 40,
        FinalPassPercent = 70,
    };

    private static ApplicationTopicData Data(params BewerbungTestAssignment[] attempts) => new(attempts, null, [], [], null, []);

    private static IReadOnlyList<OverviewTopic> Topics(Bewerbung b, ApplicationTopicData data)
        => ApplicationTopics.For(b, data, ApplicationSections.For(Writer, b.Id, b.Kind), Letter(b), Now);

    private static Scene Letter(Bewerbung b) => ApplicationPicture.For(b, Writer)!.Letter;

    // ---- course ----

    [Theory]
    [InlineData(BewerbungKind.Schriftlich, "Eingang,Sicherheit,Test,Gespräch,Entscheidung")]
    [InlineData(BewerbungKind.Muendlich, "Eingang,Sicherheit,Gespräch,Entscheidung")]
    public void The_course_has_the_steps_of_its_kind(BewerbungKind kind, string expected)
        => Assert.Equal(expected.Split(','), ApplicationCourse.For(B(BewerbungStatus.Eingereicht, kind), [], Now).Select(s => s.Name));

    [Fact]
    public void Exactly_one_step_is_current()
    {
        foreach (var kind in Enum.GetValues<BewerbungKind>())
        {
            foreach (var status in Enum.GetValues<BewerbungStatus>().Where(s => kind == BewerbungKind.Schriftlich || s != BewerbungStatus.ImTest))
            {
                Assert.Single(ApplicationCourse.For(B(status, kind), [], Now), s => s.State == CourseState.Now);
            }
        }
    }

    [Fact]
    public void Steps_say_what_came_of_them()
    {
        var steps = ApplicationCourse.For(B(BewerbungStatus.ImVorstellungsgespraech, passed: true), [Graded(35)], Now);

        Assert.Equal(new[] { "bestanden", "bestanden", "steht an", null }, steps.Skip(1).Select(s => s.Word));
        Assert.Equal(new[] { CourseState.Done, CourseState.Done, CourseState.Done, CourseState.Now, CourseState.Ahead }, steps.Select(s => s.State));
    }

    [Fact]
    public void A_rejected_one_shows_only_what_really_happened()
    {
        var steps = ApplicationCourse.For(B(BewerbungStatus.Abgelehnt, passed: false), [], Now);

        Assert.Equal(new[] { CourseState.Done, CourseState.Done, CourseState.Ahead, CourseState.Ahead, CourseState.Now }, steps.Select(s => s.State));
        Assert.Equal("nicht bestanden", steps[1].Word);
        Assert.Equal("Abgelehnt", steps[^1].Name);
    }

    [Fact]
    public void An_accepted_one_has_every_step_behind_it()
    {
        var steps = ApplicationCourse.For(B(BewerbungStatus.Angenommen, passed: true), [], Now);

        Assert.All(steps.SkipLast(1), s => Assert.Equal(CourseState.Done, s.State));
        Assert.Equal("Angenommen", steps[^1].Name);
    }

    // ---- topics ----

    [Fact]
    public void Topics_stay_few_and_lead_to_their_section()
    {
        var topics = Topics(B(BewerbungStatus.ImTest), Data());

        Assert.Equal(new[] { "Angaben", "Sicherheit", "Test", "Gespräche", "Verlauf" }, topics.Select(t => t.Name));
        Assert.All(topics, t => Assert.StartsWith("/bewerbungen/b1?tab=", t.Way!.Href, StringComparison.Ordinal));
        Assert.DoesNotContain(Topics(B(BewerbungStatus.Eingereicht, BewerbungKind.Muendlich), Data()), t => t.Name == "Test");
    }

    [Fact]
    public void A_hint_marks_the_topic_that_deals_with_it()
    {
        var data = Data() with { Hints = [new("Nachricht vom Bewerber ist offen", "", ApplicationSections.Messages, false)] };

        Assert.Equal(new[] { "Gespräche" }, Topics(B(BewerbungStatus.ImTest), data).Where(t => t.Pressing > 0).Select(t => t.Name));
    }

    [Fact]
    public void The_course_of_events_stands_newest_first()
    {
        var topic = Topics(B(BewerbungStatus.Abgelehnt, passed: true), Data(Graded(10)) with { DecisionNote = "Zu wenig Punkte" }).Single(t => t.Name == "Verlauf");

        Assert.Equal(new[] { "Bewerbung abgelehnt", "Test korrigiert", "Test abgegeben", "Test zugewiesen", "Bewerbung eingegangen" },
            topic.Entries!.Select(e => e.Title));
        Assert.Equal("Zu wenig Punkte", topic.Entries![0].More);
    }

    [Fact]
    public void Ratings_stay_covered_until_the_own_one()
    {
        var hidden = new ApplicationRatingView([], 2, false, true, null, null, null);

        var talk = Topics(B(BewerbungStatus.ImVorstellungsgespraech), Data() with { Rating = hidden }).Single(t => t.Name == "Gespräche");

        Assert.Equal("Erst nach deiner eigenen", Assert.Single(talk.Entries!).Title);
    }

    // ---- letter ----

    [Fact]
    public void The_letter_lies_on_the_stage_and_opens_whole()
    {
        var b = B(BewerbungStatus.Eingereicht);
        b.CoverLetter = "Sehr geehrte Damen und Herren,\nich möchte helfen.";

        var letter = Letter(b);

        Assert.Equal("ich möchte helfen.", letter.Data!["text"]);
        Assert.Equal("Ada Muster", letter.Data["title"]);
        Assert.Equal("/bewerbungen/b1?tab=anschreiben", letter.Data["href"]);
        Assert.Equal("Anschreiben öffnen", Assert.Single(letter.Labels!).Text);
    }

    [Fact]
    public void An_oral_application_has_no_letter_to_open()
        => Assert.Equal("/bewerbungen/b1?tab=angaben", Letter(B(BewerbungStatus.Eingereicht, BewerbungKind.Muendlich)).Data!["href"]);

    [Theory]
    [InlineData(null, null)]
    [InlineData("   ", null)]
    [InlineData("Hallo,", "Hallo,")]
    [InlineData("Ich will zum FIB.", "Ich will zum FIB.")]
    public void Short_words_stay_as_they_are(string? letter, string? expected) => Assert.Equal(expected, ApplicationPicture.Short(letter));

    [Fact]
    public void A_long_letter_is_cut_after_a_sentence_or_a_word()
    {
        var sentences = string.Concat(Enumerable.Repeat("Ich arbeite gern im Team. ", 40));
        var words = string.Join(' ', Enumerable.Repeat("Wort", 200));
        var solid = new string('a', 900);

        Assert.EndsWith("Team. …", ApplicationPicture.Short(sentences), StringComparison.Ordinal);
        Assert.EndsWith("Wort …", ApplicationPicture.Short(words), StringComparison.Ordinal);
        Assert.All(new[] { sentences, words, solid }, t => Assert.InRange(ApplicationPicture.Short(t)!.Length, 200, 425));
    }

    [Fact]
    public void Nobody_outside_recruiting_gets_a_letter()
        => Assert.Null(ApplicationPicture.For(B(BewerbungStatus.Eingereicht), Writer with { Staff = false }));
}
