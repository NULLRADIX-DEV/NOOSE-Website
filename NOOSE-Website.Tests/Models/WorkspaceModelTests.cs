using NOOSE_Website.Data.Entities.Administration;
using NOOSE_Website.Models.Administration;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Recruiting;
using NOOSE_Website.Models.Workspace;
using NOOSE_Website.Navigation;
using NOOSE_Website.Services.Administration;

namespace NOOSE_Website.Tests.Models;

/// <summary>What the pages of the Administration say, and what they keep to themselves.</summary>
public sealed class WorkspaceModelTests
{
    private static readonly DateTime Now = new(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc);

    // ---------- side list ----------

    [Fact]
    public void Every_section_is_one_click_or_two_away_and_marked_once()
    {
        foreach (var section in AdministrationSections.All)
        {
            var blocks = WorkspaceSide.Blocks(section.Slug, 3);

            Assert.Equal(2, blocks.Count);
            var current = Assert.Single(blocks.SelectMany(b => b.Links), l => l.Current);
            Assert.Equal(AdministrationSections.Route(section), current.Href);
            var groups = AdministrationSections.All.Select(s => s.Group).Distinct().Count();
            Assert.Equal(groups - 1, blocks[1].Links.Count);
            Assert.True(blocks.Sum(b => b.Links.Count) > 5, section.Slug);
        }
    }

    [Fact]
    public void Only_the_chat_carries_a_number()
    {
        var links = WorkspaceSide.Blocks(string.Empty, 3).SelectMany(b => b.Links).Where(l => l.Count is not null);

        Assert.Equal(AdministrationSections.Route(AdministrationChatRules.Slug), Assert.Single(links).Href);
        Assert.DoesNotContain(WorkspaceSide.Blocks(string.Empty, 0).SelectMany(b => b.Links), l => l.Count is not null);
        Assert.DoesNotContain(WorkspaceSide.Blocks("gibt-es-nicht", 0).SelectMany(b => b.Links), l => l.Current);
    }

    [Fact]
    public void Every_section_asks_a_question_of_its_own()
        => Assert.All(AdministrationSections.All, s =>
        {
            Assert.EndsWith("?", WorkspaceWords.Question(s.Slug), StringComparison.Ordinal);
            Assert.NotEqual(WorkspaceWords.Question("gibt-es-nicht"), WorkspaceWords.Question(s.Slug));
        });

    // ---------- start ----------

    [Fact]
    public void The_start_names_what_presses_first()
    {
        AdministrationOverviewCard[] cards =
        [
            new("befoerderungen", "Beförderungen", 2, 0, "offen"), new("versetzungen", "Versetzungen", 0, 0, null), new("parlament", "Parlament", 1, 1, "offen · 1 überfällig"),
        ];

        var waiting = WorkspaceStart.Waiting(cards);

        Assert.Equal(["parlament", "befoerderungen"], waiting.Select(c => c.Slug));
        Assert.Equal("versetzungen", Assert.Single(WorkspaceStart.Done(cards)).Slug);
        Assert.Equal("Drei Sachen warten, eine davon drängt.", WorkspaceStart.Sentence(cards));
        Assert.Equal("offen, 1 überfällig", WorkspaceStart.Entries(waiting)[0].Sub);
        Assert.Equal("Nichts. Alles ist erledigt.", WorkspaceStart.Sentence([cards[1]]));
    }

    // ---------- proceedings ----------

    private static DisciplinaryProceeding Proceeding(DisciplinaryStatus status) => new()
    {
        Id = "d1", CaseNumber = "DV-1", AgentId = "a1", Status = status, Grounds = "Anlass", Facts = "Sachverhalt", Reasoning = "Begründung", RightsNotice = "Belehrung",
        OpenedAt = Now.AddDays(-9), ClosedAt = DisciplinaryRules.IsClosed(status) ? Now : null,
    };

    [Fact]
    public void The_accused_reads_the_outcome_but_neither_the_grounds_nor_the_other_parts()
    {
        var row = Proceeding(DisciplinaryStatus.Decided);

        Assert.Equal(["Sachverhalt", "Begründung", "Belehrung"], ProceedingPage.Texts(row, own: true).Select(t => t.Name));
        Assert.Equal(["Anlass", "Sachverhalt", "Begründung", "Belehrung"], ProceedingPage.Texts(row, own: false).Select(t => t.Name));
        Assert.Equal(ProceedingPage.Overview, Assert.Single(ProceedingPage.Sections(row, own: true)).Slug);
        Assert.Equal(6, ProceedingPage.Sections(row, own: false).Count);
    }

    [Theory]
    [InlineData(DisciplinaryStatus.Open)]
    [InlineData(DisciplinaryStatus.Suspended)]
    [InlineData(DisciplinaryStatus.Discontinued)]
    public void The_notice_belongs_to_a_decision(DisciplinaryStatus status)
        => Assert.DoesNotContain(ProceedingPage.Texts(Proceeding(status), own: false), t => t.Name == "Belehrung");

    [Fact]
    public void A_row_says_nothing_of_the_grounds()
    {
        var view = WorkspaceRows.Proceeding(new DisciplinaryRow("d1", "DV-1", "a1", "Marder", DisciplinaryStatus.Open, false, true, Now, null, null));

        Assert.Equal("Suspendiert", view.Status);
        Assert.DoesNotContain("Anlass", view.ToString(), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(", .", view.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void One_step_of_a_running_proceeding_is_now_and_a_closed_one_has_none()
    {
        Assert.Equal(CourseState.Now, Assert.Single(ProceedingPage.Course(Proceeding(DisciplinaryStatus.Open)), s => s.State == CourseState.Now).State);
        Assert.All(ProceedingPage.Course(Proceeding(DisciplinaryStatus.Discontinued)), s => Assert.Equal(CourseState.Done, s.State));
        Assert.Equal("Eingestellt", ProceedingPage.Course(Proceeding(DisciplinaryStatus.Discontinued))[^1].Name);
    }

    // ---------- parliament ----------

    private static ParliamentaryInquiry Inquiry(ParliamentaryInquiryStatus status, int days) => new()
    {
        Id = "p1", CaseNumber = "PA-1", Title = "Hafen", Question = "Wie viele?", SubmitterName = "Weber", Status = status, ReceivedAt = Now.AddDays(-5), DueAt = Now.AddDays(days),
    };

    [Fact]
    public void Parliament_never_reads_who_works_on_it()
    {
        var view = new ParliamentView(Inquiry(ParliamentaryInquiryStatus.InProgress, 4), "Falke", false);

        Assert.DoesNotContain(InquiryPage.Facts(view, partner: true, Now), f => f.Value == "Falke");
        Assert.Contains(InquiryPage.Facts(view, partner: false, Now), f => f.Value == "Falke");
        Assert.Equal([InquiryPage.Overview, InquiryPage.List], InquiryPage.Sections("p1", partner: true).Select(s => s.Slug));

        var row = new ParliamentRow("p1", "PA-1", "Hafen", ParliamentaryInquiryStatus.InProgress, Now, Now.AddDays(4), "Weber", "Falke", null, false);
        Assert.DoesNotContain("Falke", WorkspaceRows.Inquiry(row, partner: true, Now).Preview!.ToString(), StringComparison.Ordinal);
        Assert.StartsWith("/parlament/", WorkspaceRows.Inquiry(row, partner: true, Now).Href, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(4, "Bis zur Frist bleiben vier Tage.")]
    [InlineData(1, "Die Frist endet morgen.")]
    [InlineData(-1, "Die Frist ist seit einem Tag überschritten.")]
    [InlineData(-3, "Die Frist ist seit drei Tagen überschritten.")]
    public void The_deadline_is_said_in_days(int days, string words)
        => Assert.Equal(words, InquiryPage.Sentence(Inquiry(ParliamentaryInquiryStatus.InProgress, days), partner: false, Now));

    [Theory]
    [InlineData(1, 0, "Eine Anfrage ist offen, in der Frist.")]
    [InlineData(1, 1, "Eine Anfrage ist offen, über der Frist.")]
    [InlineData(3, 1, "Drei Anfragen sind offen, eine davon über der Frist.")]
    [InlineData(2, 2, "Zwei Anfragen sind offen, alle über der Frist.")]
    public void The_list_of_inquiries_counts_what_is_late(int open, int late, string words)
        => Assert.Equal(words, WorkspaceRows.InquirySentence(Enumerable.Range(0, open)
            .Select(i => new ParliamentRow($"p{i}", "PA", "Hafen", ParliamentaryInquiryStatus.Received, Now, Now, null, null, null, i < late)).ToList()));

    // ---------- transfers ----------

    [Fact]
    public void Requests_and_changes_stand_in_one_list_with_ids_of_their_own()
    {
        var request = new TransferRow("t1", "a1", "Eule", null, Division.Hrt, "Weil", TransferRequestStatus.Open, "Luchs", Now, null, null, null, null, null, null, "a2");
        var lines = WorkspaceRows.Transfers([request], [new TransferHistoryRow("a3", "Dachs", null, Division.Id, Now, null)]);

        Assert.Equal(2, lines.Select(l => l.Id).Distinct().Count());
        Assert.Contains("antrag=t1", WorkspaceRows.Transfer(lines.Single(l => l.Request is not null)).Href, StringComparison.Ordinal);
        Assert.DoesNotContain("antrag=", WorkspaceRows.Transfer(lines.Single(l => l.Move is not null)).Href, StringComparison.Ordinal);
        Assert.Equal("Ein Antrag wartet, zuerst auf die Anhörung.", WorkspaceRows.TransferSentence(lines));
    }
}
