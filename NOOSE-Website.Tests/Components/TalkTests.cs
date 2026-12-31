using System.Security.Claims;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using NOOSE_Website.Components.Common.Nr;
using NOOSE_Website.Components.Investigations.Nr;
using NOOSE_Website.Components.TipDesk.Nr;
using NOOSE_Website.Infrastructure.Chat;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Investigations;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Public;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Public;
using NSubstitute;

namespace NOOSE_Website.Tests.Components;

/// <summary>The one part for conversations, and what of a tip never reaches its markup.</summary>
public sealed class TalkTests
{
    private static readonly DateTime Noon = new(2026, 12, 27, 12, 0, 0, DateTimeKind.Utc);
    private static readonly ClaimsPrincipal Agent = ClaimsPrincipalBuilder.Agent("me").WithRank(Rank.SpecialAgent).Build();

    private static BunitContext Page()
    {
        var context = new BunitContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.Services.AddSingleton(Substitute.For<IAgentRealNames>());
        return context;
    }

    private static IRenderedComponent<TipThread> Thread(BunitContext context, TipMessageAudience audience, bool write, bool closed, params TipMessageRow[] rows)
    {
        var tips = Substitute.For<ITipService>();
        tips.GetMessagesAsync("tip", audience, Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(rows);
        var templates = Substitute.For<IPublicTemplateService>();
        templates.GetActiveAsync(Arg.Any<PublicTemplateKind>(), Arg.Any<CancellationToken>()).Returns(Array.Empty<PublicTemplateRow>());
        context.Services.AddSingleton(tips);
        context.Services.AddSingleton(templates);
        context.Services.AddSingleton(Substitute.For<ICitizenAssistService>());
        context.Services.AddSingleton(new TipsBroadcaster());
        context.Services.AddSingleton(Substitute.For<ISnackbar>());
        context.Services.AddSingleton(Substitute.For<IDialogService>());
        return context.Render<TipThread>(p => p.Add(t => t.TipId, "tip").Add(t => t.User, Agent).Add(t => t.Audience, audience).Add(t => t.CanWrite, write).Add(t => t.Closed, closed));
    }

    private static TipMessageRow Row(string id, bool citizen, bool mine, string? codename = null, TipMessageAudience audience = TipMessageAudience.Buerger)
        => new(id, audience, citizen ? "Drei Boote ohne Licht." : "Vielen Dank.", citizen, codename, Noon, null, mine);

    [Fact]
    public async Task Towards_the_reporter_the_house_is_one_side_and_nobody_has_a_name()
    {
        await using var context = Page();

        // stray codename hidden
        var thread = Thread(context, TipMessageAudience.Buerger, true, true,
            Row("nachricht-1", true, false), Row("nachricht-2", false, true, "Habicht"), Row("nachricht-3", false, false, "Luchs"));

        Assert.Equal("Hinweisgeber", thread.Find(".rede.fremd .wer b").TextContent);
        Assert.All(thread.FindAll(".rede.eigen .wer b"), b => Assert.Equal("FIB", b.TextContent));
        Assert.Equal(2, thread.FindAll(".rede.eigen").Count);
        Assert.DoesNotContain("Habicht", thread.Markup);
        Assert.DoesNotContain("Luchs", thread.Markup);
        // ids stay server-side
        Assert.DoesNotContain("nachricht-", thread.Markup);
        // closed to corrections
        Assert.Empty(thread.FindAll(".tun button"));
    }

    [Fact]
    public async Task Only_the_own_line_offers_a_correction_and_escape_leaves_it()
    {
        await using var context = Page();

        var thread = Thread(context, TipMessageAudience.Intern, true, false,
            Row("a", false, true, "Falke", TipMessageAudience.Intern), Row("b", false, false, "Luchs", TipMessageAudience.Intern));

        Assert.Equal("Bearbeiten", Assert.Single(thread.FindAll(".tun button")).TextContent);
        thread.Find(".tun button").Click();
        Assert.NotNull(thread.Find(".aendern [data-abbrechen]"));
    }

    [Fact]
    public async Task Notes_of_the_house_look_different_and_name_their_writer()
    {
        await using var context = Page();

        var thread = Thread(context, TipMessageAudience.Intern, true, false,
            Row("a", false, false, "Habicht", TipMessageAudience.Intern), Row("b", false, true, "Falke", TipMessageAudience.Intern));

        Assert.NotNull(thread.Find(".redewechsel.im-haus"));
        Assert.Equal("Habicht", thread.Find(".rede.fremd .wer b").TextContent);
        Assert.Equal("Falke", thread.Find(".rede.eigen .wer b").TextContent);
        Assert.Contains("Bleibt im Haus", thread.Find(".antwortfeld .leser").TextContent);
    }

    [Fact]
    public async Task Who_only_reads_gets_no_field_and_no_action()
    {
        await using var context = Page();

        var thread = Thread(context, TipMessageAudience.Buerger, false, false, Row("a", true, false), Row("b", false, true));

        Assert.Empty(thread.FindAll(".antwortfeld, .tun button"));
        Assert.Contains("nie mit Codename", thread.Markup);
    }

    [Fact]
    public async Task The_action_stands_beside_the_words_and_its_field_takes_their_place()
    {
        await using var context = Page();
        var thread = Thread(context, TipMessageAudience.Intern, true, false, Row("a", false, true, "Falke", TipMessageAudience.Intern));

        Assert.Empty(thread.FindAll(".gesagt button"));
        thread.Find(".tun button").Click();

        Assert.Empty(thread.FindAll(".gesagt"));
        Assert.Equal("Vielen Dank.", thread.Find(".aendern textarea").GetAttribute("value"));
        thread.FindAll(".aendern button")[1].Click();
        Assert.Single(thread.FindAll(".gesagt"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Only_who_may_read_the_history_can_open_it(bool may)
    {
        await using var context = Page();
        TalkLine? asked = null;
        TalkLine[] lines = [new("a", "Falke", true, Noon, "Eins") { EditedAt = Noon.AddMinutes(3), History = may }];
        RenderFragment<TalkLine> body = line => builder => builder.AddContent(0, line.Text);

        var talk = context.Render<Talk>(p => p.Add(t => t.Lines, lines).Add(t => t.Body, body).Add(t => t.OnHistory, line => asked = line));

        Assert.StartsWith("bearbeitet ", talk.Find(".tun").TextContent.Trim());
        Assert.Equal(may ? 1 : 0, talk.FindAll(".tun button").Count);
        if (may)
        {
            talk.Find(".tun button").Click();
            Assert.Same(lines[0], asked);
        }
    }

    [Fact]
    public async Task Days_and_new_messages_are_divided()
    {
        await using var context = Page();
        TalkLine[] lines = [new("a", "Luchs", false, Noon.AddDays(-2), "Eins"), new("b", "Falke", true, Noon.AddDays(-1), "Zwei") { EditedAt = Noon.AddDays(-1).AddMinutes(3) }, new("c", "Luchs", false, Noon.AddDays(-1).AddHours(1), "Drei")];

        RenderFragment<TalkLine> body = line => builder => builder.AddContent(0, line.Text);

        var talk = context.Render<Talk>(p => p.Add(t => t.Lines, lines).Add(t => t.FirstNew, "c").Add(t => t.Body, body));

        Assert.Equal(3, talk.FindAll(".teiler").Count);
        Assert.Equal("Neu", talk.Find(".teiler.neu").TextContent.Trim());
        Assert.StartsWith("bearbeitet ", talk.Find(".eigen .tun span").TextContent);
        Assert.Equal(["Eins", "Zwei", "Drei"], talk.FindAll(".gesagt").Select(g => g.TextContent.Trim()).ToArray());
    }

    [Theory]
    [InlineData(4, 0)]
    [InlineData(6, 6)]
    public async Task A_protocol_is_numbered_pairs_and_a_long_one_gets_numbers_to_jump_by(int questions, int jumps)
    {
        await using var context = Page();
        var entries = Enumerable.Range(1, questions).Select(i => new InvestigationQa($"Frage {i}?", i == 1 ? string.Empty : $"Antwort {i}")).ToList();

        var protocol = context.Render<InvestigationProtocol>(p => p.Add(x => x.Entries, entries).Add(x => x.Witness, "Rosa Delgado").Add(x => x.Officers, "Habicht").Add(x => x.Prefix, "v"));

        Assert.Equal(questions, protocol.FindAll(".wortwechsel").Count);
        Assert.Equal(jumps, protocol.FindAll("[data-sprung]").Count);
        Assert.All(protocol.FindAll("[data-sprung]"), b => Assert.NotNull(protocol.Find($"#{b.GetAttribute("data-sprung")}")));
        Assert.Equal("Frage 2, Habicht", protocol.FindAll(".fragt .wer")[1].TextContent);
        Assert.Equal("Rosa Delgado", protocol.FindAll(".sagt .wer")[1].TextContent);
        Assert.Equal("Antwort 2", protocol.Find(".sagt q").TextContent);
        Assert.Contains("Keine Antwort", protocol.FindAll(".sagt")[0].TextContent);
    }
}
