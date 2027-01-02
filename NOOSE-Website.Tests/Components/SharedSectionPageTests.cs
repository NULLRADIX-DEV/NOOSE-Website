using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using NOOSE_Website.Components.Common.Nr;
using NOOSE_Website.Components.People.Nr;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Investigations;
using NOOSE_Website.Models.Nr;
using NSubstitute;

namespace NOOSE_Website.Tests.Components;

/// <summary>Sections that share a page, and long texts that fold.</summary>
public sealed class SharedSectionPageTests
{
    private static readonly IReadOnlyList<SectionLink> Links =
    [
        new("angaben", "Angaben", "Akte", "Wer ist das?", "/x?tab=angaben") { Page = "Steckbrief" },
        new("fotos", "Fotos", "Akte", "Wie sieht das aus?", "/x?tab=fotos") { Page = "Steckbrief" },
        new("doks", "Doks", "Akte", "Was wurde gesagt?", "/x?tab=doks"),
    ];

    private static BunitContext Context()
    {
        var context = new BunitContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        return context;
    }

    private static IRenderedComponent<SectionStack> Draw(BunitContext context, string? open, bool below = false)
    {
        RenderFragment<SectionLink> section = link => builder =>
        {
            builder.OpenComponent<SectionPage>(0);
            builder.AddAttribute(1, nameof(SectionPage.Key), link.Slug);
            builder.AddAttribute(2, nameof(SectionPage.Name), link.Name);
            builder.AddAttribute(3, nameof(SectionPage.Heading), link.Question);
            builder.AddAttribute(4, nameof(SectionPage.Notices), (RenderFragment)(b => b.AddMarkupContent(0, "<p class=\"hinweis\">Archiviert</p>")));
            builder.AddAttribute(5, nameof(SectionPage.ChildContent), (RenderFragment)(b => b.AddContent(0, link.Slug)));
            builder.CloseComponent();
        };
        return context.Render<SectionStack>(parameters => parameters
            .Add(s => s.Links, below ? Links.Where(l => l.Page is not null).ToList() : Links)
            .Add(s => s.Active, Links.FirstOrDefault(l => l.Slug == open))
            .Add(s => s.Below, below)
            .Add(s => s.Section, section));
    }

    [Fact]
    public async Task The_named_section_heads_its_page_and_notices_stand_once()
    {
        await using var context = Context();

        var page = Draw(context, "fotos");

        Assert.Equal("Wie sieht das aus?", page.Find("h1").TextContent);
        Assert.Equal("Wer ist das?", Assert.Single(page.FindAll("h2")).TextContent);
        Assert.Equal(new[] { "0", "1" }, page.FindAll(".kapitel").Select(k => k.GetAttribute("data-k")));
        Assert.Single(page.FindAll(".hinweis"));
    }

    [Fact]
    public async Task A_section_of_its_own_stands_alone()
    {
        await using var context = Context();

        var page = Draw(context, "doks");

        Assert.Equal("Was wurde gesagt?", page.Find("h1").TextContent);
        Assert.Empty(page.FindAll(".teil"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("fotos")]
    public async Task Below_a_head_no_section_takes_the_title(string? open)
    {
        await using var context = Context();

        var page = Draw(context, open, below: true);

        Assert.Empty(page.FindAll("h1"));
        Assert.Equal(new[] { "1", "2" }, page.FindAll(".kapitel").Select(k => k.GetAttribute("data-k")));
        Assert.Empty(page.FindAll(".hinweis"));
    }

    private static IRenderedComponent<LongText> Text(BunitContext context, string text, bool interactive = true)
        => context.Render<LongText>(parameters =>
        {
            parameters.Add(t => t.Text, text).Add(t => t.Label, "Aussage").AddChildContent(text);
            if (interactive)
            {
                parameters.SetAssignedRenderMode(RenderMode.InteractiveServer);
            }
        });

    [Fact]
    public async Task A_long_text_folds_and_opens_whole()
    {
        await using var context = Context();
        var text = Text(context, string.Join(' ', Enumerable.Repeat("Der Wagen stand am Hafen.", 30)));

        Assert.Equal("Aussage:", text.Find(".zu").TextContent.Trim());
        Assert.Contains("gekuerzt", text.Find(".inhalt").ClassName);
        text.Find("button").Click();

        Assert.DoesNotContain("gekuerzt", text.Find(".inhalt").ClassName ?? string.Empty);
        Assert.Equal("true", text.Find("button").GetAttribute("aria-expanded"));
    }

    [Fact]
    public async Task A_click_on_the_words_opens_them_and_never_closes_them()
    {
        await using var context = Context();
        var text = Text(context, string.Join(' ', Enumerable.Repeat("Der Wagen stand am Hafen.", 30)));

        text.Find(".inhalt").Click();
        text.Find(".inhalt").Click();

        Assert.Equal("Weniger zeigen", text.Find("button").TextContent);
        text.Find("button").Click();
        Assert.Contains("gekuerzt", text.Find(".inhalt").ClassName);
    }

    [Fact]
    public async Task A_short_text_or_a_static_page_never_folds()
    {
        await using var context = Context();

        Assert.Empty(Text(context, "Nichts gesehen.").FindAll("button"));
        Assert.Empty(Text(context, new string('a', 900), interactive: false).FindAll("button"));
    }

    [Fact]
    public async Task The_look_stays_folded_until_someone_changes_it()
    {
        await using var context = Context();
        context.Services.AddSingleton(Substitute.For<ISnackbar>());

        var look = context.Render<LookBuilder>(p => p.Add(l => l.RecordId, "b1").Add(l => l.CancelHref, "/x").Add(l => l.Folded, true));

        Assert.Empty(look.FindAll("form"));
        look.Find("button").Click();
        Assert.NotEmpty(look.FindAll("form select, form fieldset"));
        look.FindAll("button").Single(b => b.TextContent == "Zuklappen").Click();
        Assert.Empty(look.FindAll("form"));
    }

    [Fact]
    public async Task A_page_about_the_look_opens_it_at_once()
    {
        await using var context = Context();
        context.Services.AddSingleton(Substitute.For<ISnackbar>());

        var look = context.Render<LookBuilder>(p => p.Add(l => l.RecordId, "b1").Add(l => l.CancelHref, "/x"));

        Assert.Single(look.FindAll("form"));
        Assert.Equal("/x", look.FindAll("a").Single(a => a.TextContent == "Abbrechen").GetAttribute("href"));
    }

    private static InvestigationPersonView Person(string id, string role)
        => new(id, id, null, null, null, role, InvestigationPersonStatus.Contacted, null);

    [Fact]
    public void People_stand_under_their_role()
    {
        var groups = InvestigationEntries.PeopleByRole([Person("a", "Zeuge"), Person("b", ""), Person("c", "Beschuldigter"), Person("d", "zeuge")]);

        Assert.Equal(["Beschuldigter", "Zeugen", "Ohne Rolle"], groups.Select(g => g.Role));
        Assert.Equal([0, 3], groups[1].Places);
    }
}
