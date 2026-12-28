using System.Globalization;
using System.Text.RegularExpressions;
using NOOSE_Website.Data.Entities.Presentations;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Presentations;

/// <summary>How large the words of a slide stand, in hundredths of its width; the same for thumbnail, projector and paper.</summary>
/// <param name="Columns">Two when a long text would get too small in one.</param>
public sealed partial record SlideLook(double Heading, double Body, int Columns)
{
    /// <summary>Text from the last row of a room is still read at this size.</summary>
    public const double Comfortable = 2.5;

    private const double Crowded = 2;

    private static readonly double[] Titles = [13, 11.5, 10, 9, 8, 7, 6, 5.2, 4.4, 3.8, 3.2];
    private static readonly double[] Figures = [22, 19, 16, 13, 11, 9, 7.5, 6, 5, 4.2];
    private static readonly double[] Headings = [5.6, 5, 4.4, 3.8, 3.2, 2.8];
    private static readonly double[] SmallHeadings = [3.2, 2.8, 2.4];
    private static readonly double[] Texts = [4.2, 3.8, 3.4, 3.1, 2.8, 2.5, 2.25, 2, 1.8, 1.6, 1.45, 1.3, 1.15, 1];
    private static readonly double[] Quotes = [6.4, 5.6, 5, 4.4, 3.8, 3.3, 2.9, 2.5, 2.2, 1.9, 1.6];
    private static readonly double[] Lines = [3.4, 3, 2.7, 2.4, 2.1, 1.8, 1.6];

    // the drawn room of a slide, its margins left out
    private const double Width = 88;
    private const double Half = 41;
    private const double Height = 43;
    private const double PictureHeight = 22;

    [GeneratedRegex(@"</(?:p|li|h[1-6]|tr|div|blockquote|pre)>|<br\s*/?>", RegexOptions.IgnoreCase)]
    private static partial Regex BlockEnd();

    [GeneratedRegex(@"<(td|th)\b[^>]*>(.*?)</\1>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex Cell();

    [GeneratedRegex(@"</?p\b[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex Paragraph();

    [GeneratedRegex(@"<img\b", RegexOptions.IgnoreCase)]
    private static partial Regex Picture();

    public static SlideLook Of(PresentationSlide slide)
    {
        var (lengths, pictures) = Measure(slide.BodyHtml);
        var title = slide.Title?.Trim() ?? string.Empty;
        switch (slide.Layout)
        {
            case SlideLayout.Title or SlideLayout.End:
                return new(Word(Titles, title, Width, 26), Text(Lines, lengths, pictures, 76, 12), 1);
            case SlideLayout.Section:
                return new(Word(Titles, title, 54, 26), Text(Lines, lengths, pictures, 54, 14), 1);
            case SlideLayout.Number:
                return new(Word(Figures, title, Width, 25), Text(Lines, lengths, pictures, 76, 14), 1);
            case SlideLayout.Quote:
                return new(Word([3, 2.6, 2.2, 1.9], title, 65, 4), Text(Quotes, lengths, pictures, 65, 32), 1);
            case SlideLayout.TextImageLeft or SlideLayout.TextImageRight:
                var narrow = Word(Headings, title, Half, 13);
                return new(narrow, Text(Texts, lengths, pictures, Half, Height - HeadHeight(narrow, title, Half)), 1);
            default:
                var wide = Plain(title, lengths, pictures, Word(Headings, title, Width, 12));
                // a very full slide gives room of its heading to the text
                return wide.Body >= Crowded ? wide : Plain(title, lengths, pictures, Word(SmallHeadings, title, Width, 7));
        }
    }

    private static SlideLook Plain(string title, IReadOnlyList<int> lengths, int pictures, double head)
    {
        var room = Height - HeadHeight(head, title, Width);
        var one = Text(Texts, lengths, pictures, Width, room);
        // columns only where one would be hard to read and there is something to divide
        if (one >= Comfortable || lengths.Count < 2)
        {
            return new(head, one, 1);
        }
        var two = Text(Texts, lengths, pictures, Half, room * 1.8);
        return two >= one ? new(head, two, 2) : new(head, one, 1);
    }

    /// <summary>The sizes as custom properties of the slide.</summary>
    public string Style => string.Create(CultureInfo.InvariantCulture, $"--kopf:{Heading}cqw;--schrift:{Body}cqw");

    /// <summary>Place among the chapters of the deck, from 1; null for a slide that opens none.</summary>
    public static int? Chapter(IReadOnlyList<PresentationSlide> slides, int index)
        => index < 0 || index >= slides.Count || slides[index].Layout != SlideLayout.Section
            ? null
            : slides.Take(index + 1).Count(s => s.Layout == SlideLayout.Section);

    // letters of every block, and the pictures between them
    private static (IReadOnlyList<int> Lengths, int Pictures) Measure(string? html)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return ([], 0);
        }
        // the cells of a row stand beside each other
        var rows = Cell().Replace(html, m => Paragraph().Replace(m.Groups[2].Value, " ") + " ");
        return (BlockEnd().Split(rows).Select(b => HtmlCleanup.PlainText(b).Length).Where(n => n > 0).ToList(), Picture().Count(html));
    }

    private static double HeadHeight(double size, string title, double width)
        => title.Length == 0 ? 0 : Math.Ceiling(title.Length * 0.52 * size / width) * size * 1.12 + 3;

    // the largest size at which every word fits a line and all lines the room
    private static double Word(double[] sizes, string text, double width, double height)
    {
        var longest = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Select(w => w.Length).DefaultIfEmpty(0).Max();
        foreach (var size in sizes)
        {
            var lines = Math.Ceiling(text.Length * 0.56 * size / width);
            if (longest * 0.6 * size <= width && lines * size * 1.05 <= height)
            {
                return size;
            }
        }
        return sizes[^1];
    }

    private static double Text(double[] sizes, IReadOnlyList<int> lengths, int pictures, double width, double height)
    {
        foreach (var size in sizes)
        {
            var letters = width / (0.5 * size);
            var used = lengths.Sum(n => Math.Ceiling(n / letters) * 1.4 * size + 0.55 * size) + pictures * PictureHeight;
            if (used <= height)
            {
                return size;
            }
        }
        return sizes[^1];
    }
}
