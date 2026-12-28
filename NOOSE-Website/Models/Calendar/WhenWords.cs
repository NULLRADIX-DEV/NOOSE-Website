using System.Globalization;
using NOOSE_Website.Models.Nr;

namespace NOOSE_Website.Models.Calendar;

/// <summary>Day, time, place and people of an appointment or a meeting in words; every time is local.</summary>
public static class WhenWords
{
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    private static readonly string[] Numbers =
        ["zwei", "drei", "vier", "fünf", "sechs", "sieben", "acht", "neun", "zehn", "elf", "zwölf"];

    private static readonly string[] Prepositions = ["am ", "an ", "auf ", "bei ", "beim ", "hinter ", "im ", "in ", "neben ", "unter ", "vor "];

    private static readonly string[] Neuter =
    [
        "raum", "zentrum", "büro", "saal", "gericht", "haus", "gebäude", "quartier", "department", "center", "hangar", "keller",
        "archiv", "labor", "hq",
    ];

    private static readonly string[] Feminine =
        ["station", "kammer", "halle", "zentrale", "garage", "kantine", "leitstelle", "wache", "schule", "bank"];

    // longer text is a note, not a place
    private const int PlaceLimit = 60;

    /// <summary>"zwei" to "zwölf", digits for the rest.</summary>
    /// <param name="figures">Digits for all of them, for pages that write no number as a word.</param>
    public static string Number(int number, bool figures = false)
        => !figures && number is >= 2 and <= 12 ? Numbers[number - 2] : number.ToString(CultureInfo.InvariantCulture);

    /// <summary>"19 Uhr" or "19:30 Uhr".</summary>
    public static string Clock(DateTime local)
        => local.Minute == 0 ? $"{local.Hour} Uhr" : $"{local.ToString("H:mm", CultureInfo.InvariantCulture)} Uhr";

    /// <summary>"Heute", "Übermorgen", "Am Donnerstag" within the coming week, else the date.</summary>
    public static string Day(DateTime day, DateTime now)
        => (day.Date - now.Date).Days switch
        {
            0 => "Heute",
            1 => "Morgen",
            2 => "Übermorgen",
            -1 => "Gestern",
            > 2 and <= 6 => $"Am {day.ToString("dddd", German)}",
            _ => $"Am {Date(day, now)}",
        };

    /// <summary>Day and clock; a whole day has none.</summary>
    public static string Start(DateTime start, bool wholeDay, DateTime now)
        => wholeDay ? $"{Day(start, now)}, den ganzen Tag" : $"{Day(start, now)} um {Clock(start)}";

    /// <summary>"19:00 bis 21:00", with the day where it ends on another one.</summary>
    public static string Span(DateTime start, DateTime? end, bool wholeDay)
    {
        if (wholeDay)
        {
            return end is { } last && last.Date > start.Date ? $"Ganztägig bis {Short(last)}" : "Ganztägig";
        }
        var from = Time(start);
        return end is not { } until ? $"Ab {from}"
            : until.Date == start.Date ? $"{from} bis {Time(until)}"
            : $"{from} bis {Short(until)}, {Time(until)}";
    }

    /// <summary>A free-text place with its preposition; null when it names none.</summary>
    public static string? At(string? place)
    {
        var name = place?.Split(',', '(')[0].Trim().TrimEnd('.');
        if (string.IsNullOrEmpty(name) || name.Length > PlaceLimit)
        {
            return null;
        }
        if (Prepositions.Any(p => name.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
        {
            return Lower(name);
        }
        var words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        // a numbered room goes without an article
        if (words.Length > 1 && char.IsDigit(words[^1][0]))
        {
            return $"in {name}";
        }
        foreach (var word in new[] { words[0], words[^1] })
        {
            if (Neuter.Any(e => word.EndsWith(e, StringComparison.OrdinalIgnoreCase)))
            {
                return $"im {name}";
            }
            if (Feminine.Any(e => word.EndsWith(e, StringComparison.OrdinalIgnoreCase)))
            {
                return $"in der {name}";
            }
            if (word.EndsWith("stand", StringComparison.OrdinalIgnoreCase))
            {
                return $"am {name}";
            }
        }
        return ListWording.Where(name);
    }

    /// <summary>The first names, the rest as a number.</summary>
    public static string Names(IReadOnlyList<string> names, int shown = 4, bool figures = false)
        => names.Count <= shown + 1
            ? string.Join(", ", names)
            : $"{string.Join(", ", names.Take(shown))} und {Number(names.Count - shown, figures)} weitere";

    /// <summary>"24. Dezember", the year only when it differs.</summary>
    public static string Date(DateTime day, DateTime now)
        => $"{day.Day}.\u00a0{day.ToString(day.Year == now.Year ? "MMMM" : "MMMM yyyy", German)}";

    public static string Time(DateTime local) => local.ToString("HH:mm", CultureInfo.InvariantCulture);

    public static string Short(DateTime local) => local.ToString("dd.MM.", CultureInfo.InvariantCulture);

    /// <summary>First letter small, for the middle of a sentence.</summary>
    public static string Lower(string text) => text.Length == 0 ? text : char.ToLower(text[0], German) + text[1..];

    /// <summary>First letter large, for the start of a sentence.</summary>
    public static string Upper(string text) => text.Length == 0 ? text : char.ToUpper(text[0], German) + text[1..];
}
