using NOOSE_Website.Models.Nr;

namespace NOOSE_Website.Models.People;

/// <summary>What a person page knows when it decides which sections to offer.</summary>
/// <param name="VisibleTabs">The partner's sections of this record; null means all a partner can get.</param>
public sealed record PersonSectionContext(string PersonId, string Name, bool IsPartner = false, bool MayWrite = false,
    IReadOnlySet<string>? VisibleTabs = null, bool IsWanted = false, bool HasDrugRoutes = false);

/// <summary>All sections of the person record, in the order and groups of the side list.</summary>
public static class PersonSections
{
    public const string AllPeople = "alle-personen";

    public const string Overview = "";

    public const string Search = "inhalt";

    public const string Edit = "bearbeiten";

    /// <summary>Sections whose content the search inside a record never reads.</summary>
    public static IReadOnlyList<string> NeverSearched { get; } = ["zusatzfelder", "oeffentlich", "sachfahndung", "ki-kurzbrief"];

    private static readonly HashSet<string> Leading = new(StringComparer.OrdinalIgnoreCase)
    {
        "der", "die", "das", "herr", "frau", "dr.", "mr.", "mrs.", "unbekannt", "unbekannte", "unbekannter",
    };

    private const string About = "Person";
    private const string Work = "Akte";

    /// <summary>Every section; the slugs are the values of <c>?tab=</c>.</summary>
    public static IReadOnlyList<SectionDefinition<PersonSectionContext>> All { get; } =
    [
        new(AllPeople, "Alle Personen", "", _ => true, _ => "Wen suchst du?"),
        new(Overview, "Überblick", "", _ => true, c => c.Name),
        new(Search, "In dieser Akte suchen", "", HasContent, c => $"Alles zu {Short(c)}"),

        new("steckbrief", "Angaben", About, c => Released(c, "steckbrief"), c => $"Was wissen wir über {Short(c)}?") { Page = "Steckbrief" },
        new("aussehen", "Aussehen", About, c => Released(c, "steckbrief"), c => $"Wie sieht {Short(c)} aus?") { Page = "Steckbrief" },
        new("fotos", "Fotos", About, c => Released(c, "fotos"), c => $"Welche Bilder gibt es von {Short(c)}?") { Page = "Steckbrief" },
        new("zusatzfelder", "Zusatzfelder", About, c => Released(c, "zusatzfelder"), c => $"Was gibt es noch zu {Short(c)}?") { Page = "Steckbrief" },
        new(Edit, "Bearbeiten", About, c => c.MayWrite, c => $"Was stimmt bei {Short(c)} nicht mehr?"),

        new("gefaehrdung", "Gefährdung", About, c => Released(c, "gefaehrdung"), c => $"Wie gefährlich ist {Short(c)}?") { Page = "Gefahr" },
        new("einstufung", "Einstufung", About, c => Released(c, "einstufung"), c => $"Wie ist {Short(c)} eingestuft?") { Page = "Gefahr" },
        new("oeffentlich", "Fahndung", About, Internal,
            c => c.IsWanted ? $"Die Fahndung nach {Short(c)} läuft" : $"Soll {Short(c)} gesucht werden?") { Page = "Fahndung" },
        new("sachfahndung", "Sachfahndung", About, Internal, _ => "Welche Dinge suchen wir?") { Page = "Fahndung" },

        new("verknuepfungen", "Verknüpfungen", About, c => Released(c, "verknuepfungen"), c => $"Womit ist {Short(c)} verbunden?") { Page = "Umfeld" },
        new("zugehoerigkeit", "Zugehörigkeit", About, c => Released(c, "zugehoerigkeit"), c => $"Zu wem gehört {Short(c)}?") { Page = "Umfeld" },
        new("entfuehrungen", "Entführungen", About, Internal, c => $"Wen hat {Short(c)} entführt?") { Page = "Umfeld" },
        new("hinweisgeber", "Hinweise", About, Internal, _ => "Was melden Bürger?") { Page = "Umfeld" },

        new("orte", "Bekannte Orte", About, c => Released(c, "steckbrief"), c => $"Wo trifft man {Short(c)} an?") { Page = "Orte" },
        new("ueberwachung", "Überwachung", About, c => Released(c, "ueberwachung"), _ => "Was haben wir beobachtet?") { Page = "Orte" },
        new("drogenrouten", "Routen", About, c => c.HasDrugRoutes && Released(c, "zugehoerigkeit"),
            c => $"Auf welchen Routen taucht {Short(c)} auf?") { Page = "Orte" },

        new("historie", "Zeitstrahl", Work, c => Released(c, "historie"), _ => "Was ist der Reihe nach passiert?"),
        new("doks", "Doks", Work, c => Released(c, "doks"), c => $"Was hat {Short(c)} ausgesagt?"),
        new("ermittlungen", "Ermittlungen", Work, Internal, c => $"Worin wird gegen {Short(c)} ermittelt?"),
        new("kommentare", "Notizen", Work, c => Released(c, "kommentare"), _ => "Was sollten Kollegen wissen?") { Page = SectionPages.Notes },
        new("wiedervorlagen", "Reminder", Work, c => Released(c, "wiedervorlagen"), _ => "Was steht noch an?") { Page = SectionPages.Notes },

        new("asservate", "Asservate", Work, Internal, _ => "Was liegt in der Kammer?") { Page = "Unterlagen" },
        new("quellen", "Quellen", Work, c => Released(c, "quellen"), _ => "Worauf stützt sich das?") { Page = "Unterlagen" },
        new("anordnungen", "Anordnungen", Work, Internal, _ => "Was ist genehmigt?") { Page = "Unterlagen" },
        new("ki-kurzbrief", "Kurzbrief", Work, Internal, _ => "Die Akte in einer Minute"),
    ];

    /// <summary>The sections this viewer gets, with question and address.</summary>
    public static IReadOnlyList<SectionLink> For(PersonSectionContext context)
        => All.Where(s => s.Visible(context)).Select(s => Link(s, context)).ToList();

    /// <summary>The section of a <c>?tab=</c> value; missing, unknown or forbidden ones give the overview.</summary>
    public static SectionLink Find(PersonSectionContext context, string? tab)
    {
        var match = All.FirstOrDefault(s => s.Slug == tab && s.Slug != AllPeople && s.Visible(context))
            ?? All.First(s => s.Slug == Overview);
        return Link(match, context);
    }

    /// <summary>First name, or the whole name when the first word names nobody.</summary>
    public static string ShortName(string name)
    {
        var words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return words.Length < 2 || Leading.Contains(words[0]) ? name.Trim() : words[0];
    }

    private static string Short(PersonSectionContext context) => ShortName(context.Name);

    private static bool Internal(PersonSectionContext context) => !context.IsPartner;

    private static bool Released(PersonSectionContext context, string tab)
        => !context.IsPartner || context.VisibleTabs is null || context.VisibleTabs.Contains(tab);

    private static bool HasContent(PersonSectionContext context)
        => !context.IsPartner || context.VisibleTabs is null || context.VisibleTabs.Count > 0;

    private static SectionLink Link(SectionDefinition<PersonSectionContext> section, PersonSectionContext context)
    {
        var record = $"/personen/{Uri.EscapeDataString(context.PersonId)}";
        var href = section.Slug switch
        {
            AllPeople => "/personen",
            Overview => record,
            Edit => $"{record}/bearbeiten",
            _ => $"{record}?tab={section.Slug}",
        };
        return new SectionLink(section.Slug, section.Name, section.Group, section.Question(context), href) { Page = section.Page };
    }
}
