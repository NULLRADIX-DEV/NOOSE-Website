using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Services.Lists;

namespace NOOSE_Website.Tests.Models;

/// <summary>Groups, presets, figures and wording of the operation list.</summary>
public sealed class OperationListTests
{
    private static readonly DateTime Now = new(2026, 12, 27, 11, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Groups_are_now_and_next_then_past()
    {
        Assert.Equal("Jetzt und als Nächstes", OperationGroups.Of(OperationStatus.Planned));
        Assert.Equal("Jetzt und als Nächstes", OperationGroups.Of(OperationStatus.Running));
        Assert.Equal("Vorbei", OperationGroups.Of(OperationStatus.Completed));
        Assert.Equal("Vorbei", OperationGroups.Of(OperationStatus.Aborted));
        foreach (var order in OperationListOrders.All)
        {
            var first = OperationListOrders.Sorts(order.Key)[0];
            Assert.Equal(("phase", false), (first.Key, first.Descending));
        }
    }

    [Fact]
    public void Every_known_operation_type_has_a_figure()
        => Assert.All(new[] { "Razzia", "Observation", "Infiltration", "Geiselrettung", "Verfolgung" },
            type => Assert.NotEqual("lupe", OperationScenes.For(type).Kind));

    // template names, demo data, compounds and spellings
    [Theory]
    [InlineData("Razzia", "tuer")]
    [InlineData("Observation", "auge")]
    [InlineData("Infiltration", "maske")]
    [InlineData("Geiselrettung", "schild")]
    [InlineData("Verfolgung", "ding")]
    [InlineData("Zugriff", "tuer")]
    [InlineData("Durchsuchung", "tuer")]
    [InlineData("Festnahme", "tuer")]
    [InlineData("Verdeckte Ermittlung", "maske")]
    [InlineData("Objektschutz", "schild")]
    [InlineData("Hausdurchsuchung", "tuer")]
    [InlineData("Fahrzeugkontrolle", "ding")]
    [InlineData("STÜRMUNG", "tuer")]
    [InlineData("Sturmung", "tuer")]
    [InlineData("Ueberwachung", "auge")]
    [InlineData(" aufklärung ", "auge")]
    [InlineData("Gewalt", "lupe")]
    [InlineData("Schmuggel", "lupe")]
    [InlineData("Treffen", "lupe")]
    [InlineData("", "lupe")]
    [InlineData(null, "lupe")]
    public void Every_type_has_a_figure(string? type, string kind)
        => Assert.Equal(kind, OperationScenes.For(type).Kind);

    [Fact]
    public void Every_preset_is_recognised_and_partners_get_no_own_ones()
    {
        foreach (var preset in OperationListPresets.For(false))
        {
            Assert.Equal(preset.Key, OperationListPresets.KeyOf(preset.Filter, false));
        }
        Assert.DoesNotContain(OperationListPresets.For(true), p => p.Key == "meine");
        Assert.Null(OperationListPresets.KeyOf(new(Status: OperationStatus.Planned), false));
    }

    [Fact]
    public void Only_the_default_filter_searches_the_archive()
    {
        var search = new ListRequest(0, 50, [], "kai");

        Assert.Equal(ArchiveFilter.Including, new OperationListFilter().Query(search, "me").Archive);
        Assert.Equal(ArchiveFilter.Active, new OperationListFilter(Phase: OperationPhase.Open).Query(search, "me").Archive);
        Assert.Equal(ArchiveFilter.Active, new OperationListFilter().Query(OperationListOrders.FirstRequest(), "me").Archive);
    }

    [Fact]
    public void Own_operations_without_an_agent_find_nothing()
    {
        Assert.Equal("me", new OperationListFilter(Mine: true).Query(OperationListOrders.FirstRequest(), "me").MineAgentId);
        Assert.Equal(string.Empty, new OperationListFilter(Mine: true).Query(OperationListOrders.FirstRequest(), null).MineAgentId);
        Assert.Null(new OperationListFilter().Query(OperationListOrders.FirstRequest(), "me").MineAgentId);
    }

    [Fact]
    public void The_detailed_filter_round_trips_every_filter()
    {
        var filter = new OperationListFilter(OperationPhase.Closed, true, OperationStatus.Aborted, Classification.ReviewCase,
            RecencyLevel.Stale, ArchiveFilter.Only, DocumentClassification.Sap);

        Assert.Equal(filter, OperationFilterDraft.From(filter).ToFilter(false));
        Assert.Equal(new OperationListFilter(), OperationFilterDraft.From(new()).ToFilter(false));
        Assert.False(OperationFilterDraft.From(filter).ToFilter(true).Mine);
    }

    [Fact]
    public void The_row_says_when()
    {
        var tomorrow = Now.AddDays(1);
        var clock = tomorrow.ToLocalTime().ToString("HH:mm");

        Assert.Equal($"Morgen, {clock} Uhr", OperationWording.When(OperationStatus.Planned, tomorrow, Now));
        Assert.Equal("Seit gestern", OperationWording.When(OperationStatus.Running, Now.AddDays(-1), Now));
        Assert.Equal("Am 19.\u00a0Dezember", OperationWording.When(OperationStatus.Completed, Now.AddDays(-8), Now));
        Assert.Equal("Noch offen", OperationWording.When(OperationStatus.Planned, null, Now));
    }
}
