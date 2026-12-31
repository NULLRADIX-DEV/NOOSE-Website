using System.Security.Claims;
using System.Text.Json;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using NOOSE_Website.Components.Common.Shared;
using NOOSE_Website.Components.Pages.Graph;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Graph;
using NOOSE_Website.Services;
using NSubstitute;

namespace NOOSE_Website.Tests.Components;

/// <summary>The page of the net: what it asks for, what it believes the picture and what each viewer gets.</summary>
public sealed class RelationGraphTests
{
    private static readonly ClaimsPrincipal Writer = ClaimsPrincipalBuilder.Agent("me").WithRank(Rank.SpecialAgent).Build();
    private static readonly ClaimsPrincipal Reader = ClaimsPrincipalBuilder.Agent("me").WithRank(Rank.Director).AsTeamLead().Build();

    private static readonly GraphData Pair = new(
        [
            new("Person:m", "Person", "Milo Varga", "P-1", "/personen/m", 0, false, null, 1),
            new("Person:d", "Person", "Dante Okafor", "P-2", "/personen/d", 0, false, null, 1, IsFocus: true),
        ],
        [new("Person:d", "Person:m", "Partner", LinkKind.Alliance, false)], false);

    private sealed class Stage : IAsyncDisposable
    {
        public BunitContext Context { get; } = new();
        public IGraphService Graph { get; } = Substitute.For<IGraphService>();
        public IGraphCanvasLayoutService Views { get; } = Substitute.For<IGraphCanvasLayoutService>();
        public IDialogService Dialogs { get; } = Substitute.For<IDialogService>();
        public ShellPageState Shell { get; } = new();

        public Stage(GraphData data)
        {
            Context.JSInterop.Mode = JSRuntimeMode.Loose;
            Context.ComponentFactories.AddStub<QuickRecordPicker>();
            Context.Services.AddLogging();
            Context.Services.AddSingleton(Graph);
            Context.Services.AddSingleton(Views);
            Context.Services.AddSingleton(Dialogs);
            Context.Services.AddSingleton(Substitute.For<ISnackbar>());
            // locks service registration
            Context.SetRendererInfo(new RendererInfo("Server", isInteractive: true));
            Graph.GetGraphAsync(Arg.Any<GraphQuery>(), Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(data);
            Views.GetForAgentAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns([]);
        }

        public IRenderedComponent<RelationGraph> Open(ClaimsPrincipal user, string address = "/graph")
        {
            Context.Services.GetRequiredService<NavigationManager>().NavigateTo(address);
            var page = Context.Render<RelationGraph>(p => p
                .AddCascadingValue(Task.FromResult(new AuthenticationState(user)))
                .AddCascadingValue(Shell));
            page.WaitForAssertion(() => Assert.Null(page.Find(".netzseite").GetAttribute("aria-busy")));
            return page;
        }

        public ValueTask DisposeAsync() => Context.DisposeAsync();
    }

    private static Task SayAsync(IRenderedComponent<RelationGraph> page, string words)
        => page.Find("[data-netz-ruf]").ChangeAsync(new ChangeEventArgs { Value = words });

    [Fact]
    public async Task A_link_from_a_record_opens_its_surroundings_with_one_question_to_the_service()
    {
        await using var stage = new Stage(Pair);

        var page = stage.Open(Writer, "/graph?typ=Person&id=d");

        await stage.Graph.Received(1).GetGraphAsync(
            Arg.Is<GraphQuery>(q => q.FocusType == "Person" && q.FocusId == "d" && q.MarkId == "d" && q.Depth == 2), Writer, Arg.Any<CancellationToken>());
        Assert.Equal("Eine Akte im Umfeld von Dante Okafor: Milo Varga.", page.Find(".kern").TextContent);
        Assert.Equal(["Person:d", "Person:m"], page.FindAll("[data-knoten]").Select(r => r.GetAttribute("data-knoten")));
        Assert.True(stage.Shell.LargeStage);
    }

    [Fact]
    public async Task Without_a_link_the_whole_net_is_shown()
    {
        await using var stage = new Stage(Pair);

        stage.Open(Writer);

        await stage.Graph.Received(1).GetGraphAsync(Arg.Is<GraphQuery>(q => q.FocusType == null && q.MarkId == null), Writer, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_picked_record_shows_its_preview_and_the_same_again_closes_it()
    {
        await using var stage = new Stage(Pair);
        var page = stage.Open(Reader);

        await page.Find("[data-knoten='Person:m']").ClickAsync(new MouseEventArgs { Detail = 1 });

        Assert.Equal("Milo Varga", page.Find(".netz-tafel h2").TextContent);
        Assert.Equal("/personen/m", page.Find(".netz-tafel a.knopf").GetAttribute("href"));
        using (var said = JsonDocument.Parse(page.Find("[data-stand]").GetAttribute("data-stand")!))
        {
            Assert.Equal("Person:m", said.RootElement.GetProperty("wahl").GetString());
        }

        await SayAsync(page, "wahl Person:m");
        Assert.Empty(page.FindAll(".netz-tafel"));
    }

    [Fact]
    public async Task The_page_believes_only_records_of_its_own_net()
    {
        await using var stage = new Stage(Pair);
        var page = stage.Open(Writer);
        var here = stage.Context.Services.GetRequiredService<NavigationManager>().Uri;

        foreach (var words in new[] { "wahl Person:geheim", "akte Person:geheim", "faden [\"Person:m\",\"Person:geheim\"]", "faden kaputt", "" })
        {
            await SayAsync(page, words);
        }

        Assert.Empty(page.FindAll(".netz-tafel"));
        Assert.Equal(here, stage.Context.Services.GetRequiredService<NavigationManager>().Uri);
        Assert.Empty(stage.Dialogs.ReceivedCalls());

        await SayAsync(page, "akte Person:m");
        Assert.EndsWith("/personen/m", stage.Context.Services.GetRequiredService<NavigationManager>().Uri);
    }

    [Fact]
    public async Task Who_only_reads_gets_no_way_to_link_or_to_store()
    {
        await using var stage = new Stage(Pair);

        var page = stage.Open(Reader);
        await SayAsync(page, "faden [\"Person:m\",\"Person:d\"]");
        await SayAsync(page, "merken {}");

        var tools = page.FindAll(".netz-griffe button").Select(b => b.TextContent.Trim()).ToList();
        Assert.DoesNotContain("Verknüpfen", tools);
        Assert.DoesNotContain("Ansicht speichern", tools);
        Assert.Contains("Als Bild speichern", tools);
        Assert.Contains("Weg finden", tools);
        Assert.Empty(stage.Dialogs.ReceivedCalls());
    }

    [Fact]
    public async Task Who_writes_links_two_records_one_after_the_other()
    {
        await using var stage = new Stage(Pair);
        var page = stage.Open(Writer);

        await page.FindAll(".netz-griffe button").Single(b => b.TextContent.Trim() == "Verknüpfen").ClickAsync(new MouseEventArgs());
        Assert.Equal("Wen willst du verknüpfen?", page.Find(".netz-tafel h2").TextContent);

        await SayAsync(page, "wahl Person:m");
        Assert.Equal("Milo Varga", page.Find(".netz-tafel h2").TextContent);
    }

    [Fact]
    public async Task A_view_keeps_the_places_of_its_own_records_only()
    {
        await using var stage = new Stage(Pair);
        var page = stage.Open(Writer);

        await SayAsync(page, "merken {\"Person:m\":{\"x\":5,\"y\":-6},\"Person:geheim\":{\"x\":1,\"y\":2}}");

        var asked = Assert.Single(stage.Dialogs.ReceivedCalls()).GetArguments().OfType<DialogParameters>().Single();
        var payload = asked.Get<string>("Payload");
        Assert.Contains("\"Person:m\":{\"x\":5,\"y\":-6}", payload);
        Assert.DoesNotContain("geheim", payload);
    }

    [Fact]
    public async Task A_drawing_that_does_not_load_says_so_and_can_be_tried_again()
    {
        await using var stage = new Stage(Pair);
        var page = stage.Open(Reader);

        await SayAsync(page, "fehlt ");
        Assert.Equal("Das Netz ließ sich nicht laden.", page.Find(".kern").TextContent);
        Assert.Null(page.Find(".netzseite").GetAttribute("data-netz"));

        await page.Find(".netzseite .taten .knopf").ClickAsync(new MouseEventArgs());
        page.WaitForAssertion(() => Assert.NotNull(page.Find(".netzseite").GetAttribute("data-netz")));
    }

    [Fact]
    public async Task A_kept_view_brings_back_its_choices_and_places()
    {
        await using var stage = new Stage(Pair);
        var stored = GraphViewPayload.Wrap("""{"Person:m":{"x":321,"y":-45}}""", new GraphViewState(FocusMode: true, FocusType: "Person", FocusId: "d", Depth: 3, Kind: "Konflikt"));
        stage.Views.GetForAgentAsync("me", Arg.Any<CancellationToken>()).Returns([new GraphCanvasLayout { Id = "v", AgentId = "me", Name = "Meine", LayoutJson = stored }]);
        var page = stage.Open(Reader);

        await page.FindAll(".netz-griffe button").Single(b => b.TextContent.Trim() == "Meine").ClickAsync(new MouseEventArgs());

        await stage.Graph.Received(1).GetGraphAsync(
            Arg.Is<GraphQuery>(q => q.FocusId == "d" && q.Depth == 3 && q.KindFilter == LinkKind.Conflict), Reader, Arg.Any<CancellationToken>());
        Assert.Contains("321,-45", page.Find("[data-netz]").GetAttribute("data-netz"));
        Assert.Contains("\"frei\":true", page.Find("[data-stand]").GetAttribute("data-stand"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_thread_to_a_record_the_viewer_may_not_see_leaves_neither_name_nor_count_nor_gap(bool partner)
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.People.Add(Seed.Person("a", "Anna"));
            db.People.Add(Seed.Person("b", "Berta"));
            db.People.Add(Seed.Person("c", "Clara"));
            db.People.Add(Seed.Person("s", "Sperber", p => p.SecrecyLevel = DocumentClassification.Leadership));
            db.Links.Add(new Link { SourceType = nameof(Person), SourceId = "a", TargetType = nameof(Person), TargetId = "b" });
            db.Links.Add(new Link { SourceType = nameof(Person), SourceId = "a", TargetType = nameof(Person), TargetId = "s" });
            db.Links.Add(new Link { SourceType = nameof(Person), SourceId = "c", TargetType = nameof(Person), TargetId = "s" });
            if (partner)
            {
                db.PartnerAgencyProfiles.Add(new PartnerAgencyProfile { Agency = PartnerAgency.DoJ, Features = PartnerFeature.Graph });
                foreach (var id in new[] { "a", "b", "c" })
                {
                    db.PartnerShares.Add(new PartnerShare { EntityType = nameof(Person), EntityId = id, Agency = PartnerAgency.DoJ });
                }
            }
            db.SaveChanges();
        }
        var viewer = partner
            ? ClaimsPrincipalBuilder.Agent("partner").AsPartner(PartnerAgency.DoJ, PartnerRank.Member).Build()
            : ClaimsPrincipalBuilder.Agent("junior").WithRank(Rank.Trainee).Build();

        var net = GraphPicture.Net(await new GraphService(ctx.Factory).GetGraphAsync(new GraphQuery(), viewer));

        Assert.Equal(["Anna", "Berta"], net.Nodes.Select(n => n.Designation));
        Assert.All(net.Nodes, n => Assert.Equal(1, n.Degree));
        var drawn = net.ToAttribute() + net.Keep("{\"Person:s\":{\"x\":1,\"y\":2},\"Person:a\":{\"x\":3,\"y\":4}}") + GraphWords.Whole(net);
        Assert.DoesNotContain("Sperber", drawn);
        Assert.DoesNotContain("Person:s", drawn);
        Assert.DoesNotContain("Clara", drawn);
        Assert.StartsWith("Zwei Akten", GraphWords.Whole(net));
    }
}
