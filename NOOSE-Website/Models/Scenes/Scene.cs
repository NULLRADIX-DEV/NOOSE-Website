using System.Text.Json;
using System.Text.Json.Serialization;
using NOOSE_Website.Models.People;

namespace NOOSE_Website.Models.Scenes;

/// <summary>One label on the stage, written as plain text.</summary>
public sealed record SceneLabel(string Side, string Text, string? Value = null, string? Href = null, string? Action = null);

/// <summary>What the stage draws for one element, carried in data-szene.</summary>
public sealed record Scene(string Kind, IReadOnlyDictionary<string, object?>? Data = null, IReadOnlyList<SceneLabel>? Labels = null)
{
    /// <summary>Actions a label may trigger.</summary>
    public static readonly IReadOnlyList<string> Actions = ["gross"];

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>The data-szene value; Razor encodes it once.</summary>
    public string ToAttribute()
    {
        var labels = Labels?.Select(l => l with
        {
            Href = LocalAddress(l.Href),
            Action = l.Action is { } action && Actions.Contains(action) ? action : null,
        }).ToList();
        return JsonSerializer.Serialize(this with { Labels = labels }, Json);
    }

    /// <summary>The address when it stays on this site, else null.</summary>
    public static string? LocalAddress(string? address)
        => address is ['/', ..]
           && (address.Length == 1 || address[1] is not ('/' or '\\'))
           && !address.Any(char.IsControl)
            ? address
            : null;
}

/// <summary>One factory per shape of the stage.</summary>
public static class Scenes
{
    private const int TitleLimit = 200;
    private const int TextLimit = 900;

    // shapes without data
    private static readonly HashSet<string> Figures = new(StringComparer.Ordinal)
    {
        "frage", "lupe", "auge", "schellen", "umschlag", "schrift", "unterschrift", "wieder", "kiste", "klammer",
        "schluessel", "stift", "gruppe", "korb", "tuer", "schild", "maske", "glocke", "haken", "schloss", "zahnrad", "knoten",
    };

    // drawn as a "ding"
    private static readonly HashSet<string> Things = new(StringComparer.Ordinal) { "telefon", "wagen", "waffe" };

    /// <summary>Head in profile; the question mark when the look says too little.</summary>
    public static Scene Portrait(PersonLook? look)
        => look is { Drawable: true } ? new("profil", Data(("look", look))) : Figure("frage");

    /// <summary>A photo behind the protected address; all photos of a page form the full screen series.</summary>
    public static Scene Photo(string imageUrl, string? title = null, string? note = null)
        => new("vorschau",
            Data(("url", Scene.LocalAddress(imageUrl)), ("title", Cut(title, TitleLimit)), ("note", Cut(note, TitleLimit))),
            [new SceneLabel("u", "Ganz ansehen", Action: "gross")]);

    /// <summary>A photo of a record with its marks over it; for pages of the agency only.</summary>
    /// <param name="key">Names the photo to the tools; without it the marks are only shown.</param>
    /// <param name="stamp">State of the marks the tools start from.</param>
    public static Scene Marked(Scene photo, Nr.PhotoMarkSet marks, string? key = null, string? stamp = null)
        => photo.Kind != "vorschau" || (key is null && marks.Marks.Count == 0) ? photo : photo with
        {
            Data = photo.Data!.Concat(Data(("marken", marks.Marks.Count == 0 ? null : marks.ForBrowser()), ("foto", key), ("stand", stamp)))
                .ToDictionary(StringComparer.Ordinal),
        };

    /// <summary>A photo that is a slide: the line keeps its ratio.</summary>
    public static Scene Slide(string imageUrl, string? title = null, string? note = null)
    {
        var photo = Photo(imageUrl, title, note);
        return photo with { Data = new Dictionary<string, object?>(photo.Data!, StringComparer.Ordinal) { ["folie"] = true } };
    }

    /// <summary>The net of <c>data-netz</c>.</summary>
    public static Scene Net { get; } = new("statistik", new Dictionary<string, object?>(StringComparer.Ordinal) { ["bild"] = "netz" });

    /// <summary>A dark sheet with the start of a document.</summary>
    public static Scene Paper(string kind, string title, string? meta, string? text, bool turned, string? href)
    {
        var target = Scene.LocalAddress(href);
        return new("vorschau",
            Data(("papier", true), ("art", kind), ("title", Cut(title, TitleLimit)), ("meta", Cut(meta, TitleLimit)),
                ("text", Cut(text, TextLimit)), ("turned", turned), ("href", target)),
            target is null ? [] : [new SceneLabel("u", $"{kind} öffnen", Href: target)]);
    }

    /// <summary>The same sheet beside a text of the page (<c>data-mitlesen</c>); it shows the passage being read or written.</summary>
    /// <remarks>The browser takes the words from the page, so the sheet never says more than the text beside it.</remarks>
    public static Scene Follow(string kind, string title, string? meta = null)
    {
        var sheet = Paper(kind, title, meta, null, false, null);
        return sheet with { Data = new Dictionary<string, object?>(sheet.Data!, StringComparer.Ordinal) { ["folgt"] = true } };
    }

    /// <summary>A route over the map.</summary>
    public static Scene Map(IReadOnlyList<MapPin> pins, int current)
        => pins.Count == 0
            ? Figure("frage")
            : new("karte",
                Data(("places", pins.Select(p => new[] { p.X, p.Y }).ToArray()), ("current", Math.Clamp(current, 0, pins.Count - 1))),
                pins.Select(p => new SceneLabel(p.X < 0.5 ? "neben l" : "neben r", p.Name)).ToList());

    /// <summary>A ring from 0 to 100, split by reasons.</summary>
    public static Scene Ring(int value, IReadOnlyList<int> parts, int current, string? middle = null)
        => new("ring", Data(("percent", value), ("parts", parts), ("current", current < parts.Count ? current : -1), ("middle", middle)));

    /// <summary>A drawn object; unknown names become the question mark.</summary>
    public static Scene Figure(string kind, int current = -1)
    {
        if (Things.Contains(kind))
        {
            return new("ding", Data(("thing", kind)));
        }

        return new(Figures.Contains(kind) ? kind : "frage", Data(("current", current)));
    }

    /// <summary>One head per ten members, at most nine; three when the number is unknown.</summary>
    public static Scene Group(int? members)
        // a single head would read as a person
        => new("gruppe", Data(("heads", members is { } count ? Math.Clamp((count + 9) / 10, count > 1 ? 2 : 1, 9) : 3)));

    /// <summary>Contacts around the record.</summary>
    public static Scene Web(IReadOnlyList<(string Name, string? Href)> contacts, int current)
        => contacts.Count == 0
            ? Figure("frage")
            : new("netz",
                Data(("nodes", contacts.Count), ("current", current)),
                contacts.Select((c, i) => new SceneLabel(WebSide(i, contacts.Count), c.Name, Href: c.Href)).ToList());

    /// <summary>The path with one knot per entry, newest first; the chosen knot also says its time.</summary>
    public static Scene Timeline(IReadOnlyList<string> dates, int current, bool still = true)
        => dates.Count == 0
            ? Figure("frage")
            : new("weg",
                Data(("steps", dates.Count), ("current", current)),
                dates.Select((d, i) => new SceneLabel($"neben {(still ? "still " : "")}{(i % 2 == 1 ? "u" : "o")}", i == current ? d : Day(d))).ToList());

    // room for all
    private static string Day(string moment)
        => moment.Length > 6 && moment[^3] == ':' && moment.LastIndexOf(' ') is var at and > 0 ? moment[..at] : moment;

    /// <summary>One entry of a long path; the dates stand once on the page in <c>data-pfad</c>.</summary>
    public static Scene Trail(int at) => new("pfad", Data(("at", at)));

    /// <summary>The path of a procedure, walked up to the current step.</summary>
    public static Scene Process(IReadOnlyList<SceneLabel> steps, int current)
        => new("weg", Data(("forward", true), ("steps", steps.Count), ("done", current), ("current", current)), steps);

    /// <summary>A card that turns, named in its middle.</summary>
    public static Scene Sheet(string kind, string name, bool turned)
        => new("blatt", Data(("turned", turned)), [new SceneLabel("mitte", kind, Cut(name, TitleLimit))]);

    /// <summary>A framed picture: profil, halle, wagen or text.</summary>
    public static Scene Frame(string inner, PersonLook? look = null, bool wide = false)
        => inner == "profil" && look is not { Drawable: true }
            ? Figure("frage")
            : new("rahmen", Data(("inner", inner), ("look", inner == "profil" ? look : null), ("wide", wide)));

    /// <summary>Two heads facing each other.</summary>
    public static Scene Pair(PersonLook? left, PersonLook? right)
        => new("zwei", Data(("left", left ?? new PersonLook()), ("right", right ?? new PersonLook())));

    /// <summary>One corner per category, values from 0 to 5.</summary>
    public static Scene Ratings(IReadOnlyList<(string Name, int Value)> categories, int current)
        => categories.Count == 0
            ? Figure("frage")
            : new("netzwert",
                Data(("values", categories.Select(c => c.Value).ToArray()), ("current", current)),
                categories.Select(c => new SceneLabel("mittig", c.Name)).ToList());

    /// <summary>A curve of values from 0 to 100; first and last are labelled.</summary>
    public static Scene Curve(IReadOnlyList<int> values, int current = -1)
        => values.Count < 2
            ? Figure("frage")
            : new("kurve",
                Data(("values", values), ("current", current)),
                values.Select((v, i) => new SceneLabel("o", i == 0 || i == values.Count - 1 ? $"{v}" : "")).ToList());

    /// <summary>Four stairs, the dot on the current level.</summary>
    public static Scene Steps(IReadOnlyList<string> levels, int current)
        => new("treppe", Data(("current", current)), levels.Select(l => new SceneLabel("still o", l)).ToList());

    /// <summary>Lines of text, the dot reads along.</summary>
    public static Scene Lines(int rows, int current, bool knots = false)
        => new("zeilen", Data(("rows", Math.Max(1, rows)), ("current", current), ("knots", knots)));

    private static string WebSide(int index, int count)
    {
        var angle = -0.62 * Math.PI + 2 * Math.PI * index / count;
        var side = Math.Abs(Math.Cos(angle)) < 0.55
            ? Math.Sin(angle) < 0 ? "o" : "u"
            : Math.Cos(angle) < 0 ? "l" : "r";
        return "neben " + side;
    }

    private static Dictionary<string, object?> Data(params (string Key, object? Value)[] entries)
        => entries.Where(e => e.Value is not null).ToDictionary(e => e.Key, e => e.Value, StringComparer.Ordinal);

    // never split a surrogate pair
    private static string? Cut(string? text, int limit)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        if (text.Length <= limit)
        {
            return text;
        }

        return text[..(char.IsHighSurrogate(text[limit - 1]) ? limit - 1 : limit)];
    }
}
