using System.Runtime.CompilerServices;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using NOOSE_Website.Components.Pages.Presentations.Shared;
using NOOSE_Website.Data.Entities.Presentations;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Infrastructure.Presentations;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Presentations;

namespace NOOSE_Website.Tests.Components;

/// <summary>Every slide keeps its words as text; only the large one is drawn with dots, and paper stays light.</summary>
public sealed class SlideViewTests
{
    private static BunitContext Context() => Context(out _);

    private static BunitContext Context(out BunitJSModuleInterop dots)
    {
        var context = new BunitContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.JSInterop.SetupModule(ModuleImports.Praesentation).Mode = JSRuntimeMode.Loose;
        dots = context.JSInterop.SetupModule(ModuleImports.Folien);
        dots.Mode = JSRuntimeMode.Loose;
        context.Services.AddScoped<PresentationScript>();
        return context;
    }

    private static PresentationSlide Slide(SlideLayout layout, string? image = null)
        => new() { Id = "s", Layout = layout, Title = "Lage im Süden", BodyHtml = "<p>Zwei Spuren</p>", ImageId = image, PdfFileId = "f", PageNumber = 2 };

    [Theory]
    [InlineData(SlideLayout.Title, true)]
    [InlineData(SlideLayout.TitleText, true)]
    [InlineData(SlideLayout.TextImageLeft, true)]
    [InlineData(SlideLayout.TextImageRight, true)]
    [InlineData(SlideLayout.Image, false)]
    [InlineData(SlideLayout.Section, true)]
    [InlineData(SlideLayout.Number, true)]
    [InlineData(SlideLayout.Quote, true)]
    [InlineData(SlideLayout.End, true)]
    public async Task Title_and_text_of_every_layout_are_real_text(SlideLayout layout, bool text)
    {
        await using var context = Context();

        var slide = context.Render<SlideView>(p => p.Add(s => s.Slide, Slide(layout)).Add(s => s.Living, true));

        Assert.Contains("Lage im Süden", slide.Find(".slide-inhalt").TextContent, StringComparison.Ordinal);
        Assert.Equal(text, slide.Markup.Contains("Zwei Spuren", StringComparison.Ordinal));
        Assert.Equal("true", slide.Find("canvas").GetAttribute("aria-hidden"));
    }

    [Fact]
    public async Task A_google_page_is_left_alone_in_its_frame()
    {
        await using var context = Context();

        var slide = context.Render<SlideView>(p => p.Add(s => s.Slide, Slide(SlideLayout.PdfPage)).Add(s => s.Living, true));

        Assert.Equal("rahmen", slide.Find(".slide-pdf").GetAttribute("data-punkte"));
        Assert.DoesNotContain("Lage im Süden", slide.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_thumbnail_and_paper_have_no_dots_of_their_own()
    {
        await using var context = Context(out var dots);

        var small = context.Render<SlideView>(p => p.Add(s => s.Slide, Slide(SlideLayout.Title)));
        var paper = context.Render<SlideView>(p => p.Add(s => s.Slide, Slide(SlideLayout.Title)).Add(s => s.Paper, true));

        Assert.Empty(small.FindAll("canvas"));
        Assert.Empty(paper.FindAll("canvas"));
        Assert.Contains("slide--papier", paper.Find(".slide").ClassName, StringComparison.Ordinal);
        Assert.Empty(dots.Invocations);
    }

    [Fact]
    public async Task The_dots_fly_only_when_the_slide_changed()
    {
        await using var context = Context(out var module);
        var slide = Slide(SlideLayout.Title);
        var view = context.Render<SlideView>(p => p.Add(s => s.Slide, slide).Add(s => s.Living, true));
        int Flights() => module.Invocations.Count(i => i.Identifier == "folie");

        view.WaitForAssertion(() => Assert.Equal(1, Flights()));
        view.Render(p => p.Add(s => s.Class, "gross"));
        Assert.Equal(1, Flights());
        slide.Title = "Lage im Norden";
        view.Render(p => p.Add(s => s.Slide, slide));
        view.WaitForAssertion(() => Assert.Equal(2, Flights()));
    }

    [Fact]
    public async Task Only_a_chapter_carries_a_number()
    {
        await using var context = Context();

        var slide = context.Render<SlideView>(p => p.Add(s => s.Slide, Slide(SlideLayout.Section)).Add(s => s.Chapter, 3));

        Assert.Equal("3", slide.Find(".slide-ziffer").TextContent);
    }

    [Fact]
    public async Task A_slide_follows_the_deck_until_it_chooses_for_itself()
    {
        await using var context = Context();
        var deck = new DeckDesign(SlideTone.Blue, SlideTypeface.Narrow, SlideTransition.Curtain, SlideTempo.Fast);
        var own = Slide(SlideLayout.TitleText);
        (own.Tone, own.Transition, own.Alignment) = (SlideTone.Sand, SlideTransition.Impact, SlideAlignment.Center);

        var follows = context.Render<SlideView>(p => p.Add(s => s.Slide, Slide(SlideLayout.TitleText)).AddCascadingValue(deck)).Find(".slide");
        var chooses = context.Render<SlideView>(p => p.Add(s => s.Slide, own).AddCascadingValue(deck)).Find(".slide");

        Assert.Contains("slide--ton-blau", follows.ClassList);
        Assert.Contains("slide--schrift-schmal", follows.ClassList);
        Assert.Equal(("vorhang", "schnell"), (follows.GetAttribute("data-uebergang"), follows.GetAttribute("data-tempo")));
        Assert.Contains("slide--ton-sand", chooses.ClassList);
        Assert.Contains("slide--an-mitte", chooses.ClassList);
        Assert.Equal("einschlag", chooses.GetAttribute("data-uebergang"));
    }

    [Fact]
    public async Task A_picture_stands_behind_words_only_when_chosen_and_never_on_paper()
    {
        await using var context = Context();
        var slide = Slide(SlideLayout.Title, "b1");
        Assert.Empty(context.Render<SlideView>(p => p.Add(s => s.Slide, slide)).FindAll(".slide-grundbild"));

        slide.Backdrop = true;
        Assert.Single(context.Render<SlideView>(p => p.Add(s => s.Slide, slide)).FindAll(".slide-grundbild img"));
        Assert.Empty(context.Render<SlideView>(p => p.Add(s => s.Slide, slide).Add(s => s.Paper, true)).FindAll(".slide-grundbild"));

        slide.Layout = SlideLayout.Image;
        Assert.Empty(context.Render<SlideView>(p => p.Add(s => s.Slide, slide)).FindAll(".slide-grundbild"));
    }

    [Fact]
    public async Task The_next_point_comes_without_drawing_the_slide_anew()
    {
        await using var context = Context(out var module);
        var view = context.Render<SlideView>(p => p.Add(s => s.Slide, Slide(SlideLayout.TitleText)).Add(s => s.Living, true).Add(s => s.Step, 0));
        view.WaitForAssertion(() => Assert.Single(module.Invocations, i => i.Identifier == "folie"));

        view.Render(p => p.Add(s => s.Step, 1));

        view.WaitForAssertion(() => Assert.Single(module.Invocations, i => i.Identifier == "schritt"));
        Assert.Single(module.Invocations, i => i.Identifier == "folie");
        Assert.Equal("1", view.Find(".slide").GetAttribute("data-schritt"));
    }

    [Fact]
    public async Task Every_transition_is_known_to_the_script()
    {
        await using var context = Context();
        var script = Read("wwwroot/nr/folien.js");
        foreach (var way in Enum.GetValues<SlideTransition>().Except([SlideTransition.Dots, SlideTransition.Cut]))
        {
            var slide = Slide(SlideLayout.TitleText);
            slide.Transition = way;
            var word = context.Render<SlideView>(p => p.Add(s => s.Slide, slide)).Find(".slide").GetAttribute("data-uebergang");
            Assert.Contains($"    {word}: (next, old, pace", script, StringComparison.Ordinal);
        }
    }

    private static string Read(string relative, [CallerFilePath] string here = "")
        => File.ReadAllText(Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website", relative)));

    [Fact]
    public void Whoever_wants_less_motion_gets_still_slides()
    {
        var script = Read("wwwroot/nr/folien.js");
        Assert.Contains("prefers-reduced-motion: reduce", script, StringComparison.Ordinal);
        Assert.Contains(".nr.calm", script, StringComparison.Ordinal);
    }

    [Fact]
    public void On_a_phone_the_live_slide_reaches_both_edges()
    {
        Assert.Matches(@"@media screen and \(max-width: 599\.98px\) \{\s*:where\(\.nr\) \.live \.vorn-folie \{ margin-inline: calc\(-1 \* var\(--edge\)\);",
            Read("wwwroot/nr/nullradix.css"));
        var page = Read("Components/Pages/Presentations/PresentationLive.razor");
        Assert.Contains("class=\"ganzseite vortrag live\"", page, StringComparison.Ordinal);
        Assert.Contains("class=\"vorn-folie\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public void Pasted_colours_do_not_reach_the_printed_slide()
        => Assert.Matches(@"\.slide--papier \.slide-body ::deep \[style\] \{[^}]*color: inherit !important;[^}]*background: none !important",
            Read("Components/Pages/Presentations/Shared/SlideView.razor.css"));

    [Fact]
    public void The_figure_in_a_ring_stays_on_one_line()
        => Assert.Matches(@"#zahl-gross \{[^}]*white-space: nowrap", Read("wwwroot/nr/nullradix.css"));
}
