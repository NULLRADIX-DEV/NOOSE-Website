using System.Security.Claims;
using NOOSE_Website.Data.Entities.Activities;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Jobs;
using NOOSE_Website.Models.Activities;
using NOOSE_Website.Models.Announcements;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Jobs;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Organisations;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Models;

/// <summary>Rows, sentences, sections and rights of tasks, notices and the activity archive.</summary>
public sealed class DutyPageModelTests
{
    private static readonly DateTime Now = new(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateOnly Today = new(2026, 12, 15);

    // ---------- tasks ----------

    private static JobRow Row(string id, JobStatus status = JobStatus.Open, int? dueIn = null, JobPriority priority = JobPriority.Normal,
        string? agent = null)
        => new()
        {
            Id = id, Title = "Aufgabe " + id, CaseNumber = "FIB-A-" + id, Status = status, Priority = priority,
            DueDate = dueIn is { } days ? Now.Date.AddDays(days) : null, AssignedCodenames = agent is null ? [] : [agent], MayStatusChange = true,
        };

    [Fact]
    public void The_board_has_a_column_per_status_even_without_cards()
    {
        var columns = JobBoardRules.Columns([Row("a"), Row("b", JobStatus.Done)]);

        Assert.Equal(["Offen", "In Bearbeitung", "Erledigt", "Abgebrochen"], columns.Select(c => c.Name));
        Assert.Equal([1, 0, 1, 0], columns.Select(c => c.Cards.Count));
    }

    [Fact]
    public void A_late_card_says_so_and_a_finished_one_never()
    {
        var late = JobBoardRules.Card(Row("a", dueIn: -1, agent: "Fuchs"), Today);

        Assert.Equal("Überfällig", late.Alarm);
        Assert.Equal(["Normal, war fällig am 14.12.2026", "Fuchs"], late.Lines);
        Assert.Null(JobBoardRules.Card(Row("b", dueIn: 0), Today).Alarm);
        Assert.Null(JobBoardRules.Card(Row("c", JobStatus.Done, dueIn: -5), Today).Alarm);
        Assert.Equal("Niemand zugeteilt", JobBoardRules.Card(Row("d"), Today).Lines[1]);
    }

    [Fact]
    public void The_search_reads_title_number_and_agents()
    {
        var row = Row("a", priority: JobPriority.High, agent: "Fuchs");

        Assert.True(JobBoardRules.Matches(row, "fuchs", null));
        Assert.True(JobBoardRules.Matches(row, " fib-a-a ", JobPriority.High));
        Assert.False(JobBoardRules.Matches(row, "Dachs", null));
        Assert.False(JobBoardRules.Matches(row, null, JobPriority.Low));
    }

    [Fact]
    public void The_board_sentence_counts_the_late_ones()
    {
        Assert.Equal("Dazu gibt es keine Aufgabe.", JobBoardRules.Sentence(0, 0));
        Assert.Equal("Eine Aufgabe, sie ist überfällig.", JobBoardRules.Sentence(1, 1));
        Assert.Equal("9 Aufgaben, keine ist überfällig.", JobBoardRules.Sentence(9, 0));
        Assert.Equal("9 Aufgaben, zwei sind überfällig.", JobBoardRules.Sentence(9, 2));
    }

    private static Job Record(JobStatus status = JobStatus.Open, int? dueIn = null)
        => new() { Id = "j", Title = "Bericht", CaseNumber = "FIB-A-1", Status = status, DueDate = dueIn is { } d ? Now.Date.AddDays(d) : null, CreatedAt = Now };

    [Fact]
    public void The_task_keeps_every_section_address()
    {
        var links = JobRecord.Sections("j");

        Assert.Equal([OrgSections.List, "", "stammdaten", "beteiligte", "verknuepfungen", "kommentare", "quellen", "historie"], links.Select(l => l.Slug));
        Assert.Equal("/aufgaben/j?tab=quellen", JobRecord.Find(links, "quellen").Href);
        Assert.Equal(OrgSections.Overview, JobRecord.Find(links, "gibtsnicht").Slug);
        Assert.Equal(OrgSections.Overview, JobRecord.Find(links, OrgSections.List).Slug);
    }

    [Fact]
    public void The_next_step_follows_the_status()
    {
        Assert.Equal(JobStatus.InProcessing, JobRecord.NextStep(JobStatus.Open).Status);
        Assert.Equal(JobStatus.Done, JobRecord.NextStep(JobStatus.InProcessing).Status);
        Assert.Equal(JobStatus.Open, JobRecord.NextStep(JobStatus.Done).Status);
        Assert.Equal(JobStatus.Open, JobRecord.NextStep(JobStatus.Aborted).Status);
    }

    [Fact]
    public void A_late_task_presses_and_a_finished_one_asks_for_nothing()
    {
        var late = JobRecord.Urgent(Record(dueIn: -1), 0, Today);

        Assert.True(late[0].Pressing);
        Assert.Contains(late, l => l.Title == "Niemand ist zugeteilt");
        Assert.Empty(JobRecord.Urgent(Record(JobStatus.Done, -1), 0, Today));
        Assert.DoesNotContain(JobRecord.Urgent(Record(dueIn: 0), 1, Today), l => l.Pressing);
    }

    [Fact]
    public void The_tags_of_a_task_stand_in_its_profile()
    {
        var data = new JobRecordData([], [], [new Tag { Name = "Hafen" }], "Worum es geht.");

        var chapters = JobRecord.Chapters(Record(), [], data, JobRecord.Sections("j"));

        Assert.Equal(["verlauf", "agenten", "inhalt", "stand"], chapters.Select(c => c.Key));
        Assert.Contains(chapters[3].Entries!, e => e.Title == "Tags" && e.More == "Hafen");
    }

    // ---------- notices ----------

    private static NoticeItem Item(string id, int daysAgo, bool must = false, bool important = false, DateTime? due = null, bool manages = false)
        => new(new AnnouncementRow
        {
            Id = id, Title = "Aushang " + id, CaseNumber = "FIB-N-" + id, CreatedAt = Now.AddDays(-daysAgo), Important = important,
            MustAcknowledge = must, AcknowledgmentRequired = must || due is not null, AcknowledgmentDueAt = due, MayManage = manages,
            AcknowledgedCount = 3, TotalCount = 5,
        }, []);

    [Fact]
    public void What_the_viewer_owes_stands_first()
    {
        var items = new[] { Item("new", 0), Item("pinned", 9, important: true), Item("open", 5, must: true), Item("sooner", 3, must: true, due: Now) };

        Assert.Equal(["sooner", "open", "pinned", "new"], NoticeRules.Ordered(items, NoticeRules.DefaultOrder).Select(i => i.Row.Id));
        Assert.Equal(["new", "sooner", "open", "pinned"], NoticeRules.Ordered(items, "neu").Select(i => i.Row.Id));
    }

    [Theory]
    [InlineData("offen", NoticeShow.Open)]
    [InlineData("wichtig", NoticeShow.Important)]
    [InlineData("broadcast", NoticeShow.Broadcast)]
    [InlineData("gibtsnicht", NoticeShow.All)]
    [InlineData(null, NoticeShow.All)]
    public void Known_filter_links_keep_working(string? key, NoticeShow show)
    {
        Assert.Equal(show, NoticeRules.Read(key).Show);
        Assert.Equal(show == NoticeShow.All ? null : key, NoticeRules.KeyOf(NoticeRules.Read(key)));
    }

    [Fact]
    public void Only_a_manager_gets_the_page_with_who_has_confirmed()
    {
        Assert.DoesNotContain(NoticeRules.Sections(Item("a", 1, must: true).Row), l => l.Slug == NoticeRules.Receipts);
        Assert.Contains(NoticeRules.Sections(Item("a", 1, must: true, manages: true).Row), l => l.Slug == NoticeRules.Receipts);
        Assert.DoesNotContain(NoticeRules.Sections(Item("a", 1, manages: true).Row), l => l.Slug == NoticeRules.Receipts);
    }

    [Fact]
    public void The_numbers_of_a_notice_are_for_managers()
    {
        var reader = NoticeRules.View(Item("a", 1, due: Now.AddDays(1)), NoticeRules.DefaultOrder, "Text.", Now);
        var manager = NoticeRules.View(Item("a", 1, due: Now.AddDays(1), manages: true), NoticeRules.DefaultOrder, "Text.", Now);

        Assert.Null(reader.Status);
        Assert.DoesNotContain(reader.Preview.Facts, f => f.Value.Contains("3 von 5", StringComparison.Ordinal));
        Assert.Equal("3 von 5 bestätigt", manager.Status);
    }

    [Fact]
    public void The_overdue_preset_exists_only_where_names_are_known()
    {
        Assert.DoesNotContain(NoticeRules.Presets(false), p => p.Filter.Show == NoticeShow.Owed);
        Assert.Contains(NoticeRules.Presets(true), p => p.Filter.Show == NoticeShow.Owed);
        Assert.EndsWith(" und 2 weitere", NoticeRules.Names(Enumerable.Range(0, 12).Select(i => $"Agent {i}").ToList()), StringComparison.Ordinal);
    }

    [Fact]
    public void The_board_says_what_waits()
    {
        Assert.Equal("Du hast alles bestätigt.", NoticeRules.Sentence([Item("a", 1)], Now));
        Assert.Equal("Ein Aushang wartet auf deine Bestätigung, die Frist ist abgelaufen.", NoticeRules.Sentence([Item("a", 1, must: true, due: Now)], Now));
        Assert.Equal("Zwei Aushänge warten auf deine Bestätigung.", NoticeRules.Sentence([Item("a", 1, must: true), Item("b", 1, must: true)], Now));
    }

    // ---------- activities ----------

    private static AgentActivityDetailView Activity(string? createdBy = "me")
        => new()
        {
            Activity = new AgentActivity { Id = "a", Title = "Razzia", Kind = "Razzia", ActivityDate = Now, ContentHtml = "<p>Text</p>", CreatedById = createdBy },
            OwnerName = "Fuchs",
            Orgs = [new AgentActivityOrgRef { TargetType = "Faction", TargetId = "f", DisplayName = "Kartell" }],
        };

    [Fact]
    public void An_activity_is_changed_by_its_creator_or_the_leadership_and_never_by_a_reader()
    {
        ClaimsPrincipal mine = ClaimsPrincipalBuilder.Agent("me").WithRank(Rank.Trainee);
        ClaimsPrincipal other = ClaimsPrincipalBuilder.Agent("other").WithRank(Rank.Trainee);
        ClaimsPrincipal lead = ClaimsPrincipalBuilder.Agent("lead").WithRank(Rank.Director);
        ClaimsPrincipal demo = ClaimsPrincipalBuilder.Agent("me").WithRank(Rank.Director).AsDemo();

        Assert.True(ActivityRecord.MayManage(Activity(), mine));
        Assert.False(ActivityRecord.MayManage(Activity(), other));
        Assert.True(ActivityRecord.MayManage(Activity(), lead));
        Assert.False(ActivityRecord.MayManage(Activity(), demo));
    }

    [Fact]
    public void The_archive_filter_survives_its_address()
    {
        var filter = new ActivityFilter("Streife", "a1", new DateTime(2026, 11, 3), new DateTime(2026, 12, 1));
        var pairs = ActivityRecord.Pairs(filter).ToDictionary(p => p.Name, p => p.Value);

        Assert.Equal("2026-11-03", pairs["von"]);
        Assert.Equal(filter, new ActivityFilter(pairs["art"], pairs["ag"], ActivityRecord.Day(pairs["von"]), ActivityRecord.Day(pairs["bis"])));
        Assert.Null(ActivityRecord.Day("gestern"));
        Assert.Equal("art:Streife", FilterPresets.KeyOf(ActivityRecord.Presets(["Razzia", "Streife"]), new ActivityFilter("Streife")));
    }

    [Fact]
    public void A_report_is_split_into_its_first_sentence_and_the_rest()
    {
        Assert.Equal((null, null), ActivityRecord.Split(" "));
        Assert.Equal(("Kurz notiert", null), ActivityRecord.Split("Kurz notiert"));
        Assert.Equal(("Erster Satz.", "Zweiter Satz."), ActivityRecord.Split("Erster Satz. Zweiter Satz."));
        var (first, after) = ActivityRecord.Split(new string('a', 300) + ". Ende.");
        Assert.Null(first);
        Assert.StartsWith("aaa", after, StringComparison.Ordinal);
        Assert.Equal(("Ort: Grove Street", "Alles ruhig."), ActivityRecord.Split("Ort: Grove Street\nAlles ruhig."));
    }

    [Fact]
    public void An_activity_shows_report_organisations_and_facts()
    {
        var topics = ActivityRecord.Topics(Activity(), null, [new Tag { Name = "Hafen" }]);

        Assert.Equal(["Bericht", "Fraktionen und Gruppen", "Eckdaten"], topics.Select(t => t.Name));
        Assert.Equal("/aktivitaeten/a?tab=bericht", topics[0].Way!.Href);
        Assert.Equal("/fraktionen/f", Assert.Single(topics[1].Entries!).Href);
        Assert.Contains(topics[2].Entries!, e => e.Title == "Tags");
    }
}
