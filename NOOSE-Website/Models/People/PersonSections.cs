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

    // first words that are no name of their own
    private static readonly HashSet<string> Leading = new(StringComparer.OrdinalIgnoreCase)
    {
        "der", "die", "das", "herr", "frau", "dr.", "mr.", "mrs.", "unbekannt", "unbekannte", "unbekannter",
    };

    /// <summary>Every section; the slugs are the values of <c>?tab=</c>.</summary>
    public static IReadOnlyList<SectionDefinition<PersonSectionContext>> All { get; } =
    [
        new(AllPeople, "Alle Personen", "", _ => true, _ => "Wen suchst du?"),
        new(Overview, "Überblick", "", _ => true, c => c.Name),
        new(Search, "In dieser Akte suchen", "", HasContent, c => $"Alles zu {Short(c)}"),

        new("steckbrief", "Angaben", "Steckbrief", c => Released(c, "steckbrief"), c => $"Was wissen wir über {Short(c)}?"),
        new("aussehen", "Aussehen", "Steckbrief", c => Released(c, "steckbrief"), c => $"Wie sieht {Short(c)} aus?"),
        new("fotos", "Fotos", "Steckbrief", c => Released(c, "fotos"), c => $"Welche Bilder gibt es von {Short(c)}?"),
        new("zusatzfelder", "Zusatzfelder", "Steckbrief", c => Released(c, "zusatzfelder"), c => $"Was gibt es noch zu {Short(c)}?"),
        new(Edit, "Bearbeiten", "Steckbrief", c => c.MayWrite, c => $"Was stimmt bei {Short(c)} nicht mehr?"),

        new("gefaehrdung", "Gefährdung", "Gefahr", c => Released(c, "gefaehrdung"), c => $"Wie gefährlich ist {Short(c)}?"),
        new("einstufung", "Einstufung", "Gefahr", c => Released(c, "einstufung"), c => $"Wie ist {Short(c)} eingestuft?"),
        new("oeffentlich", "Fahndung", "Gefahr", Internal,
            c => c.IsWanted ? $"Die Fahndung nach {Short(c)} läuft" : $"Soll {Short(c)} gesucht werden?"),
        new("sachfahndung", "Sachfahndung", "Gefahr", Internal, _ => "Welche Dinge suchen wir?"),

        new("verknuepfungen", "Verknüpfungen", "Umfeld", c => Released(c, "verknuepfungen"), c => $"Womit ist {Short(c)} verbunden?"),
        new("zugehoerigkeit", "Zugehörigkeit", "Umfeld", c => Released(c, "zugehoerigkeit"), c => $"Zu wem gehört {Short(c)}?"),
        new("entfuehrungen", "Entführungen", "Umfeld", Internal, c => $"Wen hat {Short(c)} entführt?"),
        new("hinweisgeber", "Hinweise", "Umfeld", Internal, _ => "Was melden Bürger?"),

        new("orte", "Bekannte Orte", "Orte", c => Released(c, "steckbrief"), c => $"Wo trifft man {Short(c)} an?"),
        new("ueberwachung", "Überwachung", "Orte", c => Released(c, "ueberwachung"), _ => "Was haben wir beobachtet?"),
        // routes stand with the memberships on the record
        new("drogenrouten", "Drogenrouten", "Orte", c => c.HasDrugRoutes && Released(c, "zugehoerigkeit"),
            c => $"Auf welchen Routen taucht {Short(c)} auf?"),

        new("historie", "Zeitstrahl", "Verlauf", c => Released(c, "historie"), _ => "Was ist der Reihe nach passiert?"),
        new("doks", "Doks", "Verlauf", c => Released(c, "doks"), c => $"Was hat {Short(c)} ausgesagt?"),
        new("ermittlungen", "Ermittlungen", "Verlauf", Internal, c => $"Worin wird gegen {Short(c)} ermittelt?"),
        new("kommentare", "Notizen", "Verlauf", c => Released(c, "kommentare"), _ => "Was sollten Kollegen wissen?"),
        new("wiedervorlagen", "Wiedervorlagen", "Verlauf", c => Released(c, "wiedervorlagen"), _ => "Was steht noch an?"),

        new("asservate", "Asservate", "Unterlagen", Internal, _ => "Was liegt in der Kammer?"),
        new("quellen", "Quellen", "Unterlagen", c => Released(c, "quellen"), _ => "Worauf stützt sich das?"),
        new("anordnungen", "Anordnungen", "Unterlagen", Internal, _ => "Was ist genehmigt?"),
        new("ki-kurzbrief", "Kurzbrief", "Unterlagen", Internal, _ => "Die Akte in einer Minute"),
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
            // the editor has its own page
            Edit => $"{record}/bearbeiten",
            _ => $"{record}?tab={section.Slug}",
        };
        return new SectionLink(section.Slug, section.Name, section.Group, section.Question(context), href);
    }
}
