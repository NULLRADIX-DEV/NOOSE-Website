using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Organisations;

namespace NOOSE_Website.Models.Cases;

/// <summary>All sections of the case record, in the order and groups of the side list.</summary>
public static class CaseSections
{
    public const string ListAddress = "/vorgaenge";

    public const string Search = "suche";

    public const string Master = "stammdaten";

    public const string Content = "inhalt";

    public const string Agents = "agents";

    public const string Warrants = "anordnungen";

    /// <summary>Sections whose content the search inside a record never reads.</summary>
    public static IReadOnlyList<string> NeverSearched { get; } = [Warrants, "zusatzfelder", "ki-kurzbrief"];

    /// <summary>Every section; the slugs are the values of <c>?tab=</c>.</summary>
    public static IReadOnlyList<SectionDefinition<OrgSectionContext>> All { get; } =
    [
        new(OrgSections.List, "Alle Vorgänge", "", _ => true, _ => "Welchen Vorgang suchst du?"),
        new(OrgSections.Overview, "Überblick", "", _ => true, c => c.Name),
        new(Search, "In dieser Akte suchen", "", OrgSections.HasContent, c => $"Alles zu {c.Name}"),

        new(Master, "Stammdaten", "Akte", c => OrgSections.Released(c, Master), _ => "Worum geht es?") { Page = SectionPages.Master },
        new(OrgSections.Classification, "Einstufung", "Akte", c => OrgSections.Released(c, OrgSections.Classification),
            _ => "Wie ist der Vorgang eingestuft?") { Page = SectionPages.Master },
        new(Warrants, "Anordnungen", "Akte", OrgSections.Internal, _ => "Was wurde angeordnet?"),
        new("zusatzfelder", "Zusatzfelder", "Akte", c => OrgSections.Released(c, "zusatzfelder"), _ => "Was gibt es noch dazu?") { Page = SectionPages.Master },
        new("ki-kurzbrief", "Kurzbrief", "Akte", OrgSections.Internal, _ => "Der Vorgang in einer Minute"),
        new(OrgSections.Edit, "Bearbeiten", "Akte", c => c.MayWrite, _ => "Was hat sich geändert?"),

        new(Content, "Inhalt", "Struktur", c => OrgSections.Released(c, Content), _ => "Welche Akten gehören dazu?"),
        new(Agents, "Agenten", "Struktur", OrgSections.Internal, _ => "Wer arbeitet daran?"),

        new("quellen", "Quellen", "Anhänge", c => OrgSections.Released(c, "quellen"), _ => "Worauf stützt sich das?"),

        new(OrgSections.Timeline, "Zeitstrahl", "Verlauf", c => OrgSections.Released(c, OrgSections.Timeline),
            _ => "Was ist der Reihe nach passiert?"),
        new("kommentare", "Notizen", "Verlauf", c => OrgSections.Released(c, "kommentare"), _ => "Was sollten Kollegen wissen?") { Page = SectionPages.Notes },
        new("wiedervorlagen", "Reminder", "Verlauf", c => OrgSections.Released(c, "wiedervorlagen"), _ => "Was steht noch an?") { Page = SectionPages.Notes },
    ];
}
