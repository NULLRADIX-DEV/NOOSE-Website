using NOOSE_Website.Data.Entities.Notifications;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Shift;
using NOOSE_Website.Models.Taskforces;
using NOOSE_Website.Models.Tests;
using NOOSE_Website.Models.Timeline;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Models;

/// <summary>Order, sentence and lines of "Meine Schicht".</summary>
public sealed class ShiftPlanTests
{
    // midday, the same day in every zone
    private static readonly DateTime Now = new(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc);

    private static JobRow Job(string id, int? dueIn, JobPriority priority = JobPriority.Normal, bool mayFinish = true)
        => new()
        {
            Id = id,
            Title = "Aufgabe " + id,
            CaseNumber = "FIB-A-" + id,
            Priority = priority,
            DueDate = dueIn is { } days ? Now.Date.AddDays(days) : null,
            MayStatusChange = mayFinish,
        };

    private static AgentTestRow Test(string id, DateTime? due = null, DateTime? startedAt = null, DateTime? deadlineAt = null)
        => new(id, "me", "Rookie", "t1", "Test " + id, Now.AddDays(-5), null, due, startedAt, deadlineAt, null, false, 30, null, null, null, null);

    private static ShiftAcknowledgment Notice(string id, DateTime? due, bool regulation = false)
        => new((regulation ? "/dienstverordnung/absatz/" : "/brett/") + id, "Aushang " + id, false, regulation, Now.AddDays(-2), due, id);

    private static FollowupDashboardItem Followup(string id, int dueIn, string? href = "/personen/p1")
        => new(id, "Akte " + id, href, Now.AddDays(dueIn), "Notiz " + id);

    private static ShiftPlan Plan(IReadOnlyList<JobRow>? jobs = null, IReadOnlyList<AgentTestRow>? tests = null,
        IReadOnlyList<FollowupDashboardItem>? followups = null, IReadOnlyList<string?>? notes = null,
        IReadOnlyList<ShiftAcknowledgment>? acks = null)
        => ShiftPlan.Of(jobs ?? [], tests ?? [], followups ?? [], notes ?? [], acks ?? [], Now);

    [Fact]
    public void The_order_of_urgency_mixes_every_kind()
    {
        var plan = Plan(
            [Job("undated", null), Job("later", 3), Job("today", 0), Job("late", -2)],
            [Test("runs", startedAt: Now.AddMinutes(-5), deadlineAt: Now.AddMinutes(25))],
            [Followup("lateFollowup", -4)],
            ["Notiz"],
            [Notice("waits", null), Notice("lateNotice", Now.AddDays(-1))]);

        Assert.Equal(["runs", "lateFollowup", "late", "lateNotice", "today", "waits", "later", "undated"], plan.Things.Select(t => t.Id));
        Assert.Equal("runs", plan.Next!.Id);
        // the large one is not said twice
        Assert.DoesNotContain(plan.Due, t => t.Id == "runs");
        Assert.Equal(["lateNotice", "waits"], plan.ToConfirm.Select(t => t.Id));
    }

    [Fact]
    public void The_same_day_goes_by_priority()
        => Assert.Equal(["high", "normal", "low"], Plan([Job("low", 1, JobPriority.Low), Job("normal", 1), Job("high", 1, JobPriority.High)])
            .Things.Select(t => t.Id));

    [Fact]
    public void A_due_day_ends_with_the_day()
    {
        var plan = Plan([Job("today", 0), Job("yesterday", -1)]);

        Assert.Equal(ShiftPressure.Late, plan.Things[0].Pressure);
        Assert.Equal("Überfällig seit gestern", plan.Things[0].When);
        Assert.Equal(ShiftPressure.Today, plan.Things[1].Pressure);
        Assert.Equal("Heute fällig", plan.Things[1].When);
    }

    [Fact]
    public void A_followup_without_an_open_record_leads_to_the_plan_and_keeps_its_note()
    {
        var plan = Plan(followups: [Followup("a", 1, href: null), Followup("b", 2)], notes: ["Eins", "Zwei"]);

        Assert.Equal(FollowupPlanRules.Route, plan.Things[0].Href);
        Assert.Equal(["Eins", "Zwei"], plan.Things.Select(t => t.Note));
    }

    [Fact]
    public void Only_a_task_the_agent_may_change_can_be_finished()
    {
        Assert.True(Plan([Job("a", 1)]).Next!.MayFinish);
        Assert.False(Plan([Job("a", 1, mayFinish: false)]).Next!.MayFinish);
    }

    [Fact]
    public void The_path_has_a_knot_per_thing_and_lights_the_chosen_one()
    {
        var plan = Plan([Job("a", -1), Job("b", 0), Job("c", 5)]);

        var path = plan.Path(plan.Things[2]);

        Assert.Equal("weg", path.Kind);
        Assert.Equal(3, path.Data!["steps"]);
        Assert.Equal(2, path.Data["current"]);
        Assert.Equal(0, plan.Path().Data!["current"]);
        Assert.Equal(["14.12.", "Heute", "20.12."], path.Labels!.Select(l => l.Text));
        // one label for a day, unless its second thing is lit
        var day = Plan([Job("a", 1), Job("b", 1), Job("c", 1)]);
        Assert.Equal(["16.12.", "", ""], day.Path().Labels!.Select(l => l.Text));
        Assert.Equal(["16.12.", "", "16.12."], day.Path(day.Things[2]).Labels!.Select(l => l.Text));
    }

    [Fact]
    public void Nothing_open_closes_the_path_and_a_long_one_is_cut()
    {
        Assert.Equal("ring", ShiftPlan.Empty.Path().Kind);
        var plan = Plan(Enumerable.Range(0, 20).Select(i => Job($"j{i}", i)).ToList());
        Assert.Equal(12, plan.Path().Data!["steps"]);
        // one far down stays lit, with the ones before it
        var far = plan.Path(plan.Things[15]);
        Assert.Equal(12, far.Data!["steps"]);
        Assert.Equal(11, far.Data["current"]);
        Assert.Equal("30.12.", far.Labels![11].Text);
    }

    [Fact]
    public void The_sentence_says_what_is_due()
    {
        string Said(int news = 0, params JobRow[] jobs) => ShiftWording.Sentence(Plan(jobs).Things, news);

        Assert.Equal("Gerade hängt nichts an dir.", Said());
        Assert.Equal("Nichts steht an, eine Neuigkeit wartet auf dich.", Said(1));
        Assert.Equal("Zwei Aufgaben sind überfällig, sonst ist alles ruhig.", Said(0, Job("a", -1), Job("b", -2)));
        Assert.Equal("Eine Aufgabe ist überfällig, eine weitere Sache wartet.", Said(0, Job("a", -1), Job("b", 2)));
        Assert.Equal("Eine Sache ist heute fällig, überfällig ist nichts.", Said(0, Job("a", 0), Job("b", 2)));
        Assert.Equal("Nichts ist überfällig, zwei Dinge stehen noch an.", Said(0, Job("a", 1), Job("b", 2)));
    }

    [Fact]
    public void The_sentence_names_each_kind_that_is_late()
    {
        var plan = Plan([Job("a", -1)], [Test("t", startedAt: Now.AddMinutes(-5), deadlineAt: Now.AddMinutes(5))],
            [Followup("f", -1)], ["x"], [Notice("n", Now.AddHours(-1)), Notice("p", Now.AddHours(-1), regulation: true)]);

        Assert.Equal("Ein Test läuft und eine Aufgabe, eine Wiedervorlage und zwei Bestätigungen sind überfällig, sonst ist alles ruhig.",
            ShiftWording.Sentence(plan.Things, 0));
    }

    [Fact]
    public void A_topic_shows_five_lines_and_names_the_rest()
    {
        var plan = Plan(Enumerable.Range(0, 9).Select(i => Job($"j{i}", i)).ToList());
        var lines = ShiftTopic.Of(plan, plan.Due);

        var topic = new ShiftTopic("dran", "Dran", lines, lines.Count, 0, lines.Count, "", plan.Path(), ("Alle", "/aufgaben"));

        Assert.Equal(5, topic.Shown!.Count);
        Assert.Equal(3, topic.Hidden);
        Assert.Equal(4, (topic with { Lead = "Ein Satz." }).Shown!.Count);
        // each line lights its own knot
        Assert.Equal([1, 2, 3, 4, 5], topic.Shown.Select(l => (int)l.Entry.Scene!.Data!["current"]!));
    }

    private static Notification Change(string id, string? href, int hoursAgo)
        => new() { Id = id, Title = "Geändert " + id, Href = href, CreatedAt = Now.AddHours(-hoursAgo) };

    [Fact]
    public void A_followed_record_carries_its_newest_change_and_a_hidden_one_is_left_out()
    {
        FollowedRecord Record(string id, bool accessible = true)
            => new("Person", id, "Akte " + id, "/personen/" + id, Now.AddDays(-9), accessible);

        var rows = ShiftNews.Watched([Record("quiet"), Record("new"), Record("hidden", accessible: false)],
            [Change("old", "/personen/new", 5), Change("newest", "/personen/new", 1)]);

        Assert.Equal("Akte new", rows[0].Display);
        Assert.Equal("newest", rows[0].Notice!.Id);
        Assert.DoesNotContain(rows, r => r.Display == "Akte hidden");
        Assert.Null(rows.Single(r => r.Display == "Akte quiet").Notice);
    }

    [Fact]
    public void News_stand_newest_first_whatever_their_kind()
    {
        var watched = ShiftNews.Watched([], [Change("w", "/personen/p", 3)]);

        var lines = ShiftNews.Lines([Change("m", "/personen/p", 6)], [new TaskforceActivity("tf", "Hafen", 2, Now.AddHours(-1), "Fuchs")], watched);

        Assert.Equal(["c:tf", "w:w", "n:m"], lines.Select(l => l.Key));
        Assert.Equal("/taskforces/tf?tab=chat", lines[0].Entry.Href);
        // opening marks these as read, so they are no plain links
        Assert.All(lines.Skip(1), l => { Assert.Null(l.Entry.Href); Assert.NotNull(l.Notice); });
    }

    [Fact]
    public void Kept_records_that_age_lead_and_fresh_ones_stay_out()
    {
        KeptRecord Kept(string id, RecencyLevel level) => new("Person", id, "Akte " + id, "FIB-P-" + id, "/personen/" + id, "Aktenführer", level, Now.AddDays(-40));

        var lines = ShiftNews.Records([Kept("fresh", RecencyLevel.Fresh), Kept("aging", RecencyLevel.Warning), Kept("stale", RecencyLevel.Stale)], []);

        Assert.Equal(["k:Person:stale", "k:Person:aging"], lines.Select(l => l.Key));
        Assert.Equal("2 von 3 Akten, die du führst, brauchen dich.",
            ShiftWording.Kept([Kept("a", RecencyLevel.Fresh), Kept("b", RecencyLevel.Stale), Kept("c", RecencyLevel.Stale)]));
        Assert.Null(ShiftWording.Kept([]));
    }

    [Fact]
    public void A_deleted_record_of_the_chronicle_is_no_link()
    {
        ChronikEvent Event(bool deleted) => new(Now, TimelineCategory.Change, "Person", "p", "Akte", "Geändert", null, "Fuchs", "/personen/p", deleted);

        var lines = ShiftNews.Events([Event(false), Event(true)]);

        Assert.Equal("/personen/p", lines[0].Entry.Href);
        Assert.Null(lines[1].Entry.Href);
    }

    [Fact]
    public void The_window_reads_as_words()
    {
        Assert.Equal("in den letzten 24 Stunden", ShiftWording.Window(new ShiftWindow(Now, ShiftWindowKind.FirstVisit)));
        Assert.Equal("in den letzten 7 Tagen", ShiftWording.Window(new ShiftWindow(Now, ShiftWindowKind.Capped)));
        Assert.StartsWith("seit deinem Besuch am 15.12., ", ShiftWording.Window(new ShiftWindow(Now, ShiftWindowKind.SinceLastVisit)), StringComparison.Ordinal);
    }
}
