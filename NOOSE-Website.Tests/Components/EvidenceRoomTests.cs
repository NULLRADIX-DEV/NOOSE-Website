using System.Security.Claims;
using System.Text.Json;
using Bunit;
using Bunit.TestDoubles;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MudBlazor.Services;
using NOOSE_Website.Authorization;
using NOOSE_Website.Components.Evidence.Nr;
using NOOSE_Website.Components.Pages.Evidence;
using NOOSE_Website.Data.Entities.Evidence;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Evidence;
using NOOSE_Website.Models.Navigation;
using NOOSE_Website.Services;
using NSubstitute;

namespace NOOSE_Website.Tests.Components;

/// <summary>The evidence store as a room: which view opens, the names beside the picture and what each viewer may do.</summary>
public sealed class EvidenceRoomTests
{
    private static readonly ClaimsPrincipal Agent = ClaimsPrincipalBuilder.Agent("me").WithRank(Rank.SeniorSpecialAgent).Build();
    private static readonly ClaimsPrincipal Trainee = ClaimsPrincipalBuilder.Agent("me").WithRank(Rank.Trainee).Build();
    private static readonly ClaimsPrincipal Lead = ClaimsPrincipalBuilder.Agent("me").WithRank(Rank.Director).Build();
    private static readonly ClaimsPrincipal Reader = ClaimsPrincipalBuilder.Agent("me").WithRank(Rank.Director).AsTeamLead().Build();
    private static readonly ClaimsPrincipal Demo = ClaimsPrincipalBuilder.Agent(DemoIdentity.AgentId).WithRank(Rank.Director).AsDemo().Build();

    private static EvidenceItemDisplay Item(string id, string name, int onHand, string? category)
        => new(new EvidenceItem { Id = id, Name = name, Category = category }, onHand);

    private static readonly List<EvidenceItemDisplay> Stock =
        [Item("p", "Pistole", 3, "Waffen"), Item("m", "Messer", 1, "Waffen"), Item("f", "Funkgerät", 2, "Kommunikation"), Item("l", "Leere Kiste", 0, null)];

    private sealed class Stage : IAsyncDisposable
    {
        public BunitContext Context { get; } = new();
        public IEvidenceService Evidence { get; } = Substitute.For<IEvidenceService>();
        public INavPreferencesService Prefs { get; } = Substitute.For<INavPreferencesService>();
        public ShellPageState Shell { get; } = new();

        public Stage(int width = 1440, string? kept = null, params string[] policies)
        {
            Context.JSInterop.Mode = JSRuntimeMode.Loose;
            Context.ComponentFactories.AddStub<EvidenceStockList>();
            Context.ComponentFactories.AddStub<EvidenceLedgerList>();
            var viewport = Substitute.For<IBrowserViewportService>();
            viewport.GetCurrentBrowserWindowSizeAsync().Returns(new BrowserWindowSize { Width = width, Height = 900 });
            Context.Services.AddLogging();
            Context.Services.AddSingleton(Evidence);
            Context.Services.AddSingleton(Prefs);
            Context.Services.AddSingleton(viewport);
            Context.Services.AddSingleton(Substitute.For<IDialogService>());
            Context.Services.AddSingleton(Substitute.For<ISnackbar>());
            Context.AddAuthorization().SetAuthorized("me").SetPolicies(policies);
            // closes the list of services
            Context.SetRendererInfo(new RendererInfo("Server", isInteractive: true));
            Prefs.GetAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(new NavPreferences { EvidenceView = kept });
            Evidence.GetItemsAsync(Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(_ => Stock.ToList());
            Evidence.GetEntriesForItemAsync(Arg.Any<string>(), Arg.Any<ViewerScope>(), Arg.Any<CancellationToken>()).Returns(
            [
                new EvidenceEntryDisplay(new EvidenceEntry { Id = "e", CaseNumber = "FIB-ASS-1", Type = EvidenceEntryType.Deposit, Timestamp = DateTime.UtcNow },
                    "Otto Offen", "/personen/o", "Habicht", [new EvidenceLineDisplay("p", "Pistole", false, 3)]),
            ]);
        }

        public NavigationManager Nav => Context.Services.GetRequiredService<NavigationManager>();

        public IRenderedComponent<EvidencePage> Open(ClaimsPrincipal user, string address = "/asservatenkammer")
        {
            Nav.NavigateTo(address);
            var page = Context.Render<EvidencePage>(p => p
                .AddCascadingValue(Task.FromResult(new AuthenticationState(user)))
                .AddCascadingValue(Shell));
            page.WaitForAssertion(() => Assert.Empty(page.FindAll("[aria-busy='true']")), TimeSpan.FromSeconds(10));
            return page;
        }

        public ValueTask DisposeAsync() => Context.DisposeAsync();
    }

    private static List<string> Names(IRenderedComponent<EvidencePage> page)
        => page.FindAll(".kammerseite a.eintrag[data-regal] .t, .kammerseite a.eintrag[data-ding] .t").Select(t => t.TextContent).ToList();

    private static bool IsRoom(IRenderedComponent<EvidencePage> page) => page.FindAll("[data-kammer]").Count == 1;

    [Fact]
    public async Task The_page_opens_in_the_room_with_the_shelves_by_name()
    {
        await using var stage = new Stage();

        var page = stage.Open(Agent);

        Assert.True(IsRoom(page));
        Assert.True(stage.Shell.LargeStage);
        // the empty box has no shelf
        Assert.Equal(["Kommunikation", "Waffen"], Names(page));
        Assert.DoesNotContain("Leere Kiste", page.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_shapes_of_the_pictures_are_asked_for_only_when_there_are_pictures()
    {
        await using var without = new Stage();
        await using var with = new Stage();
        with.Evidence.GetItemsAsync(Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(_ =>
            [new EvidenceItemDisplay(new EvidenceItem { Id = "p", Name = "Pistole", Category = "Waffen", ImageFileName = "p.png" }, 1)]);

        Assert.False(without.Open(Agent).Find("[data-kammer]").HasAttribute("data-formen"));
        var room = with.Open(Agent);
        Assert.Equal("/dateien/asservate/formen", room.Find("[data-kammer]").GetAttribute("data-formen"));
        // no picture of a single item on the shelves
        Assert.DoesNotContain("/dateien/asservate/p", room.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_phone_and_an_agent_who_chose_it_get_the_list_first()
    {
        await using var phone = new Stage(width: 390);
        await using var chosen = new Stage(kept: NavPreferences.EvidenceListView);

        Assert.False(IsRoom(phone.Open(Agent)));
        Assert.False(IsRoom(chosen.Open(Agent)));
        Assert.True(IsRoom(phone.Open(Agent, "/asservatenkammer?ansicht=raum")));
    }

    [Fact]
    public async Task The_button_changes_the_view_and_the_app_remembers_it()
    {
        await using var stage = new Stage();
        var page = stage.Open(Agent);

        await page.FindAll(".netz-griffe button").First(b => b.TextContent == "Als Liste").ClickAsync(new MouseEventArgs());

        await stage.Prefs.Received(1).SetEvidenceViewAsync("me", true, Arg.Any<CancellationToken>());
        Assert.EndsWith("/asservatenkammer?ansicht=liste", stage.Nav.Uri, StringComparison.Ordinal);
        page.WaitForAssertion(() => Assert.False(IsRoom(page)));

        var back = page.FindComponent<Stub<EvidenceStockList>>().Instance.Parameters.Get(l => l.ToRoom);
        await page.InvokeAsync(() => back.InvokeAsync());

        await stage.Prefs.Received(1).SetEvidenceViewAsync("me", false, Arg.Any<CancellationToken>());
        page.WaitForAssertion(() => Assert.True(IsRoom(page)));
    }

    [Fact]
    public async Task On_a_phone_a_tap_changes_nothing_for_the_desk()
    {
        await using var stage = new Stage(width: 390);
        var page = stage.Open(Agent);

        await page.InvokeAsync(() => page.FindComponent<Stub<EvidenceStockList>>().Instance.Parameters.Get(l => l.ToRoom).InvokeAsync());

        page.WaitForAssertion(() => Assert.True(IsRoom(page)));
        await stage.Prefs.DidNotReceiveWithAnyArgs().SetEvidenceViewAsync(default!, default, default);
    }

    [Fact]
    public async Task Shelf_and_item_stand_in_the_address_and_every_step_has_a_way_back()
    {
        await using var stage = new Stage();
        var page = stage.Open(Agent);

        var shelf = page.Find("a[data-regal='Waffen']").GetAttribute("href")!;
        await page.InvokeAsync(() => stage.Nav.NavigateTo(shelf));
        page.WaitForAssertion(() => Assert.Equal(["Messer", "Pistole"], Names(page)));
        Assert.Equal("Waffen", page.Find("h1").TextContent);
        Assert.Equal("/asservatenkammer?ansicht=raum", page.Find("[data-kammer-zurueck]").GetAttribute("href"));

        await page.InvokeAsync(() => stage.Nav.NavigateTo(page.Find("a[data-ding='p']").GetAttribute("href")!));
        page.WaitForAssertion(() => Assert.Contains("Otto Offen", page.Find(".fakten").TextContent, StringComparison.Ordinal));
        Assert.Equal("Pistole", page.Find("h1").TextContent);
        Assert.Equal(shelf, page.Find("[data-kammer-zurueck]").GetAttribute("href"));
        using var state = JsonDocument.Parse(page.Find("[data-kammer]").GetAttribute("data-stand")!);
        Assert.Equal("p", state.RootElement.GetProperty("ding").GetString());

        // the whole walk reads the stock once and the moves of the item once
        await stage.Evidence.Received(1).GetItemsAsync(Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
        await stage.Evidence.Received(1).GetEntriesForItemAsync("p", Arg.Any<ViewerScope>(), Arg.Any<CancellationToken>());
        await stage.Evidence.DidNotReceiveWithAnyArgs().GetEntriesAsync(default, default, default, default, default);
    }

    [Fact]
    public async Task A_search_lists_the_hits_of_every_shelf_and_marks_them_in_the_picture()
    {
        await using var stage = new Stage();
        var page = stage.Open(Agent);

        await page.Find("#q").InputAsync(new ChangeEventArgs { Value = "e" });

        page.WaitForAssertion(() => Assert.Equal(["Funkgerät", "Messer", "Pistole"], Names(page)), TimeSpan.FromSeconds(10));
        Assert.Contains("\"treffer\":[\"f\",\"m\",\"p\"]", page.Find("[data-kammer]").GetAttribute("data-stand"), StringComparison.Ordinal);
        await stage.Evidence.Received(1).GetItemsAsync(Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_link_to_an_item_that_ran_out_still_opens_its_shelf()
    {
        await using var stage = new Stage();

        var page = stage.Open(Agent, "/asservatenkammer?gegenstand=l");

        Assert.Equal("Leere Kiste", page.Find("h1").TextContent);
        Assert.Contains("leere=1", page.Find("[data-kammer-zurueck]").GetAttribute("href"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Only_who_may_write_is_offered_a_booking()
    {
        const string item = "/asservatenkammer?regal=Waffen&gegenstand=p";
        await using var agent = new Stage();
        await using var trainee = new Stage();
        // their rank passes the policies, the right to write is what they lack
        await using var reader = new Stage(policies: [Policies.LeadershipPage, Policies.Leadership]);
        await using var demo = new Stage(policies: [Policies.LeadershipPage, Policies.Leadership]);
        await using var lead = new Stage(policies: [Policies.LeadershipPage, Policies.Leadership]);

        string Offered(Stage stage, ClaimsPrincipal user)
            => string.Join('|', stage.Open(user, item).FindAll(".kammerseite .taten a, .netz-griffe a, .netz-griffe button").Select(a => a.TextContent.Trim()));

        Assert.Contains("Ein- oder auslagern", Offered(agent, Agent), StringComparison.Ordinal);
        var beginner = Offered(trainee, Trainee);
        Assert.Contains("Einlagern", beginner, StringComparison.Ordinal);
        Assert.DoesNotContain("auslagern", beginner, StringComparison.Ordinal);
        foreach (var offered in new[] { Offered(reader, Reader), Offered(demo, Demo) })
        {
            Assert.DoesNotContain("lagern", offered, StringComparison.Ordinal);
            Assert.DoesNotContain("Neuer Eintrag", offered, StringComparison.Ordinal);
            Assert.DoesNotContain("räumen", offered, StringComparison.Ordinal);
            Assert.DoesNotContain("Bearbeiten", offered, StringComparison.Ordinal);
            Assert.Contains("Akte öffnen", offered, StringComparison.Ordinal);
        }
        var all = Offered(lead, Lead);
        Assert.Contains("Bearbeiten", all, StringComparison.Ordinal);
        Assert.Contains("„Waffen“ räumen", all, StringComparison.Ordinal);
        Assert.Contains("Neuer Gegenstand", all, StringComparison.Ordinal);
    }

    // a partner never gets this far
    [Fact]
    public void The_page_is_for_internal_agents_only()
        => Assert.Contains(typeof(EvidencePage).GetCustomAttributes(typeof(AuthorizeAttribute), true).Cast<AuthorizeAttribute>(),
            a => a.Policy == Policies.InternalAgent);
}
