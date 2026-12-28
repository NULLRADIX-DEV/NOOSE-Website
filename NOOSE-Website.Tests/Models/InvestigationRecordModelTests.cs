using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Investigations;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Models;

/// <summary>Sections, sentence, list rules and the cover sheet of the investigation pages.</summary>
public sealed class InvestigationRecordModelTests
{
    private static InvestigationDetail Detail(InvestigationStatus status, params string[] accused) => new()
    {
        Id = "e1",
        CaseNumber = "FIB-ER-2026-0001",
        Title = "Akte",
        Status = status,
        Access = InvestigationAccessView.None,
        People = accused.Select((n, i) => new InvestigationPersonView($"p{i}", n, null, null, null, "Beschuldigter",
            InvestigationPersonStatus.Listed, null)).ToList(),
    };

    private static InvestigationListItem Row(string title, InvestigationKind kind, InvestigationStatus status) => new(
        title, $"FIB-ER-2026-{title}", title, status, null, null, null, new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc), [], 1, kind);

    [Fact]
    public void The_sentence_names_the_stage_and_the_accused()
    {
        Assert.Equal("Die Ermittlung läuft.", InvestigationRecord.Sentence(Detail(InvestigationStatus.Investigating)));
        Assert.Equal("Anklage ist erhoben gegen A und B.", InvestigationRecord.Sentence(Detail(InvestigationStatus.Indicted, "A", "B")));
    }

    [Fact]
    public void A_viewer_without_rights_gets_no_tab_section()
    {
        var links = InvestigationSections.For(Detail(InvestigationStatus.Investigating));

        Assert.Equal(["alle-akten", "", "suche"], links.Select(l => l.Slug));
        Assert.Equal(string.Empty, InvestigationSections.Find(links, "beweismittel").Slug);
        Assert.Equal(string.Empty, InvestigationSections.Find(links, null).Slug);
    }

    [Fact]
    public void The_list_filters_by_kind_stage_and_search()
    {
        var running = Row("Eins", InvestigationKind.Investigation, InvestigationStatus.Trial);
        var closed = Row("Zwei", InvestigationKind.Investigation, InvestigationStatus.Closed);
        var other = Row("Drei", InvestigationKind.Infiltration, InvestigationStatus.Investigating);
        var filter = new InvestigationListFilter();

        Assert.True(InvestigationListRules.Matches(running, filter, null));
        Assert.False(InvestigationListRules.Matches(closed, filter, null));
        Assert.False(InvestigationListRules.Matches(other, filter, null));
        Assert.True(InvestigationListRules.Matches(closed, filter with { Status = InvestigationListRules.All }, "zwei"));
        Assert.Equal(["Drei", "Eins", "Zwei"], InvestigationListRules.Ordered([running, closed, other], "name").Select(r => r.Title));
        Assert.Equal(InvestigationListRules.Running, InvestigationListRules.KnownStatus("nichts"));
    }

    [Fact]
    public void A_rebase_keeps_own_edits_and_names_the_conflicts()
    {
        var loaded = InvestigationCover.Empty(InvestigationKind.Infiltration, null) with { Title = "Alt" };
        var mine = loaded with { Title = "Meins" };
        var fresh = loaded with { Title = "Fremd", SidCaseNumber = "IR-1" };

        var (merged, conflicts) = InvestigationCover.Rebase(mine, loaded, fresh);

        Assert.Equal("Meins", merged.Title);
        Assert.Equal("IR-1", merged.SidCaseNumber);
        Assert.Equal(InvestigationKind.Infiltration, merged.Kind);
        Assert.Equal("Titel", Assert.Single(conflicts));
        Assert.Equal(InvestigationKind.Infiltration, merged.ToInput().Kind);
    }
}
