using System.Security.Claims;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MudBlazor.Services;
using NOOSE_Website.Authorization;
using NOOSE_Website.Components.Common.Nr;
using NOOSE_Website.Components.Common.Shared;
using NOOSE_Website.Components.Layout;
using NOOSE_Website.Components.Layout.Shell;
using NOOSE_Website.Components.Pages.People.Shared;
using NOOSE_Website.Data.Entities;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Infrastructure.Chat;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Operations;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Public;
using NSubstitute;
using Tag = NOOSE_Website.Data.Entities.Common.Tag;

namespace NOOSE_Website.Tests.Components;

/// <summary>The shared sheets and the alarm in the header.</summary>
public sealed class SheetDialogTests
{
    private static ClaimsPrincipal Viewer(string who) => who switch
    {
        "agent" => ClaimsPrincipalBuilder.Agent().WithRank(Rank.SpecialAgent),
        "leadership" => ClaimsPrincipalBuilder.Agent().WithRank(Rank.DeputySectionChief),
        "supervision" => ClaimsPrincipalBuilder.Agent().AsTeamLead(),
        _ => ClaimsPrincipalBuilder.Agent().AsPartner(PartnerAgency.LSPD, PartnerRank.Member),
    };

    private static T Add<T>(BunitContext context) where T : class
    {
        var fake = Substitute.For<T>();
        context.Services.AddSingleton(fake);
        return fake;
    }

    private static BunitContext Context()
    {
        var context = new BunitContext();
        context.Services.AddMudServices();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        return context;
    }

    private static async Task<(IRenderedComponent<MudDialogProvider> Page, IDialogReference Reference)> OpenAsync<T>(
        BunitContext context, ClaimsPrincipal user, DialogParameters<T> parameters, DialogOptions options) where T : ComponentBase
    {
        // closes the services
        context.SetRendererInfo(new RendererInfo("Server", isInteractive: true));
        var page = context.Render<MudDialogProvider>(p => p.AddCascadingValue(Task.FromResult(new AuthenticationState(user))));
        var dialogs = context.Services.GetRequiredService<IDialogService>();
        IDialogReference? reference = null;
        await page.InvokeAsync(async () => { reference = await dialogs.ShowAsync<T>(null, parameters, options); });
        return (page, reference!);
    }

    private static IPersonService LinkServices(BunitContext context)
    {
        var people = Add<IPersonService>(context);
        List<Person> found =
        [
            new() { Id = "p1", Name = "Milo Varga", CaseNumber = "FIB-P-2026-0001" },
            new() { Id = "p2", Name = "Nora Sand", CaseNumber = "FIB-P-2026-0002" },
        ];
        people.SearchAsync(default, default!, default, default).ReturnsForAnyArgs(found);
        Add<IFactionService>(context);
        Add<IPersonGroupService>(context);
        Add<IPartyService>(context);
        Add<IDrugRouteService>(context);
        Add<IAgentManagementService>(context);
        Add<IPersonDocService>(context);
        Add<IObservationService>(context);
        Add<IOperationService>(context);
        Add<ITaskforceService>(context);
        Add<ICaseService>(context);
        Add<IJobService>(context);
        Add<ILawService>(context);
        Add<IDocumentService>(context);
        Add<IBewerbungService>(context);
        Add<IMeetingService>(context);
        Add<ITipService>(context);
        Add<ITicketService>(context);
        Add<IPresentationService>(context);
        Add<IRegulationService>(context);
        Add<IWarrantService>(context);
        return people;
    }

    [Theory]
    [InlineData("agent", "Hinweis,Presentation,RegulationParagraph,Warrant")]
    [InlineData("leadership", "Hinweis,Presentation,RegulationParagraph,Ticket,Warrant")]
    [InlineData("supervision", "Bewerbung,Hinweis,Presentation,RegulationParagraph,Ticket,Warrant")]
    [InlineData("partner", "")]
    public async Task The_link_sheet_offers_types_by_viewer(string who, string extras)
    {
        await using var context = Context();
        LinkServices(context);

        var (page, _) = await OpenAsync(context, Viewer(who), new DialogParameters<LinkDialog>(), FormSheet.Options);

        string[] audience = ["Bewerbung", "Hinweis", "Ticket", "Presentation", "RegulationParagraph", "Warrant"];
        page.WaitForAssertion(() =>
        {
            var offered = page.FindAll("#verknuepfen-art option").Select(o => o.GetAttribute("value")!).ToList();
            Assert.Equal(extras.Split(',', StringSplitOptions.RemoveEmptyEntries), offered.Where(v => audience.Contains(v)).Order(StringComparer.Ordinal));
            Assert.Equal(15, offered.Count(v => !audience.Contains(v)));
        });
    }

    [Fact]
    public async Task The_link_sheet_searches_and_leaves_linked_ids_out()
    {
        await using var context = Context();
        var people = LinkServices(context);
        var parameters = new DialogParameters<LinkDialog>
        {
            { x => x.Excluded, new Dictionary<string, IReadOnlyList<string>> { ["Person"] = ["p1"] } },
        };

        var (page, _) = await OpenAsync(context, Viewer("agent"), parameters, FormSheet.Options);

        page.WaitForAssertion(() => Assert.Equal(["Nora Sand"], page.FindAll(".fundliste b").Select(b => b.TextContent)));
        page.Find("#verknuepfen-suche").Input("nora");
        page.WaitForAssertion(() => _ = people.Received().SearchAsync("nora", Arg.Any<ViewerScope>(), 20, Arg.Any<CancellationToken>()),
            TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task The_link_sheet_hands_back_the_chosen_record()
    {
        await using var context = Context();
        LinkServices(context);

        var (page, reference) = await OpenAsync(context, Viewer("agent"), new DialogParameters<LinkDialog>(), FormSheet.Options);

        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll(".fundliste button").Count));
        Assert.True(page.Find("button[type=submit]").HasAttribute("disabled"));
        await page.FindAll(".fundliste button")[1].ClickAsync(new MouseEventArgs());
        page.Find("#verknuepfen-text").Change("Zeuge");
        await page.Find("form").SubmitAsync(new EventArgs());

        var link = Assert.IsType<LinkInput>((await reference.Result)!.Data);
        Assert.Equal(("Person", "p2", "Zeuge", "Nora Sand"), (link.TargetType, link.TargetId, link.Label, link.Display));
    }

    [Fact]
    public async Task A_type_switch_drops_the_running_search()
    {
        await using var context = Context();
        var people = LinkServices(context);
        var agents = Add<IAgentManagementService>(context);
        var found = new TaskCompletionSource<List<Person>>();
        var roster = new TaskCompletionSource<List<Agent>>();
        people.SearchAsync(default, default!, default, default).ReturnsForAnyArgs(found.Task);
        agents.GetSelectableAsync(default).ReturnsForAnyArgs(roster.Task);

        var (page, _) = await OpenAsync(context, Viewer("agent"), new DialogParameters<LinkDialog>(), FormSheet.Options);

        page.WaitForAssertion(() => page.Find("#verknuepfen-art"));
        var switching = page.Find("#verknuepfen-art").ChangeAsync(new ChangeEventArgs { Value = "Agent" });
        await page.InvokeAsync(() => found.SetResult([new Person { Id = "p1", Name = "Milo Varga", CaseNumber = "FIB-P-2026-0001" }]));
        await page.InvokeAsync(() => { });
        Assert.Empty(page.FindAll(".fundliste button"));

        await page.InvokeAsync(() => roster.SetResult([]));
        await switching;
    }

    [Fact]
    public async Task The_role_field_of_the_link_sheet_carries_its_caption()
    {
        await using var context = Context();
        LinkServices(context);
        context.SetRendererInfo(new RendererInfo("Server", isInteractive: true));
        context.Render<MudPopoverProvider>();
        var parameters = new DialogParameters<LinkDialog> { { x => x.SourceType, "Case" } };

        var (page, _) = await OpenAsync(context, Viewer("agent"), parameters, FormSheet.Options);

        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll(".fundliste button").Count));
        await page.FindAll(".fundliste button")[0].ClickAsync(new MouseEventArgs());
        Assert.Equal("Rolle im Vorgang (optional)", page.Find("input#verknuepfen-text").GetAttribute("aria-label"));
    }

    private static ITagService TagServices(BunitContext context)
    {
        var tags = Add<ITagService>(context);
        tags.GetAllAsync(default).ReturnsForAnyArgs(_ => []);
        tags.CreateAsync(default!, default, default!, default).ReturnsForAnyArgs(new Tag { Id = "t1", Name = "Bankraub" });
        return tags;
    }

    private static Task<(IRenderedComponent<MudDialogProvider> Page, IDialogReference Reference)> OpenTagsAsync(BunitContext context)
        => OpenAsync(context, Viewer("agent"), new DialogParameters<TagPickerDialog> { { x => x.User, Viewer("agent") } }, FormSheet.Options);

    [Fact]
    public async Task Enter_creates_the_tag_and_keeps_the_sheet()
    {
        await using var context = Context();
        var tags = TagServices(context);
        var (page, reference) = await OpenTagsAsync(context);

        page.WaitForAssertion(() => page.Find("#tag-neu"));
        // no implicit submit
        Assert.Equal("kein", page.Find("#tag-neu").GetAttribute("form"));
        page.Find("#tag-neu").Input("Bankraub");
        await page.Find("#tag-neu").KeyDownAsync(new KeyboardEventArgs { Key = "Enter" });

        await tags.Received(1).CreateAsync("Bankraub", null, Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>());
        Assert.False(reference.Result.IsCompleted);
    }

    [Fact]
    public async Task Taking_over_creates_a_typed_tag_first()
    {
        await using var context = Context();
        TagServices(context);
        var (page, reference) = await OpenTagsAsync(context);

        page.WaitForAssertion(() => page.Find("#tag-neu"));
        page.Find("#tag-neu").Input("Bankraub");
        await page.Find("form").SubmitAsync(new EventArgs());

        Assert.Equal("t1", Assert.Single(Assert.IsType<List<string>>((await reference.Result)!.Data)));
    }

    [Fact]
    public async Task Taking_over_waits_for_the_tag_that_enter_creates()
    {
        await using var context = Context();
        var tags = TagServices(context);
        var created = new TaskCompletionSource<Tag>();
        tags.CreateAsync(default!, default, default!, default).ReturnsForAnyArgs(created.Task);
        var (page, reference) = await OpenTagsAsync(context);

        page.WaitForAssertion(() => page.Find("#tag-neu"));
        page.Find("#tag-neu").Input("Bankraub");
        var entering = page.Find("#tag-neu").KeyDownAsync(new KeyboardEventArgs { Key = "Enter" });
        var takingOver = page.Find("form").SubmitAsync(new EventArgs());
        await page.InvokeAsync(() => created.SetResult(new Tag { Id = "t1", Name = "Bankraub" }));
        await Task.WhenAll(entering, takingOver);

        await tags.Received(1).CreateAsync("Bankraub", null, Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>());
        Assert.Equal("t1", Assert.Single(Assert.IsType<List<string>>((await reference.Result)!.Data)));
    }

    [Fact]
    public async Task A_tag_that_cannot_be_created_keeps_the_sheet()
    {
        await using var context = Context();
        var tags = TagServices(context);
        tags.CreateAsync(default!, default, default!, default)
            .ReturnsForAnyArgs(Task.FromException<Tag>(new InvalidOperationException("Gibt es schon.")));
        var (page, reference) = await OpenTagsAsync(context);

        page.WaitForAssertion(() => page.Find("#tag-neu"));
        page.Find("#tag-neu").Input("Bankraub");
        await page.Find("form").SubmitAsync(new EventArgs());

        Assert.False(reference.Result.IsCompleted);
    }

    [Fact]
    public async Task The_name_search_cannot_submit_its_sheet()
    {
        await using var context = Context();
        context.SetRendererInfo(new RendererInfo("Server", isInteractive: true));
        context.Render<MudPopoverProvider>();

        var names = context.Render<PickNames>(p => p.Add(x => x.Id, "wer")
            .Add(x => x.Choices, new List<NameChoice>())
            .Add(x => x.Picked, new List<string>()));

        Assert.Equal("kein", names.Find("input#wer").GetAttribute("form"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task The_announcement_is_for_active_agents_only(bool active)
    {
        await using var context = new BunitContext();
        string[] policies = active ? [Policies.ActiveAgent] : [];
        context.AddAuthorization().SetAuthorized("me").SetPolicies(policies);
        var configuration = new SystemConfiguration(false, null, "Nur fürs Haus", BannerLevels.Info, null, null, null, null, null, false,
            HazardLevel.Critical, 10, 2, 3);

        var notices = context.Render<ShellNotices>(p => p.Add(x => x.Configuration, configuration));

        Assert.Equal(active, notices.Markup.Contains("Nur fürs Haus", StringComparison.Ordinal));
    }

    private static IPartnerShareService ShareServices(BunitContext context)
    {
        var shares = Add<IPartnerShareService>(context);
        var units = Add<IPartnerUnitService>(context);
        Add<IMentionService>(context);
        Add<ITextImageService>(context);
        Add<ITextSnippetService>(context);
        Add<IPlaceholderService>(context);
        IReadOnlyList<PartnerShareState> states = [new(PartnerAgency.DoJ, true, false), new(PartnerAgency.LSPD, false, false)];
        shares.GetForRecordAsync(default!, default!, default).ReturnsForAnyArgs(states);
        shares.GetIndividualSharesForRecordAsync(default!, default!, default).ReturnsForAnyArgs(_ => []);
        shares.GetUnitSharesAsync(default!, default!, default).ReturnsForAnyArgs(_ => []);
        shares.GetSelectablePartnersAsync(default).ReturnsForAnyArgs(_ => []);
        units.GetAllAsync(default).ReturnsForAnyArgs(_ => []);
        return shares;
    }

    private static DialogParameters<PartnerShareDialog> OfPerson() => new()
    {
        { x => x.EntityType, "Person" },
        { x => x.EntityId, "p1" },
    };

    [Fact]
    public async Task Leadership_releases_by_topic_and_by_whole_record()
    {
        await using var context = Context();
        var shares = ShareServices(context);

        var (page, _) = await OpenAsync(context, Viewer("leadership"), OfPerson(), ReadSheet.Options);

        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll("section.freigabe").Count));
        Assert.Equal(["Behörden", "Einheiten", "Einzelne Partner"], page.FindAll("[role=tab] span").Select(s => s.TextContent));
        page.Find("section.freigabe .haken input").Change(true);
        await shares.Received(1).SetParentAsync("Person", "p1", PartnerAgency.DoJ, true, true,
            Arg.Any<ClaimsPrincipal>(), false, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_new_release_takes_the_chosen_expiry()
    {
        await using var context = Context();
        var shares = ShareServices(context);

        var (page, _) = await OpenAsync(context, Viewer("leadership"), OfPerson(), ReadSheet.Options);

        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll("section.freigabe").Count));
        page.Find(".neue-frist select").Change(nameof(PartnerShareDuration.SevenDays));
        page.FindAll("section.freigabe .um input.schalter")[1].Change(true);

        var soon = DateTime.UtcNow.AddDays(6);
        await shares.Received(1).SetParentAsync("Person", "p1", PartnerAgency.LSPD, true, false,
            Arg.Is<DateTime?>(d => d > soon), Arg.Any<ClaimsPrincipal>(), false, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Below_leadership_the_sheet_only_requests()
    {
        await using var context = Context();
        var shares = ShareServices(context);

        var (page, reference) = await OpenAsync(context, Viewer("agent"), OfPerson(), ReadSheet.Options);

        page.WaitForAssertion(() => Assert.Equal("Für wen beantragen?", page.Find("h2").TextContent));
        Assert.Empty(page.FindAll("[role=tab]"));
        page.Find("#antrag-behoerde").Change(nameof(PartnerAgency.LSPD));
        page.Find("textarea").Input("Amtshilfe");
        await page.Find("form").SubmitAsync(new EventArgs());

        await reference.Result;
        await shares.Received(1).RequestPartnerShareAsync(Arg.Any<ClaimsPrincipal>(), "Person", "p1", PartnerAgency.LSPD, null, false,
            "Amtshilfe", null, Arg.Any<CancellationToken>());
        await shares.DidNotReceiveWithAnyArgs().GetForRecordAsync(default!, default!, default);
    }

    [Theory]
    [InlineData("button.knopf", true)]
    [InlineData("button.leise", false)]
    public async Task A_confirmation_answers_with_its_button(string button, bool confirmed)
    {
        await using var context = Context();
        var page = context.Render<MudDialogProvider>();
        var dialogs = context.Services.GetRequiredService<IDialogService>();

        Task<bool> asked = null!;
        await page.InvokeAsync(() => { asked = ConfirmDialog.ShowAsync(dialogs, "Seite veröffentlichen?", "Alle sehen sie.", "Veröffentlichen"); });

        page.WaitForAssertion(() => Assert.Equal("Veröffentlichen", page.Find("button.knopf").TextContent));
        await page.Find(button).ClickAsync(new MouseEventArgs());
        Assert.Equal(confirmed, await asked);
    }

    [Fact]
    public async Task A_mandatory_reason_holds_the_sheet_until_it_is_written()
    {
        await using var context = Context();
        var page = context.Render<MudDialogProvider>();
        var dialogs = context.Services.GetRequiredService<IDialogService>();

        Task<string?> asked = null!;
        await page.InvokeAsync(() => { asked = ReasonDialog.ShowAsync(dialogs, "Warum?", null, mandatoryReason: true); });

        page.WaitForAssertion(() => page.Find("textarea"));
        await page.Find("form").SubmitAsync(new EventArgs());
        Assert.Equal("Bitte eine Begründung angeben.", page.Find("[role=alert]").TextContent);
        Assert.False(asked.IsCompleted);

        page.Find("textarea").Input("  Doppelt angelegt ");
        await page.Find("form").SubmitAsync(new EventArgs());
        Assert.Equal("Doppelt angelegt", await asked);
    }

    [Fact]
    public async Task A_typed_confirmation_waits_for_the_exact_word()
    {
        await using var context = Context();
        var page = context.Render<MudDialogProvider>();
        var dialogs = context.Services.GetRequiredService<IDialogService>();

        Task<bool> asked = null!;
        await page.InvokeAsync(() => { asked = ConfirmTypedDialog.ShowAsync(dialogs, "Endgültig löschen?", null, "LÖSCHEN"); });

        page.WaitForAssertion(() => page.Find("#bestaetigung"));
        page.Find("#bestaetigung").Input("LÖSCH");
        Assert.True(page.Find("button[type=submit]").HasAttribute("disabled"));
        page.Find("#bestaetigung").Input("LÖSCHEN");
        Assert.False(page.Find("button[type=submit]").HasAttribute("disabled"));
        await page.Find("form").SubmitAsync(new EventArgs());
        Assert.True(await asked);
    }

    [Theory]
    [InlineData("agent", true)]
    [InlineData("leadership", true)]
    [InlineData("supervision", true)]
    [InlineData("partner", false)]
    public async Task The_alarm_in_the_header_calls_the_house_only(string who, bool called)
    {
        await using var context = Context();
        var alarms = Add<IEmergencyAlarmService>(context);
        context.Services.AddSingleton(new EmergencyAlarmBroadcaster());
        List<EmergencyAlarmSummary> open =
            [new("al1", "Schüsse am Hafen", null, "Falke", DateTime.UtcNow, true, 0, 0, 1, null, true)];
        alarms.GetOpenForMeAsync(default!, default).ReturnsForAnyArgs(open);
        context.SetRendererInfo(new RendererInfo("Server", isInteractive: true));

        var banner = context.Render<EmergencyAlarmBanner>(p => p.AddCascadingValue(Task.FromResult(new AuthenticationState(Viewer(who)))));

        if (!called)
        {
            Assert.Empty(banner.FindAll(".einsatzruf"));
            await alarms.DidNotReceiveWithAnyArgs().GetOpenForMeAsync(default!, default);
            return;
        }
        banner.WaitForAssertion(() => Assert.Equal("Schüsse am Hafen", banner.Find(".gemeldet").TextContent));
        await banner.Find(".zusage button.knopf").ClickAsync(new MouseEventArgs());
        await alarms.Received(1).RespondAsync("al1", EmergencyAlarmAnswer.Coming, Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>());
    }
}
