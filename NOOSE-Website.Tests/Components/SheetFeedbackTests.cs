using System.Security.Claims;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MudBlazor.Services;
using NOOSE_Website.Components.Common.Nr;
using NOOSE_Website.Components.Common.Shared;
using NOOSE_Website.Components.Factions.Nr;
using NOOSE_Website.Components.Operations.Nr;
using NOOSE_Website.Components.Pages.Factions.Shared;
using NOOSE_Website.Components.Pages.People.Shared;
using NOOSE_Website.Components.Supply.Nr;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Operations;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Infrastructure.Chat;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Factions;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.People;
using NOOSE_Website.Services;
using NSubstitute;

namespace NOOSE_Website.Tests.Components;

/// <summary>A sheet says what it did and what it still needs.</summary>
public sealed class SheetFeedbackTests
{
    private static ClaimsPrincipal Agent() => ClaimsPrincipalBuilder.Agent("me").WithRank(Rank.DeputySectionChief);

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

    private static async Task<IRenderedComponent<MudDialogProvider>> OpenAsync<T>(BunitContext context,
        DialogParameters<T> parameters) where T : ComponentBase
    {
        // closes the services
        context.SetRendererInfo(new RendererInfo("Server", isInteractive: true));
        context.Render<MudPopoverProvider>();
        var page = context.Render<MudDialogProvider>(p => p.AddCascadingValue(Task.FromResult(new AuthenticationState(Agent()))));
        var dialogs = context.Services.GetRequiredService<IDialogService>();
        await page.InvokeAsync(async () => { await dialogs.ShowAsync<T>(null, parameters, FormSheet.Options); });
        return page;
    }

    private static Task SubmitAsync(IRenderedComponent<MudDialogProvider> page) => page.Find("form").SubmitAsync(new EventArgs());

    private static string MainButton(IRenderedComponent<MudDialogProvider> page)
        => page.Find("button[type=submit]").TextContent.Trim();

    [Fact]
    public async Task The_bulk_sheet_shows_its_second_step()
    {
        await using var context = Context();
        var people = Add<IPersonService>(context);
        people.FindByNamesAsync(default!, default!, default).ReturnsForAnyArgs(new List<Person>());
        people.GetAffiliationsManyAsync(default!, default!, default)
            .ReturnsForAnyArgs(new Dictionary<string, List<PersonAffiliation>>());
        var factions = Add<IFactionService>(context);
        var page = await OpenAsync(context, new DialogParameters<BulkMemberDialog>
        {
            { x => x.FactionId, "f1" },
            { x => x.User, Agent() },
        });

        page.Find("#b-namen").Input("Nora Sand");
        await SubmitAsync(page);

        page.WaitForAssertion(() => Assert.Equal("Anwenden", MainButton(page)));
        Assert.Contains("Passt die Liste?", page.Markup);
        await factions.DidNotReceiveWithAnyArgs().MembersBulkApplyAsync(default!, default!, default!, default!, default);
    }

    [Fact]
    public async Task The_position_sheet_names_its_verb_on_the_second_step()
    {
        await using var context = Context();
        Add<IFinancingCatalogService>(context);
        Add<IProfileSuggestionService>(context).GetAsync(default, default).ReturnsForAnyArgs(Array.Empty<string>());
        var page = await OpenAsync(context, new DialogParameters<FinancingItemSheet> { { x => x.User, Agent() } });

        page.Find("#p-name").Input("Weste");
        Assert.Equal("Weiter", MainButton(page));
        await SubmitAsync(page);

        page.WaitForAssertion(() => Assert.Equal("Speichern", MainButton(page)));
    }

    [Fact]
    public async Task The_affiliation_sheet_waits_for_a_choice()
    {
        await using var context = Context();
        Add<IFactionService>(context);
        Add<IPersonGroupService>(context);

        var page = await OpenAsync(context, new DialogParameters<AffiliationDialog>());

        page.WaitForAssertion(() => Assert.True(page.Find("button[type=submit]").HasAttribute("disabled")));
    }

    [Fact]
    public async Task The_relation_sheet_waits_for_a_choice()
    {
        await using var context = Context();
        Writing(context);
        Add<IPersonService>(context);

        var page = await OpenAsync(context, new DialogParameters<RelationDialog>());

        page.WaitForAssertion(() => Assert.True(page.Find("button[type=submit]").HasAttribute("disabled")));
    }

    private static void Writing(BunitContext context, bool mentions = true)
    {
        if (mentions)
        {
            Add<IMentionService>(context);
        }
        Add<ITextImageService>(context);
        Add<ITextSnippetService>(context);
        Add<IPlaceholderService>(context);
    }

    [Fact]
    public async Task An_empty_note_is_said()
    {
        await using var context = Context();
        Writing(context);
        var comments = Add<ICommentService>(context);
        var page = await OpenAsync(context, new DialogParameters<NoteSheet>
        {
            { x => x.EntityType, "Person" },
            { x => x.EntityId, "p1" },
        });

        await SubmitAsync(page);

        page.WaitForAssertion(() => Assert.Contains("Schreib zuerst etwas.", page.Find("[role=alert]").TextContent));
        await comments.DidNotReceiveWithAnyArgs().CreateAsync(default!, default!, default!, default!, default);
    }

    [Fact]
    public async Task An_empty_report_is_said()
    {
        await using var context = Context();
        Writing(context);
        var log = Add<IOperationLogService>(context);
        var page = await OpenAsync(context, new DialogParameters<OperationLogSheet> { { x => x.OperationId, "o1" } });

        await SubmitAsync(page);

        page.WaitForAssertion(() => Assert.Contains("Schreib zuerst etwas.", page.Find("[role=alert]").TextContent));
        Assert.Empty(log.ReceivedCalls());
    }

    private static Task<IRenderedComponent<MudDialogProvider>> StockSheetAsync(BunitContext context, FactionField field,
        Func<string?, string?, Task<InlineSaveOutcome>> save)
    {
        var input = new FactionInput { WeaponStock = [new() { Designation = "Pistole" }, new() { Designation = "Messer" }] };
        return OpenAsync(context, new DialogParameters<FactionListSheet>
        {
            { x => x.Label, "Waffenbestand" },
            { x => x.Noun, "Waffe" },
            { x => x.Field, field },
            { x => x.Current, field == FactionField.WeaponStock ? FactionFieldFormat.Of(field, input) : null },
            { x => x.Save, save },
        });
    }

    [Fact]
    public async Task A_weapon_entered_twice_is_not_saved()
    {
        await using var context = Context();
        Add<IProfileSuggestionService>(context).GetAsync(default, default).ReturnsForAnyArgs(Array.Empty<string>());
        var saves = 0;
        var page = await StockSheetAsync(context, FactionField.WeaponStock, (_, _) =>
        {
            saves++;
            return Task.FromResult(new InlineSaveOutcome(true));
        });

        // rows come sorted
        page.Find("input[aria-label='Waffe 1']").Input("pistole");
        await SubmitAsync(page);

        page.WaitForAssertion(() => Assert.Equal("pistole steht schon in der Liste.", page.Find("[role=alert]").TextContent));
        Assert.Equal(0, saves);
    }

    [Theory]
    [InlineData(FactionField.WeaponStock, 1)]
    [InlineData(FactionField.Ranks, 0)]
    public async Task Only_stock_lists_ask_the_catalogue(FactionField field, int asked)
    {
        await using var context = Context();
        var catalogue = Add<IProfileSuggestionService>(context);
        catalogue.GetAsync(default, default).ReturnsForAnyArgs(Array.Empty<string>());

        var page = await StockSheetAsync(context, field, (_, _) => Task.FromResult(new InlineSaveOutcome(true)));

        page.WaitForAssertion(() => Assert.Equal("Speichern", MainButton(page)));
        Assert.Equal(asked, catalogue.ReceivedCalls().Count());
    }

    [Fact]
    public void A_name_already_held_twice_stays_allowed()
    {
        Assert.Null(FactionEditorRules.RepeatedProblem(["Pistole", "pistole"], ["Pistole", "Pistole"]));
        Assert.Equal("Pistole steht schon in der Liste.", FactionEditorRules.RepeatedProblem(["Pistole", " pistole "], ["Pistole"]));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task The_log_is_taken_over_only_with_the_record_loaded(bool loaded)
    {
        await using var context = Context();
        var log = Add<IOperationLogService>(context);
        log.GetEntriesAsync(default!, default!, default)
            .ReturnsForAnyArgs(new List<OperationLogEntry> { new() { Id = "e1", Text = "Lage ruhig" } });
        log.GetAccessAsync(default!, default!, default)
            .ReturnsForAnyArgs(new OperationLogAccess(false, false, OperationStatus.Running));
        Add<IMentionService>(context).ResolveManyAsync(default!, default!, default, default)
            .ReturnsForAnyArgs(Task.FromResult<IReadOnlyList<IReadOnlyList<MentionSegment>>>([[]]));
        context.Services.AddSingleton(new OperationLogBroadcaster());

        var section = context.Render<OperationLogSection>(p => p
            .Add(x => x.Link, new SectionLink("einsatztagebuch", "Einsatztagebuch", "Akte", "Was passiert?", "/operationen/o1"))
            .Add(x => x.OperationId, "o1")
            .Add(x => x.User, Agent())
            .Add(x => x.Status, OperationStatus.Running)
            .Add(x => x.BodyLoaded, loaded));

        section.WaitForAssertion(() => Assert.Single(section.FindAll("ul.eintraege")));
        Assert.Equal(loaded, section.Markup.Contains("In Ablauf übernehmen", StringComparison.Ordinal));
    }

    [Fact]
    public async Task The_agents_of_an_operation_report_a_removal()
    {
        await using var context = Context();
        var operations = Add<IOperationService>(context);
        operations.GetAgentsAsync(default!, default).ReturnsForAnyArgs(new List<OperationAgent>
        {
            new() { Id = "z1", AgentId = "me", IsInvestigationLead = true, Agent = new NOOSE_Website.Data.Entities.Agent { Codename = "Luchs" } },
        });
        Add<IAgentRealNames>(context);
        var confirmed = Substitute.For<IDialogReference>();
        confirmed.Result.Returns(Task.FromResult<DialogResult?>(DialogResult.Ok(true)));
        Add<IDialogService>(context).ShowAsync<ConfirmDialog>(Arg.Any<string>(), Arg.Any<DialogParameters>(), Arg.Any<DialogOptions>())
            .Returns(Task.FromResult(confirmed));
        var reports = 0;

        var section = context.Render<OperationAgentsSection>(p => p
            .Add(x => x.Link, new SectionLink("agents", "Agenten", "Akte", "Wer ist dabei?", "/operationen/o1"))
            .Add(x => x.OperationId, "o1")
            .Add(x => x.User, Agent())
            .Add(x => x.Changed, () => reports++));

        await section.FindAll("button").First(b => b.TextContent.Trim() == "Zuteilung aufheben").ClickAsync(new());
        section.WaitForAssertion(() => Assert.Equal(1, reports));
        await operations.ReceivedWithAnyArgs(1).AgentRemoveAsync(default!, default!, default);
    }

    [Fact]
    public async Task The_note_panel_reports_adding_and_deleting()
    {
        await using var context = Context();
        var comments = Add<ICommentService>(context);
        comments.GetForRecordAsync(default!, default!, default!, default)
            .ReturnsForAnyArgs(new List<Comment> { new() { Id = "c1", Text = "Gesehen", CreatedById = "me" } });
        Add<IMentionService>(context).ResolveManyAsync(default!, default!, default, default)
            .ReturnsForAnyArgs(Task.FromResult<IReadOnlyList<IReadOnlyList<MentionSegment>>>([[]]));
        Add<IPartnerShareService>(context).GetForRecordAsync(default!, default!, default)
            .ReturnsForAnyArgs(Array.Empty<PartnerShareState>());
        Add<IAgentRealNames>(context);
        var confirmed = Substitute.For<IDialogReference>();
        confirmed.Result.Returns(Task.FromResult<DialogResult?>(DialogResult.Ok(true)));
        var dialogs = Add<IDialogService>(context);
        dialogs.ShowAsync<ConfirmDialog>(Arg.Any<string>(), Arg.Any<DialogParameters>(), Arg.Any<DialogOptions>())
            .Returns(Task.FromResult(confirmed));
        Writing(context, mentions: false);
        var reports = 0;

        var panel = context.Render<CommentPanel>(p => p
            .Add(x => x.Section, new SectionLink("kommentare", "Notizen", "Akte", "Was weißt du?", "/personen/p1"))
            .Add(x => x.EntityType, "Person")
            .Add(x => x.EntityId, "p1")
            .Add(x => x.User, Agent())
            .Add(x => x.Changed, () => reports++));

        panel.Find("textarea").Input("Am Hafen gesehen");
        await panel.FindAll("button").First(b => b.TextContent.Trim() == "Notiz festhalten").ClickAsync(new());
        panel.WaitForAssertion(() => Assert.Equal(1, reports));

        await panel.FindAll("button").First(b => b.TextContent.Trim() == "Löschen").ClickAsync(new());
        panel.WaitForAssertion(() => Assert.Equal(2, reports));
    }
}
