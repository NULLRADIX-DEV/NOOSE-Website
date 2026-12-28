using NOOSE_Website.Data.Entities.Notifications;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Data.Entities.Recruiting;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Radio;
using NOOSE_Website.Models.Recruiting;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Models.Shift;
using NOOSE_Website.Models.Tests;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Models;

/// <summary>Rows, orders and sentences of the tests, the radio plan, the follow-ups and the followed records.</summary>
public sealed class DutyRowsTests
{
    private static readonly DateTime Now = new(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc);

    private static AgentTestRow Row(string id, int? dueIn = null, DateTime? started = null, DateTime? deadline = null, DateTime? done = null, DateTime? graded = null,
        string agent = "Specht", int points = 0)
        => new(id, "a", agent, "t", $"Test {id}", Now.AddDays(-10), "Luchs", dueIn is { } days ? Now.AddDays(days) : null, started, deadline, done, false, 30,
            graded, graded is null ? null : points, graded is null ? null : 10, graded is null ? null : points >= 7);

    // ---------- own tests ----------

    [Fact]
    public void A_running_clock_goes_before_the_nearest_day()
    {
        var running = Row("laeuft", 9, Now.AddMinutes(-5), Now.AddMinutes(25));
        var tests = OwnTests.Of([Row("spaeter", 5), Row("bald", 1), running, Row("alt", done: Now.AddDays(-3)), Row("neu", done: Now.AddDays(-1))]);

        Assert.Equal("laeuft", tests.Next!.AssignmentId);
        Assert.Equal(["bald", "spaeter"], tests.Others.Select(r => r.AssignmentId));
        Assert.Equal(["neu", "alt"], tests.Done.Select(r => r.AssignmentId));
        Assert.Equal("Weitermachen", OwnTests.Verb(tests.Next));
        Assert.StartsWith("Ein Test läuft", tests.Sentence(Now), StringComparison.Ordinal);
    }

    [Fact]
    public void The_sentence_names_what_is_open_and_late()
    {
        Assert.Equal("Dir wurde noch kein Test zugewiesen.", OwnTests.Empty.Sentence(Now));
        Assert.Equal("Ein Test ist offen.", OwnTests.Of([Row("1", 3)]).Sentence(Now));
        Assert.Equal("Zwei Tests sind offen, einer davon ist überfällig.", OwnTests.Of([Row("1", 3), Row("2", -1)]).Sentence(Now));
        Assert.Equal("Nichts ist offen, ein Ergebnis steht noch aus.", OwnTests.Of([Row("1", done: Now)]).Sentence(Now));
    }

    [Fact]
    public void A_finished_line_shows_its_result_only_once_graded()
    {
        var lines = OwnTests.DoneLines([Row("1", done: Now, graded: Now, points: 8), Row("2", done: Now, graded: Now, points: 3), Row("3", done: Now)]);

        Assert.Equal(["80 %, bestanden", "30 %, nicht bestanden", "Wird korrigiert"], lines.Select(l => l.Sub));
        Assert.All(lines, l => Assert.StartsWith("/tests/", l.Href, StringComparison.Ordinal));
    }

    // ---------- the desk ----------

    [Theory]
    [InlineData(0, 0, 0, "Nichts wartet auf Punkte und kein Test ist offen.")]
    [InlineData(1, 0, 0, "Eine Abgabe wartet auf Punkte und kein Test ist offen.")]
    [InlineData(2, 3, 1, "Zwei Abgaben warten auf Punkte, drei Tests sind noch offen, einer davon ist überfällig.")]
    [InlineData(0, 1, 1, "Nichts wartet auf Punkte, ein Test ist noch offen und überfällig.")]
    public void The_desk_says_what_waits(int waiting, int open, int late, string expected)
        => Assert.Equal(expected, AssignmentRows.Sentence(waiting, open, late));

    [Fact]
    public void What_waits_for_points_is_the_first_view_and_has_no_address_value()
    {
        Assert.Equal(AgentTestFilter.ZuKorrigieren, AssignmentRows.Read(null).Slice);
        Assert.Null(AssignmentRows.KeyOf(AssignmentRows.Read(null)));
        foreach (var preset in AssignmentRows.Presets)
        {
            Assert.Equal(preset.Filter, AssignmentRows.Read(AssignmentRows.KeyOf(preset.Filter)));
        }
        Assert.Equal(Enum.GetValues<AgentTestFilter>().Order(), AssignmentRows.Presets.Select(p => p.Filter.Slice).Order());
    }

    [Fact]
    public void A_line_of_the_desk_leads_to_its_correction()
    {
        var view = AssignmentRows.View(Row("x", -1), AssignmentRows.DefaultOrder, Now);

        Assert.Equal("/tests/korrektur/x", view.Href);
        Assert.Equal("Specht", view.Name);
        Assert.True(view.StatusUrgent);
    }

    // ---------- correcting ----------

    private static TestEvaluationItem Item(string id, int points, int awarded, bool graded)
        => new(null, id, TestQuestionType.FreeText, "Frage " + id, "Antwort", null, null, graded ? awarded : null, null, points, awarded, null, [], []);

    private static TestEvaluation Evaluation(params TestEvaluationItem[] items)
        => new("Test", Now, items.Sum(i => i.AwardedPoints), items.Sum(i => i.Points), 60, null, null, items);

    [Fact]
    public void Corrected_answers_fall_under_their_filter_and_the_next_open_one_wraps_around()
    {
        var evaluation = Evaluation(Item("1", 4, 4, true), Item("2", 4, 0, false), Item("3", 4, 2, true), Item("4", 4, 0, true), Item("5", 4, 0, false));

        Assert.Equal(["richtig", "offen", "teilweise", "falsch", "offen"], evaluation.Items.Select(TestGradingWords.StateOf));
        Assert.Equal([1, 4], TestGradingWords.Places(evaluation, TestGradingWords.Open));
        Assert.Equal(4, TestGradingWords.NextOpen(evaluation, 1));
        Assert.Equal(1, TestGradingWords.NextOpen(evaluation, 4));
        Assert.Equal("Zwei Antworten brauchen noch deine Punkte.", TestGradingWords.Left(evaluation));
        Assert.Equal(-1, TestGradingWords.NextOpen(Evaluation(Item("1", 4, 4, true)), 0));
    }

    [Fact]
    public void A_question_that_waited_keeps_its_place_while_it_gets_points()
    {
        var evaluation = Evaluation(Item("1", 4, 4, true), Item("2", 4, 3, true), Item("3", 4, 0, true), Item("4", 4, 0, false));
        var waited = new HashSet<string> { "2", "4" };

        var (first, then) = TestGradingWords.Split(evaluation, TestGradingWords.Everything, waited);
        Assert.Equal([1, 3], first);
        Assert.Equal([0, 2], then);

        // the filter lets only the open one through, the one just handled stays while it is open
        Assert.Equal([3], TestGradingWords.Split(evaluation, TestGradingWords.Open, waited).First);
        Assert.Equal([1, 3], TestGradingWords.Split(evaluation, TestGradingWords.Open, waited, kept: "2").First);
    }

    [Fact]
    public void The_end_of_a_line_says_the_points()
        => Assert.Equal(["4 von 4", "bis 4", "zählt nicht"],
            new[] { Item("1", 4, 4, true), Item("2", 4, 0, false), Item("3", 0, 0, true) }.Select(TestGradingWords.PointsWord));

    [Fact]
    public void The_sheet_draws_a_state_per_question_and_the_reached_sum()
    {
        var scene = GradeScenes.Sheet(Evaluation(Item("1", 4, 4, true), Item("2", 4, 0, false), Item("3", 4, 2, true), Item("4", 4, 0, true), Item("5", 0, 0, true)), 2);

        Assert.Equal("rotfn", scene.Data!["stand"]);
        Assert.Equal(2, scene.Data["current"]);
        Assert.Equal("6 von 16", scene.Data["wert"]);
    }

    private static TestEvaluationItem Choice(params (string Label, bool Right, bool Ticked)[] options)
        => new(null, "q", TestQuestionType.MultipleChoice, "Frage", null, null, null, null, null, 2, 0, "Lösung", [], [],
            options.Select(o => new TestEvaluationOption(o.Label, o.Right, o.Ticked)).ToList());

    [Fact]
    public void Right_ticked_and_wrong_are_told_apart()
    {
        var marks = AnswerMarks.Of(Choice(("a", true, false), ("b", false, true), ("c", false, false)));

        Assert.Equal([new AnswerMark("a", true, false), new AnswerMark("b", false, true), new AnswerMark("c", false, false)], marks);
        Assert.Equal([false, true, false], marks.Select(m => m.Slip));
        // a yes or no without a key has no right side
        var open = new TestEvaluationItem(null, "q", TestQuestionType.YesNo, "Frage", "Ja", null, null, null, null, 1, 0, null, [], []);
        Assert.Equal([new AnswerMark("Ja", null, true), new AnswerMark("Nein", null, false)], AnswerMarks.Of(open));
        Assert.Null(AnswerMarks.Verdict(AnswerMarks.Of(open)));
        Assert.Empty(AnswerMarks.Of(Item("1", 4, 0, false)));
    }

    [Fact]
    public void The_verdict_says_whether_ticks_and_key_match()
    {
        string? Said(params (string, bool, bool)[] options) => AnswerMarks.Verdict(AnswerMarks.Of(Choice(options)));

        Assert.Equal("Richtig beantwortet.", Said(("a", true, true), ("b", false, false)));
        Assert.Equal("Falsch beantwortet.", Said(("a", true, false), ("b", false, true)));
        Assert.Equal("Nichts angekreuzt.", Said(("a", true, false), ("b", false, false)));
        Assert.Equal("Eine von zwei richtigen angekreuzt.", Said(("a", true, true), ("b", true, false), ("c", false, false)));
        Assert.Equal("Alle richtigen angekreuzt, dazu eine falsche.", Said(("a", true, true), ("b", false, true)));
    }

    // ---------- radio ----------

    private static RadioPlan Plan() => new(
        [
            new("p", "430.1", "Leitstelle LSPD", RadioScope.Partner, PartnerAgency.LSPD, null, null, null, false),
            new("h", "411.7", "Leitstelle", RadioScope.Noose, null, null, null, "Immer besetzt.", false),
            new("f", "421.3", "Führung", RadioScope.Noose, null, null, null, null, true),
        ],
        [new("g", "Vagos", "Funk 12,4", DocumentClassification.None, true)]);

    [Fact]
    public void The_house_stands_first_and_a_pointed_channel_before_it()
    {
        var lines = RadioRows.Lines(Plan());

        Assert.Equal([RadioBlock.House, RadioBlock.House, RadioBlock.Partners, RadioBlock.Factions], lines.Select(l => l.Block));
        Assert.Equal("p", RadioRows.Ordered(lines, RadioRows.DefaultOrder, "p")[0].Id);
        Assert.Equal(["Funk 12,4", "411.7", "421.3", "430.1"], RadioRows.Ordered(lines, "frequenz", null).Select(l => l.Frequency));
        Assert.Equal("Drei Kanäle, dazu die Frequenz einer Fraktion.", RadioRows.Sentence(lines));
    }

    [Fact]
    public void A_comma_finds_the_point()
        => Assert.Equal("h", Assert.Single(RadioRows.Lines(Plan()), l => RadioRows.Matches(l, new(), "411,7")).Id);

    [Fact]
    public void The_dial_spreads_its_marks_evenly()
    {
        Assert.Equal([1000, 0, null, 500], ExamScenes.Places([430.1, 12.4, null, 411.7]));
        Assert.Equal(12.4, ExamScenes.Number("Funk 12,4"));
        Assert.Null(ExamScenes.Number("unbekannt"));
    }

    // ---------- follow-ups ----------

    private static FollowupPlanItem Due(string id, int days, FollowupBucket bucket)
        => new(id, $"Akte {id} (FIB-P-2026-000{id})", $"/personen/{id}", "Person", Now.AddDays(days), "Notiz", bucket, nameof(Person), id);

    [Fact]
    public void Followups_keep_the_order_and_the_path_of_the_shift()
    {
        var plan = new FollowupPlan([Due("1", -2, FollowupBucket.Overdue), Due("2", 0, FollowupBucket.Today), Due("3", 12, FollowupBucket.Later)], 0, false);

        var (path, lines) = FollowupRows.Of(plan, ["Eins", "Zwei", "Drei"], Now);

        Assert.Equal(["1", "2", "3"], lines.Select(l => l.Item.Id));
        Assert.Equal(["Eins", "Zwei", "Drei"], lines.Select(l => l.Note));
        Assert.Equal("Ein Reminder ist überfällig, heute ist einer fällig.", FollowupRows.Sentence(plan));
        var views = lines.Select(l => FollowupRows.View(l, path, Now)).ToList();
        Assert.Equal(["Überfällig", "Heute"], views.Take(2).Select(v => v.Group));
        Assert.Equal("2", Assert.Single(lines, l => FollowupRows.Matches(l, new(FollowupBucket.Today), null)).Item.Id);
    }

    [Fact]
    public void A_time_stands_in_line_preview_and_words()
    {
        // 13:00 in Berlin
        FollowupPlanItem At(string id, DateTime due, FollowupBucket bucket) => Due(id, 0, bucket) with { DueAt = due, HasTime = true, Lead = ReminderLead.TenMinutes };
        var plan = new FollowupPlan([At("1", Now.AddHours(-2), FollowupBucket.Today), At("2", Now.AddHours(5.5), FollowupBucket.Today), At("3", Now.AddDays(1), FollowupBucket.ThisWeek)], 0, false);

        var (path, lines) = FollowupRows.Of(plan, [null, null, null], Now);
        var views = lines.Select(l => FollowupRows.View(l, path, Now)).ToList();

        Assert.Equal(["Heute seit 11 Uhr fällig", "Heute um 18:30 Uhr", "Fällig morgen um 13 Uhr"], views.Select(v => v.Status));
        Assert.Equal("Dienstag, 15.12.2026, 18:30 Uhr", views[1].Preview.Facts.Single(f => f.Label == "Fällig").Value);
        Assert.Equal("10 Minuten vorher", views[1].Preview.Facts.Single(f => f.Label == "Meldung").Value);
        Assert.Equal(["Heute, 11 Uhr", "Heute, 18:30 Uhr", "16.12., 13 Uhr"], lines.Select(l => l.Thing.Mark));
    }

    [Fact]
    public void Followups_out_of_reach_are_only_counted()
    {
        Assert.Null(FollowupRows.Hidden(0));
        Assert.Contains("zwei an Akten", FollowupRows.Hidden(2), StringComparison.Ordinal);
    }

    // ---------- the catalogue ----------

    [Fact]
    public void The_catalogue_shows_what_one_attempt_can_bring()
    {
        static string Points(TestCatalogRow row) => TestCatalogRows.View(row).Preview.Facts.Single(f => f.Label == "Punkte je Versuch").Value;
        var test = new BewerbungTest { Title = "Aufstieg" };

        Assert.Equal("500", Points(new TestCatalogRow(test, 500, 500, null)));
        Assert.Equal("75", Points(new TestCatalogRow(test, 500, 75, 75)));
        Assert.Equal("80 bis 140, je nach Ziehung", Points(new TestCatalogRow(test, 500, 140, 75) { LeastPoints = 80 }));
        Assert.Equal("75 zufällig aus 500", TestCatalogRows.View(new TestCatalogRow(test, 500, 75, 75)).Side);
    }

    // ---------- followed records ----------

    private static FollowedRecord Record(string id, bool accessible = true)
        => new(nameof(Person), id, accessible ? $"Akte {id}" : "(nicht mehr zugänglich)", accessible ? $"/personen/{id}" : null, Now.AddDays(-5), accessible);

    private static Notification Changed(string href) => new() { Id = href, Type = NotificationType.RecordModified, Href = href, CreatedAt = Now.AddHours(-1) };

    [Fact]
    public void What_changed_since_the_last_look_stands_first()
    {
        var lines = WatchRows.Of([Record("1"), Record("2")], [Changed("/personen/2"), Changed("/personen/fremd")], _ => [32, 71]);

        Assert.Equal(["2", "1"], WatchRows.Ordered(lines, WatchRows.DefaultOrder).Select(l => l.Record.Id));
        Assert.Equal("Du folgst zwei Akten, eine davon hat sich geändert.", WatchRows.Sentence(lines, partner: false));
        Assert.Equal("Sie folgen zwei Akten.", WatchRows.Sentence(lines, partner: true));
        Assert.Contains("stieg", WatchRows.Trend(lines[0].Trend), StringComparison.Ordinal);
    }

    /// <summary>A record whose access was withdrawn says neither its name nor its score nor that it changed.</summary>
    [Fact]
    public void A_record_out_of_reach_tells_nothing()
    {
        var line = Assert.Single(WatchRows.Of([Record("9", accessible: false)], [Changed("/personen/9")], _ => [10, 90]));

        Assert.Null(line.Change);
        Assert.Empty(line.Trend);
        var view = WatchRows.View(line, WatchRows.DefaultOrder, Now, anyChange: false);
        Assert.Equal("Nicht mehr zugänglich", view.Name);
        Assert.Equal(string.Empty, view.Href);
    }
}
