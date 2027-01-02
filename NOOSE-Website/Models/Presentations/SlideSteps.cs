using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using NOOSE_Website.Data.Entities.Presentations;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Models.Presentations;

/// <summary>The points of a slide that come one after the other.</summary>
/// <remarks>Counts the same blocks as <c>blocksOf</c> in nr/folien.js.</remarks>
public static class SlideSteps
{
    /// <summary>How often the presenter goes on before the next slide; 0 when everything stands at once.</summary>
    public static int Count(PresentationSlide? slide)
    {
        if (slide is not { Build: SlideBuild.Steps, BodyHtml: { Length: > 0 } html } || !PresentationDisplay.HasSteps(slide.Layout))
        {
            return 0;
        }
        var body = new HtmlParser().ParseDocument(html).Body;
        return body?.Children.SelectMany(c => c.LocalName is "ul" or "ol" ? c.Children : Enumerable.Repeat(c, 1))
            .Count(c => c.TextContent.Trim().Length > 0 || c.QuerySelector("img") is not null) ?? 0;
    }

    /// <summary>Slide and point after going on, or back; null at either end.</summary>
    public static (int Index, int Step)? Next(IReadOnlyList<PresentationSlide> slides, int index, int step, bool forward)
    {
        if (index < 0 || index >= slides.Count)
        {
            return null;
        }
        var points = Count(slides[index]);
        var shown = Math.Min(step, points);
        if (forward)
        {
            return shown < points ? (index, shown + 1) : index + 1 < slides.Count ? (index + 1, 0) : null;
        }
        return shown > 0 ? (index, shown - 1) : index > 0 ? (index - 1, Count(slides[index - 1])) : null;
    }
}
