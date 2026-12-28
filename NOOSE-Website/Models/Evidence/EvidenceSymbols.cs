namespace NOOSE_Website.Models.Evidence;

/// <summary>What an item looks like in the room; the names are the bodies of kammer-dinge.js.</summary>
public static class EvidenceSymbols
{
    /// <summary>The box for everything else.</summary>
    public const string Box = "kiste";

    // first match wins, so the narrow words stand before the wide ones
    private static readonly (string Symbol, string[] Stems)[] Words =
    [
        ("munition", ["munition", "patrone", "magazin", "kaliber", "schrotkugel", "ammo"]),
        ("messer", ["messer", "machete", "dolch", "klinge", "säbel", "axt"]),
        ("gewehr", ["gewehr", "flinte", "rifle", "shotgun", "karabiner", "sturmwaffe", "sniper", "maschinenpistole", "smg"]),
        ("waffe", ["pistol", "revolver", "waffe", "schlagring", "schlagstock", "taser", "granate", "schalldämpfer"]),
        ("schutz", ["weste", "schutz", "helm", "panzerung"]),
        ("medizin", ["medizin", "medikit", "verband", "sanität", "arznei", "spritze", "tablette", "erste hilfe", "bandage"]),
        ("schluessel", ["schlüssel", "dietrich", "keycard", "zugangskarte"]),
        ("schmuck", ["schmuck", "ring", "kette", "diamant", "juwel", "goldbarren", "armbanduhr", "uhr"]),
        ("geld", ["geld", "dollar", "banknote", "wert", "münze"]),
        ("telefon", ["telefon", "handy", "phone", "funk", "kommunikation", "sim-karte"]),
        ("rechner", ["laptop", "computer", "rechner", "tablet", "elektronik", "datenträger", "festplatte", "usb", "kamera"]),
        ("papier", ["dokument", "papier", "ausweis", "akte", "vertrag", "urkunde", "schein", "notiz", "karte", "buch"]),
        ("teil", ["fahrzeug", "reifen", "felge", "motor", "turbo", "auspuff", "kennzeichen", "autoteil", "bremse"]),
        ("werkzeug", ["werkzeug", "schrauben", "zange", "hammer", "bohrer", "brecheisen", "säge", "schweiß", "einbruch"]),
        ("flasche", ["flasche", "alkohol", "whisk", "bier", "wein", "wodka", "getränk", "wasser", "cola", "saft"]),
        ("essen", ["essen", "lebensmittel", "verpflegung", "apfel", "brot", "burger", "fisch", "chips", "obst"]),
        ("kleidung", ["kleidung", "bekleidung", "jacke", "hose", "hemd", "maske", "handschuh", "textil", "uniform", "schuh"]),
        ("droge", ["drog", "kokain", "heroin", "meth", "cannabis", "weed", "marihuana", "ecstasy", "opium", "ketamin", "betäub", "rausch", "narkot"]),
    ];

    /// <summary>Every symbol there is.</summary>
    public static IReadOnlyList<string> All { get; } = [.. Words.Select(w => w.Symbol), Box];

    /// <summary>The symbol of an item: its name says more than its category.</summary>
    public static string Of(string name, string? category) => Match(name) ?? Match(category) ?? Box;

    private static string? Match(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }
        foreach (var (symbol, stems) in Words)
        {
            if (stems.Any(stem => Holds(text, stem)))
            {
                return symbol;
            }
        }
        return null;
    }

    // short stems only at the start or end of a word, else "Bringdienst" holds a ring
    private static bool Holds(string text, string stem)
    {
        for (var at = text.IndexOf(stem, StringComparison.OrdinalIgnoreCase); at >= 0;
             at = text.IndexOf(stem, at + 1, StringComparison.OrdinalIgnoreCase))
        {
            var starts = at == 0 || !char.IsLetter(text[at - 1]);
            var ends = at + stem.Length == text.Length || !char.IsLetter(text[at + stem.Length]);
            if (stem.Length > 4 || starts || (ends && stem.Length > 3))
            {
                return true;
            }
        }
        return false;
    }
}
