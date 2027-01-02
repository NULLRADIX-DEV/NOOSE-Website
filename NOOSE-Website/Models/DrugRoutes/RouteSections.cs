using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Organisations;

namespace NOOSE_Website.Models.DrugRoutes;

/// <summary>All sections of the drug route record, in the order and groups of the side list.</summary>
public static class RouteSections
{
    public const string ListAddress = "/drogenrouten";

    public const string Search = "suche";

    public const string Master = "uebersicht";

    public const string Stations = "stationen";

    public const string Activity = "aktivitaet";

    public const string People = "personen";

    public const string Links = "verknuepfungen";

    /// <summary>Every section; the slugs are the values of <c>?tab=</c>.</summary>
    public static IReadOnlyList<SectionDefinition<OrgSectionContext>> All { get; } =
    [
        new(OrgSections.List, "Alle Routen", "", _ => true, _ => "Welche Route suchst du?"),
        new(OrgSections.Overview, "Überblick", "", _ => true, c => c.Name),
        new(Search, "In dieser Akte suchen", "", OrgSections.HasContent, c => $"Alles zu {c.Name}"),

        new(Master, "Stammdaten", "Akte", c => OrgSections.Released(c, Master), c => $"Was ist {c.Name}?") { Page = SectionPages.Master },
        new(OrgSections.Classification, "Einstufung", "Akte", c => OrgSections.Released(c, OrgSections.Classification),
            _ => "Wie ist die Route eingestuft?") { Page = SectionPages.Master },
        new(OrgSections.Edit, "Bearbeiten", "Akte", c => c.MayWrite, _ => "Was hat sich geändert?"),

        new(Stations, "Beweisbilder", "Route", c => OrgSections.Released(c, Stations), _ => "Welchen Weg nimmt die Ware?"),
        // never for partners
        new(Activity, "Aktivität", "Route", OrgSections.Internal, _ => "Was ist auf der Route los?"),
        new(People, "Beteiligte Personen", "Route", c => OrgSections.Released(c, People), _ => "Wer gehört dazu?"),

        new(Links, "Verknüpfungen", "Struktur", c => OrgSections.Released(c, Links), _ => "Womit hängt die Route zusammen?"),

        new(OrgSections.Timeline, "Zeitstrahl", "Verlauf", c => OrgSections.Released(c, OrgSections.Timeline),
            _ => "Was ist der Reihe nach passiert?"),
        new("kommentare", "Notizen", "Verlauf", c => OrgSections.Released(c, "kommentare"), _ => "Was sollten Kollegen wissen?"),
    ];
}
