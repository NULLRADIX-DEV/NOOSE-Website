using System.Globalization;
using System.Text;
using NOOSE_Website.Models.Scenes;

namespace NOOSE_Website.Models.People;

/// <summary>Known places of the game map with their spot on the stage map.</summary>
public static class MapPlaces
{
    // both axes from 0 to 1 inside the stage's coast
    private static readonly MapPin[] Places =
    [
        new("Paleto Bay", 0.46, 0.10), new("Mount Chiliad", 0.52, 0.20), new("Grapeseed", 0.69, 0.20),
        new("Fort Zancudo", 0.29, 0.40), new("Lago Zancudo", 0.31, 0.38), new("Stab City", 0.60, 0.31),
        new("Alamo Sea", 0.58, 0.32), new("Sandy Shores", 0.66, 0.36), new("Harmony", 0.52, 0.38),
        new("Grand Senora Desert", 0.55, 0.42), new("Bolingbroke", 0.64, 0.46), new("Great Chaparral", 0.42, 0.48),
        new("Tongva Hills", 0.32, 0.48), new("Humane Labs", 0.76, 0.40), new("Chumash", 0.28, 0.55),
        new("Galileo-Observatorium", 0.58, 0.56), new("Vinewood Hills", 0.48, 0.58), new("Richman", 0.37, 0.62),
        new("Vinewood", 0.53, 0.63), new("Pacific Bluffs", 0.27, 0.64), new("Mirror Park", 0.70, 0.65),
        new("Hawick", 0.58, 0.66), new("Burton", 0.47, 0.67), new("Rockford Hills", 0.42, 0.67),
        new("Morningwood", 0.36, 0.67), new("Alta", 0.57, 0.69), new("East Vinewood", 0.66, 0.62),
        new("Del Perro", 0.32, 0.70), new("Pillbox Hill", 0.53, 0.72), new("Legion Square", 0.55, 0.73),
        new("Textile City", 0.57, 0.75), new("Little Seoul", 0.43, 0.74), new("Murrieta Heights", 0.69, 0.74),
        new("Vespucci", 0.33, 0.75), new("Vespucci Canals", 0.35, 0.74), new("Mission Row", 0.58, 0.76),
        new("Vespucci Beach", 0.30, 0.77), new("La Mesa", 0.66, 0.78), new("Strawberry", 0.50, 0.80),
        new("La Puerta", 0.43, 0.81), new("El Burro Heights", 0.72, 0.82), new("Davis", 0.52, 0.84),
        new("Rancho", 0.62, 0.83), new("Grove Street", 0.54, 0.85), new("Cypress Flats", 0.63, 0.87),
        new("Flughafen", 0.42, 0.89), new("LSIA", 0.42, 0.89), new("Elysian Island", 0.56, 0.93),
        new("Terminal", 0.62, 0.93),
    ];

    private static readonly HashSet<string> Suffixes = new(StringComparer.Ordinal)
    {
        "street", "st", "road", "rd", "avenue", "ave", "boulevard", "blvd", "drive", "dr", "lane", "way", "strasse", "str",
    };

    private static readonly (string Words, MapPin Pin)[] Index =
        Places.Select(p => (Normalize(p.Name), p)).OrderByDescending(p => p.p.Name.Length).ToArray();

    /// <summary>The longest known place the text names, else null.</summary>
    public static MapPin? Find(string location)
    {
        if (string.IsNullOrWhiteSpace(location))
        {
            return null;
        }

        var words = Normalize(location);
        foreach (var (name, pin) in Index)
        {
            if (words.Contains(name, StringComparison.Ordinal))
            {
                return pin;
            }
        }

        return null;
    }

    // " word word ", lower case, no accents, no street suffixes; the outer spaces keep matches to whole words
    private static string Normalize(string text)
    {
        var letters = new StringBuilder(text.Length);
        foreach (var c in text.Normalize(NormalizationForm.FormD))
        {
            if (char.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (c is 'ß')
            {
                letters.Append("ss");
            }
            else
            {
                letters.Append(char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : ' ');
            }
        }

        var kept = letters.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(w => !Suffixes.Contains(w));
        return $" {string.Join(' ', kept)} ";
    }
}
