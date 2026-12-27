namespace NOOSE_Website.Models.People;

/// <summary>Chip labels of the look builder, the words of TEILE and MERKMALE in gesicht.js.</summary>
public static class LookLabels
{
    private static readonly Dictionary<string, (string Name, string[] Choices)> Parts = new(StringComparer.Ordinal)
    {
        ["haar"] = ("Frisur",
        [
            "Glatze", "Geschoren", "Halbglatze", "Kurz", "Tolle", "Stacheln", "Irokese", "Locken", "Afro", "Bob", "Lang",
            "Pferdeschwanz", "Geflochtener Zopf", "Dutt", "Dreadlocks",
        ]),
        ["farbe"] = ("Haarfarbe", ["Schwarz", "Braun", "Rot", "Blond", "Grau", "Weiß", "Bunt gefärbt"]),
        ["bart"] = ("Bart", ["Kein Bart", "Stoppeln", "Schnurrbart", "Kinnbart", "Vollbart", "Langer Bart"]),
        ["kopf"] = ("Kopfform", ["Schmal", "Rund", "Kantig", "Länglich"]),
        ["nase"] = ("Nase", ["Klein", "Gerade", "Groß", "Hakennase", "Stupsnase"]),
        ["kinn"] = ("Kinn", ["Fliehend", "Markant", "Doppelkinn"]),
        ["brille"] = ("Brille", ["Keine Brille", "Brille", "Sonnenbrille"]),
        ["auf"] = ("Kopfbedeckung", ["Keine", "Kappe", "Mütze", "Hut", "Kapuze", "Helm"]),
        ["maske"] = ("Gesicht", ["Unverdeckt", "Tuch vor dem Gesicht", "Sturmhaube"]),
        ["statur"] = ("Statur", ["Schmal", "Kräftig"]),
    };

    /// <summary>Name of the marks row.</summary>
    public const string Marks = "Merkmale";

    /// <summary>Name of a part.</summary>
    public static string Part(string part) => Parts[part].Name;

    /// <summary>Keys and labels of a part, in vocabulary order.</summary>
    public static IReadOnlyList<(string Key, string Label)> Choices(string part)
        => PersonLook.Vocabulary.Single(v => v.Part == part).Choices
            .Zip(Parts[part].Choices, (choice, label) => (choice.Key, label))
            .ToList();

    /// <summary>Keys and labels of the marks.</summary>
    public static IReadOnlyList<(string Key, string Label)> MarkChoices()
        => PersonLook.MarkVocabulary.Select(c => (c.Key, c.Word!)).ToList();
}
