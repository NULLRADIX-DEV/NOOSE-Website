using NOOSE_Website.Data.Entities.Presentations;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Presentations;

namespace NOOSE_Website.Tests.Models;

/// <summary>Points of a slide are counted as the page shows them, and going on passes each one.</summary>
public sealed class SlideStepsTests
{
    private static PresentationSlide Slide(string? body, SlideBuild build = SlideBuild.Steps, SlideLayout layout = SlideLayout.TitleText)
        => new() { Layout = layout, Build = build, BodyHtml = body };

    [Theory]
    [InlineData("<ul><li>Eins</li><li>Zwei</li></ul>", 2)]
    [InlineData("<p>Davor</p><ol><li>Eins</li><li>Zwei</li></ol><p><br></p>", 3)]
    [InlineData("<p><img src=\"/dateien/textbilder/a\"></p>", 1)]
    [InlineData("<p> </p>", 0)]
    [InlineData(null, 0)]
    public void Every_point_with_something_to_see_counts(string? body, int points) => Assert.Equal(points, SlideSteps.Count(Slide(body)));

    [Fact]
    public void Without_steps_or_on_another_layout_everything_stands_at_once()
    {
        Assert.Equal(0, SlideSteps.Count(Slide("<p>Eins</p>", SlideBuild.AtOnce)));
        Assert.Equal(0, SlideSteps.Count(Slide("<p>Eins</p>", layout: SlideLayout.Title)));
        Assert.Equal(0, SlideSteps.Count(null));
    }

    [Fact]
    public void Going_on_passes_each_point_and_going_back_finds_them_all_shown()
    {
        PresentationSlide[] deck = [Slide("<p>A</p>", SlideBuild.AtOnce), Slide("<ul><li>Eins</li><li>Zwei</li></ul>"), Slide("<p>Ende</p>", SlideBuild.AtOnce)];
        var way = new List<(int, int)>();
        for ((int Index, int Step)? at = (0, 0); at is { } here; at = SlideSteps.Next(deck, here.Index, here.Step, true))
        {
            way.Add(here);
        }

        Assert.Equal([(0, 0), (1, 0), (1, 1), (1, 2), (2, 0)], way);
        Assert.Equal((1, 2), SlideSteps.Next(deck, 2, 0, false));
        Assert.Equal((0, 0), SlideSteps.Next(deck, 1, 0, false));
        Assert.Null(SlideSteps.Next(deck, 0, 0, false));
    }

    // text got shorter
    [Fact]
    public void A_step_past_the_last_point_goes_to_the_next_slide()
        => Assert.Equal((1, 0), SlideSteps.Next([Slide("<p>A</p>"), Slide("<p>B</p>")], 0, 7, true));
}
