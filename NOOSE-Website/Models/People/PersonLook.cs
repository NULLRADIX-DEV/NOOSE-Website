using System.Text.Json;
using System.Text.Json.Serialization;

namespace NOOSE_Website.Models.People;

/// <summary>Hair style.</summary>
public enum HairStyle { Bald, Shaved, Receding, Short, Quiff, Spiky, Mohawk, Curls, Afro, Bob, Long, Ponytail, Braid, Bun, Dreadlocks }

/// <summary>Hair colour; kept in the data, not asked and not shown.</summary>
public enum HairColour { Black, Brown, Red, Blond, Grey, White, Dyed }

/// <summary>Beard.</summary>
public enum BeardStyle { None, Stubble, Moustache, Goatee, Full, Long }

/// <summary>Head shape.</summary>
public enum HeadShape { Narrow, Round, Square, Long }

/// <summary>Nose.</summary>
public enum NoseShape { Small, Straight, Large, Hooked, Upturned }

/// <summary>Chin.</summary>
public enum ChinShape { Receding, Strong, Double }

/// <summary>Eyewear.</summary>
public enum Eyewear { None, Glasses, Sunglasses }

/// <summary>Headwear.</summary>
public enum Headwear { None, Cap, Beanie, Hat, Hood, Helmet }

/// <summary>Face cover.</summary>
public enum FaceCover { Open, Scarf, Hood }

/// <summary>Build.</summary>
public enum BodyBuild { Slim, Sturdy }

/// <summary>Distinguishing marks.</summary>
public enum BodyMark { Scar, Brow, Earring, Tattoo }

/// <summary>What someone looks like; stored and drawn with the keys of gesicht.js.</summary>
[JsonConverter(typeof(PersonLookJsonConverter))]
public sealed record PersonLook
{
    public HairStyle? Hair { get; init; }
    public HairColour? Colour { get; init; }
    public BeardStyle? Beard { get; init; }
    public HeadShape? Shape { get; init; }
    public NoseShape? Nose { get; init; }
    public ChinShape? Chin { get; init; }
    public Eyewear? Glasses { get; init; }
    public Headwear? Headwear { get; init; }
    public FaceCover? Cover { get; init; }
    public BodyBuild? Build { get; init; }
    public IReadOnlyList<BodyMark> Marks { get; init; } = [];

    /// <summary>Hair, real headwear or a balaclava; less is no honest picture.</summary>
    public bool Drawable => Hair is not null || Headwear is not (null or People.Headwear.None) || Cover == FaceCover.Hood;

    /// <summary>One choice: its key and the word it adds to the description.</summary>
    public sealed record Choice(string Key, string? Word);

    private static readonly Choice[] HairChoices =
    [
        new("glatze", "Glatze"), new("geschoren", "geschorener Kopf"), new("halbglatze", "Halbglatze"), new("kurz", "kurze Haare"),
        new("tolle", "Tolle"), new("stacheln", "abstehende Haare"), new("irokese", "Irokese"), new("locken", "Locken"),
        new("afro", "Afro"), new("bob", "Bob"), new("lang", "lange Haare"), new("zopf", "Pferdeschwanz"),
        new("geflochten", "geflochtener Zopf"), new("dutt", "Dutt"), new("dreads", "Dreadlocks"),
    ];

    private static readonly Choice[] ColourChoices =
    [
        new("schwarz", "schwarzhaarig"), new("braun", "braunhaarig"), new("rot", "rothaarig"), new("blond", "blond"),
        new("grau", "grauhaarig"), new("weiss", "weißhaarig"), new("gefaerbt", "bunt gefärbt"),
    ];

    private static readonly Choice[] BeardChoices =
    [
        new("keiner", "kein Bart"), new("stoppeln", "Stoppeln"), new("schnurrbart", "Schnurrbart"),
        new("kinnbart", "Kinnbart"), new("voll", "Vollbart"), new("lang", "langer Bart"),
    ];

    private static readonly Choice[] ShapeChoices =
        [new("schmal", "schmaler Kopf"), new("rund", "runder Kopf"), new("kantig", "kantiger Kopf"), new("lang", "länglicher Kopf")];

    private static readonly Choice[] NoseChoices =
    [
        new("klein", "kleine Nase"), new("gerade", "gerade Nase"), new("gross", "große Nase"),
        new("haken", "Hakennase"), new("stups", "Stupsnase"),
    ];

    private static readonly Choice[] ChinChoices =
        [new("fliehend", "fliehendes Kinn"), new("markant", "markantes Kinn"), new("doppel", "Doppelkinn")];

    private static readonly Choice[] GlassesChoices = [new("keine", null), new("brille", "Brille"), new("sonne", "Sonnenbrille")];

    private static readonly Choice[] HeadwearChoices =
    [
        new("nichts", null), new("kappe", "Kappe"), new("muetze", "Mütze"), new("hut", "Hut"),
        new("kapuze", "Kapuze"), new("helm", "Helm"),
    ];

    private static readonly Choice[] CoverChoices = [new("frei", null), new("tuch", "Tuch vor dem Gesicht"), new("haube", "Sturmhaube")];

    private static readonly Choice[] BuildChoices = [new("schmal", "schmale Statur"), new("kraeftig", "kräftige Statur")];

    private static readonly Choice[] MarkChoices =
    [
        new("narbe", "Narbe auf der Wange"), new("braue", "Narbe an der Braue"),
        new("ohrring", "Ohrring"), new("tattoo", "Tattoo am Hals"),
    ];

    // stored, but asked and said no more
    private const string Kept = "farbe";

    // every stored part, in the order of Values
    private static readonly (string Part, IReadOnlyList<Choice> Choices)[] Parts =
    [
        ("haar", HairChoices), ("farbe", ColourChoices), ("bart", BeardChoices), ("kopf", ShapeChoices),
        ("nase", NoseChoices), ("kinn", ChinChoices), ("brille", GlassesChoices), ("auf", HeadwearChoices),
        ("maske", CoverChoices), ("statur", BuildChoices),
    ];

    /// <summary>Every part with its choices, in description order and in the order of the enum values.</summary>
    public static IReadOnlyList<(string Part, IReadOnlyList<Choice> Choices)> Vocabulary { get; }
        = Parts.Where(p => p.Part != Kept).ToArray();

    /// <summary>The marks, stored as a list under "merkmale".</summary>
    public static IReadOnlyList<Choice> MarkVocabulary => MarkChoices;

    // enum value per part
    private int?[] Values() =>
    [
        (int?)Hair, (int?)Colour, (int?)Beard, (int?)Shape, (int?)Nose,
        (int?)Chin, (int?)Glasses, (int?)Headwear, (int?)Cover, (int?)Build,
    ];

    /// <summary>The chosen key of a part, else null.</summary>
    public string? KeyOf(string part)
    {
        var index = PartIndex(part);
        return index >= 0 && Values()[index] is { } value ? Parts[index].Choices[value].Key : null;
    }

    /// <summary>A copy with one part chosen; null or an unknown key leaves it open.</summary>
    public PersonLook With(string part, string? key)
    {
        var index = PartIndex(part);
        if (index < 0)
        {
            return this;
        }

        var found = Parts[index].Choices.ToList().FindIndex(c => c.Key == key);
        int? value = found < 0 ? null : found;
        return index switch
        {
            0 => this with { Hair = (HairStyle?)value },
            1 => this with { Colour = (HairColour?)value },
            2 => this with { Beard = (BeardStyle?)value },
            3 => this with { Shape = (HeadShape?)value },
            4 => this with { Nose = (NoseShape?)value },
            5 => this with { Chin = (ChinShape?)value },
            6 => this with { Glasses = (Eyewear?)value },
            7 => this with { Headwear = (Headwear?)value },
            8 => this with { Cover = (FaceCover?)value },
            _ => this with { Build = (BodyBuild?)value },
        };
    }

    /// <summary>A copy with one mark set or cleared, in vocabulary order.</summary>
    public PersonLook WithMark(string key, bool on)
    {
        var index = MarkChoices.ToList().FindIndex(c => c.Key == key);
        if (index < 0)
        {
            return this;
        }

        var mark = (BodyMark)index;
        var marks = Marks.Where(m => m != mark);
        return this with { Marks = (on ? marks.Append(mark) : marks).Order().ToList() };
    }

    private static int PartIndex(string part)
    {
        for (var i = 0; i < Parts.Length; i++)
        {
            if (Parts[i].Part == part && part != Kept)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>Every part open again; what is only kept stays.</summary>
    public PersonLook Cleared() => new() { Colour = Colour };

    /// <summary>The look in words, as gesicht.js says it.</summary>
    public string Describe()
    {
        var words = Values()
            .Select((value, part) => value is { } v && Parts[part].Part != Kept ? Parts[part].Choices[v].Word : null)
            .Concat(Marks.Select(m => MarkChoices[(int)m].Word))
            .OfType<string>();
        var text = string.Join(", ", words);
        return text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];
    }

    /// <summary>The stored text; members without a value are left out.</summary>
    public string ToJson() => JsonSerializer.Serialize(this);

    /// <summary>The column value of a look; null when nothing is chosen.</summary>
    public static string? Stored(PersonLook? look) => look?.ToJson() is { } json && json != "{}" ? json : null;

    /// <summary>Stored fragments of the choices whose word contains the search text; none below three letters.</summary>
    public static IReadOnlyList<string> FragmentsFor(string? search)
    {
        var term = search?.Trim() ?? string.Empty;
        if (term.Length < 3)
        {
            return [];
        }

        // "kein Bart" answers only who asks for it
        var negated = term.Contains("kein", StringComparison.OrdinalIgnoreCase);
        bool Hit(Choice choice) => choice.Word is { } word && word.Contains(term, StringComparison.OrdinalIgnoreCase)
            && (negated || !word.StartsWith("kein", StringComparison.OrdinalIgnoreCase));

        // the key with its part, so "lang" hair never finds a long beard
        return Vocabulary
            .SelectMany(part => part.Choices.Where(Hit).Select(c => $"\"{part.Part}\":\"{c.Key}\""))
            .Concat(MarkChoices.Where(Hit).Select(c => $"\"{c.Key}\""))
            .ToList();
    }

    /// <summary>Reads the stored text; unknown values are dropped, broken text is null.</summary>
    public static PersonLook? Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            return Read(document.RootElement);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    internal static PersonLook? Read(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        int? Value(int part)
            => root.TryGetProperty(Parts[part].Part, out var entry) ? IndexOf(Parts[part].Choices, entry) : null;

        var marks = root.TryGetProperty("merkmale", out var list) && list.ValueKind == JsonValueKind.Array
            ? list.EnumerateArray().Select(e => IndexOf(MarkChoices, e)).OfType<int>().Distinct().Select(i => (BodyMark)i).ToList()
            : [];

        return new PersonLook
        {
            Hair = (HairStyle?)Value(0),
            Colour = (HairColour?)Value(1),
            Beard = (BeardStyle?)Value(2),
            Shape = (HeadShape?)Value(3),
            Nose = (NoseShape?)Value(4),
            Chin = (ChinShape?)Value(5),
            Glasses = (Eyewear?)Value(6),
            Headwear = (Headwear?)Value(7),
            Cover = (FaceCover?)Value(8),
            Build = (BodyBuild?)Value(9),
            Marks = marks,
        };
    }

    private static int? IndexOf(IReadOnlyList<Choice> choices, JsonElement entry)
    {
        if (entry.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        var key = entry.GetString();
        for (var i = 0; i < choices.Count; i++)
        {
            if (choices[i].Key == key)
            {
                return i;
            }
        }

        return null;
    }

    internal void Write(Utf8JsonWriter writer)
    {
        writer.WriteStartObject();
        var values = Values();
        for (var part = 0; part < values.Length; part++)
        {
            if (values[part] is { } value)
            {
                writer.WriteString(Parts[part].Part, Parts[part].Choices[value].Key);
            }
        }

        if (Marks.Count > 0)
        {
            writer.WriteStartArray("merkmale");
            foreach (var mark in Marks)
            {
                writer.WriteStringValue(MarkChoices[(int)mark].Key);
            }

            writer.WriteEndArray();
        }

        writer.WriteEndObject();
    }
}

/// <summary>Writes and reads a look with the keys of gesicht.js.</summary>
public sealed class PersonLookJsonConverter : JsonConverter<PersonLook>
{
    public override PersonLook? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using var document = JsonDocument.ParseValue(ref reader);
        return PersonLook.Read(document.RootElement);
    }

    public override void Write(Utf8JsonWriter writer, PersonLook value, JsonSerializerOptions options) => value.Write(writer);
}
