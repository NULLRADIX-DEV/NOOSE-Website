using System.Globalization;
using System.Text.RegularExpressions;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Nr;

/// <summary>German sentences for list rows: days, places and the one-line summary.</summary>
public static partial class ListWording
{
    /// <summary>Longest summary.</summary>
    public const int SummaryLimit = 160;

    // longer text is a note, not a place
    private const int PlaceLimit = 40;

    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");
    private static readonly string[] Numbers = ["zwei", "drei", "vier", "fünf", "sechs"];

    private static readonly HashSet<string> Abbreviations = new(StringComparer.OrdinalIgnoreCase)
    {
        "bzw", "bspw", "ca", "co", "dr", "etc", "evtl", "ggf", "inkl", "jr", "mio", "mr", "mrs", "ms", "nr", "prof",
        "sog", "st", "vgl",
    };

    private static readonly string[] Prepositions = ["Am ", "An ", "Auf ", "Bei ", "Beim ", "Hinter ", "Im ", "In ", "Nahe ", "Neben ", "Unter ", "Vor "];

    [GeneratedRegex(@"[.!?](?=\s|$)")]
    private static partial Regex SentenceEnd();

    /// <summary>First sentence of a description as plain text, cut at a word; null when there is none.</summary>
    public static string? Summary(string? description)
    {
        var text = MentionParser.Strip(HtmlCleanup.PlainText(description));
        if (text.Length == 0)
        {
            return null;
        }

        if (SentenceLength(text) is > 0 and var length)
        {
            text = text[..length];
        }

        if (text.Length <= SummaryLimit)
        {
            return text;
        }
        var cut = text.LastIndexOf(' ', SummaryLimit - 1);
        return text[..(cut > 0 ? cut : SummaryLimit - 1)].TrimEnd(',', ';', ':') + "…";
    }

    /// <summary>Characters of the first sentence with its end mark; 0 without one.</summary>
    public static int SentenceLength(string text)
    {
        foreach (Match end in SentenceEnd().Matches(text))
        {
            if (end.Value != "." || ClosesSentence(text, end.Index))
            {
                return end.Index + 1;
            }
        }
        return 0;
    }

    /// <summary>"zwei" to "sechs", above that and below in digits.</summary>
    public static string Count(int number)
        => number is >= 2 and <= 6 ? Numbers[number - 2] : number.ToString(CultureInfo.InvariantCulture);

    /// <summary>"Heute", "Gestern", "Vor drei Tagen" or "Am 24. Dezember".</summary>
    public static string Day(DateTime utc, DateTime nowUtc)
    {
        var (day, today) = (Local(utc), Local(nowUtc));
        return (today.DayNumber - day.DayNumber) switch
        {
            <= 0 => "Heute",
            1 => "Gestern",
            var ago and <= 6 => $"Vor {Numbers[ago - 2]} Tagen",
            _ => $"Am {Date(day, today)}",
        };
    }

    /// <summary>When and where someone was last seen.</summary>
    public static string Seen(DateTime seenUtc, string? place, DateTime nowUtc)
        => Where(place) is { } where
            ? $"{Day(seenUtc, nowUtc)} {where} gesehen"
            : $"{Day(seenUtc, nowUtc)} gesehen";

    /// <summary>When a record last changed.</summary>
    public static string Changed(DateTime utc, DateTime nowUtc) => $"{Day(utc, nowUtc)} geändert";

    /// <summary>"seit heute", "seit drei Tagen" or "seit dem 3. Dezember".</summary>
    public static string Since(DateTime utc, DateTime nowUtc)
    {
        var (day, today) = (Local(utc), Local(nowUtc));
        return (today.DayNumber - day.DayNumber) switch
        {
            <= 0 => "seit heute",
            1 => "seit gestern",
            var ago and <= 6 => $"seit {Numbers[ago - 2]} Tagen",
            _ => $"seit dem {Date(day, today)}",
        };
    }

    /// <summary>"heute", "morgen", "in drei Tagen" or "am 3. Januar 2027".</summary>
    public static string Until(DateTime utc, DateTime nowUtc)
    {
        var (day, today) = (Local(utc), Local(nowUtc));
        return (day.DayNumber - today.DayNumber) switch
        {
            <= 0 => "heute",
            1 => "morgen",
            var ahead and <= 6 => $"in {Numbers[ahead - 2]} Tagen",
            _ => $"am {Date(day, today)}",
        };
    }

    /// <summary>A free-text place with its preposition; null when it names none.</summary>
    public static string? Where(string? place)
    {
        var name = place?.Split(',', '(')[0].Trim().TrimEnd('.');
        if (string.IsNullOrEmpty(name) || name.Length > PlaceLimit || name.Equals("unbekannt", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        if (Prepositions.Any(p => name.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
        {
            return char.ToLowerInvariant(name[0]) + name[1..];
        }

        bool Ends(params string[] endings) => endings.Any(e => name.EndsWith(e, StringComparison.OrdinalIgnoreCase));

        var preposition = Ends("Island", "Insel") ? "auf"
            : Ends("Highway", "Freeway", "Anwesen", "Gelände", "Parkplatz", "Dach") ? "auf dem"
            : name.StartsWith("Route ", StringComparison.OrdinalIgnoreCase) ? "auf der"
            : Ends("Street", "Road", "Avenue", "Boulevard", "Drive", "straße") ? "in der"
            : Ends("Hafen", "Beach", "Pier", "Strand") ? "am"
            : Ends("Hangar", "Clubhaus", "Lagerhaus") ? "im"
            : "in";
        return $"{preposition} {name}";
    }

    // no dot of a date, an initial or an abbreviation
    private static bool ClosesSentence(string text, int dot)
    {
        var start = dot;
        while (start > 0 && char.IsLetterOrDigit(text[start - 1]))
        {
            start--;
        }
        var word = text[start..dot];
        return word.Length != 1 && !(word.Length > 0 && word.All(char.IsDigit)) && !Abbreviations.Contains(word);
    }

    private static DateOnly Local(DateTime utc)
        => DateOnly.FromDateTime(DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime());

    // day and month stay on one line
    private static string Date(DateOnly day, DateOnly today)
        => $"{day.Day}.\u00a0{day.ToString(day.Year == today.Year ? "MMMM" : "MMMM yyyy", German)}";
}
