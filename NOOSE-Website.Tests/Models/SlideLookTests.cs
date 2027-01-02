using NOOSE_Website.Data.Entities.Presentations;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Presentations;

namespace NOOSE_Website.Tests.Models;

/// <summary>Words of a slide are as large as they fit, and a very long text divides before it gets too small.</summary>
public sealed class SlideLookTests
{
    private static PresentationSlide Slide(SlideLayout layout, string? title, string? body = null) => new() { Layout = layout, Title = title, BodyHtml = body };

    private static string Paragraphs(int count, int letters)
        => string.Concat(Enumerable.Repeat($"<p>{string.Join(' ', Enumerable.Repeat("Wort", letters / 5))}</p>", count));

    [Fact]
    public void A_long_title_shrinks_and_no_word_leaves_the_slide()
    {
        var small = SlideLook.Of(Slide(SlideLayout.Title, "Lagebild"));
        var large = SlideLook.Of(Slide(SlideLayout.Title, "Lagebild zum Waffenschmuggel über den Hafen und die beiden Zufahrten im Süden der Stadt"));
        var word = SlideLook.Of(Slide(SlideLayout.Title, "Betäubungsmittelkriminalitätsbekämpfung"));

        Assert.Equal(13, small.Heading);
        Assert.True(large.Heading < small.Heading);
        Assert.True(39 * 0.6 * word.Heading <= 88);
    }

    [Fact]
    public void Text_is_large_while_there_is_room_and_divides_when_there_is_none()
    {
        var little = SlideLook.Of(Slide(SlideLayout.TitleText, "Funk", "<p>Kurz und sachlich.</p>"));
        var much = SlideLook.Of(Slide(SlideLayout.TitleText, "Funk", Paragraphs(9, 200)));

        Assert.Equal((4.2, 1), (little.Body, little.Columns));
        Assert.Equal(2, much.Columns);
        Assert.InRange(much.Body, 1, SlideLook.Comfortable);
        Assert.Equal(1, SlideLook.Of(Slide(SlideLayout.TextImageLeft, "Funk", Paragraphs(9, 200))).Columns);
    }

    [Fact]
    public void Sizes_are_written_with_a_point_whatever_the_language()
    {
        var before = Thread.CurrentThread.CurrentCulture;
        Thread.CurrentThread.CurrentCulture = System.Globalization.CultureInfo.GetCultureInfo("de-DE");
        try
        {
            Assert.Equal("--kopf:5.6cqw;--schrift:4.2cqw", new SlideLook(5.6, 4.2, 1).Style);
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = before;
        }
    }

    [Fact]
    public void Chapters_are_counted_through_the_deck()
    {
        PresentationSlide[] deck = [Slide(SlideLayout.Title, "A"), Slide(SlideLayout.Section, "B"), Slide(SlideLayout.TitleText, "C"), Slide(SlideLayout.Section, "D")];

        Assert.Equal([null, 1, null, 2], Enumerable.Range(0, 4).Select(i => SlideLook.Chapter(deck, i)));
        Assert.Null(SlideLook.Chapter(deck, 9));
    }

    [Fact]
    public void A_wide_heading_gets_smaller_and_a_narrow_one_larger()
    {
        var slide = Slide(SlideLayout.Title, "Lagebild zum Waffenschmuggel");

        Assert.True(SlideLook.Of(slide, SlideTypeface.Wide).Heading < SlideLook.Of(slide).Heading);
        Assert.True(SlideLook.Of(slide, SlideTypeface.Narrow).Heading > SlideLook.Of(slide).Heading);
    }

    // numbers are stored
    [Fact]
    public void The_choices_of_a_design_keep_their_numbers_and_names()
    {
        static void Check<T>(int count, Func<T, string> name) where T : struct, Enum
        {
            Assert.Equal(Enumerable.Range(0, count), Enum.GetValues<T>().Select(v => Convert.ToInt32(v)));
            Assert.All(Enum.GetValues<T>(), v => Assert.NotEqual("—", name(v)));
        }

        Check<SlideTone>(6, PresentationDisplay.Name);
        Check<SlideTypeface>(4, PresentationDisplay.Name);
        Check<SlideTransition>(9, PresentationDisplay.Name);
        Check<SlideTempo>(3, PresentationDisplay.Name);
        Check<SlideAlignment>(4, PresentationDisplay.Name);
        Check<SlideBuild>(2, PresentationDisplay.Name);
        Assert.Equal(new DeckDesign(), DeckDesign.Of(new Presentation()));
    }

    // numbers are stored
    [Fact]
    public void The_layouts_keep_their_numbers_and_every_one_has_a_name()
    {
        Assert.Equal([0, 1, 2, 3, 4, 5, 6, 7, 8, 9], Enum.GetValues<SlideLayout>().Select(l => (int)l));
        Assert.Equal(SlideLayout.PdfPage, (SlideLayout)6);
        Assert.All(Enum.GetValues<SlideLayout>(), l => Assert.NotEqual("—", PresentationDisplay.Name(l)));
        Assert.Equal(Enum.GetValues<SlideLayout>().Where(l => l != SlideLayout.PdfPage).Order(), PresentationDisplay.EditableLayouts.Order());
    }
}
