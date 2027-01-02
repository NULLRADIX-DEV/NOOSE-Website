using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Organisations;

namespace NOOSE_Website.Models.Taskforces;

/// <summary>All sections of the taskforce record, in the order and groups of the side list.</summary>
public static class TaskforceSections
{
    public const string ListAddress = "/taskforces";

    public const string Search = "suche";

    public const string Master = "stammdaten";

    public const string Agents = "agents";

    public const string Chat = "chat";

    public const string Investigations = "ermittlungen";

    public const string Relations = "beziehungen";

    /// <summary>Sections whose content the search inside a record never reads.</summary>
    public static IReadOnlyList<string> NeverSearched { get; } = [Chat, "zusatzfelder", "ki-kurzbrief"];

    /// <summary>Every section; the slugs are the values of <c>?tab=</c>.</summary>
    public static IReadOnlyList<SectionDefinition<OrgSectionContext>> All { get; } =
    [
        new(OrgSections.List, "Alle Taskforces", "", _ => true, _ => "Welche Taskforce suchst du?"),
        new(OrgSections.Overview, "Überblick", "", _ => true, c => c.Name),
        new(Search, "In dieser Akte suchen", "", OrgSections.HasContent, c => $"Alles zu {c.Name}"),

        new(Master, "Stammdaten", "Akte", c => OrgSections.Released(c, Master), _ => "Wozu gibt es sie?") { Page = SectionPages.Master },
        new("zusatzfelder", "Zusatzfelder", "Akte", c => OrgSections.Released(c, "zusatzfelder"), _ => "Was gibt es noch dazu?") { Page = SectionPages.Master },
        new("ki-kurzbrief", "Kurzbrief", "Akte", OrgSections.Internal, _ => "Die Taskforce in einer Minute"),
        new(OrgSections.Edit, "Bearbeiten", "Akte", c => c.MayWrite, _ => "Was hat sich geändert?"),

        new(Agents, "Agenten", "Struktur", OrgSections.Internal, _ => "Wer gehört dazu?"),
        new(Investigations, "Ermittlungen", "Struktur", c => OrgSections.Released(c, Investigations), _ => "Woran wird ermittelt?"),
        new(Relations, "Beziehungen", "Struktur", c => OrgSections.Released(c, Relations), _ => "Um wen geht es?"),

        new(Chat, "Chat", "Kommunikation", c => OrgSections.Released(c, Chat), _ => "Was wird besprochen?"),

        new("quellen", "Quellen", "Anhänge", c => OrgSections.Released(c, "quellen"), _ => "Worauf stützt sich das?"),

        new(OrgSections.Timeline, "Zeitstrahl", "Verlauf", c => OrgSections.Released(c, OrgSections.Timeline),
            _ => "Was ist der Reihe nach passiert?"),
        new("kommentare", "Notizen", "Verlauf", c => OrgSections.Released(c, "kommentare"), _ => "Was sollten Kollegen wissen?") { Page = SectionPages.Notes },
        new("wiedervorlagen", "Reminder", "Verlauf", c => OrgSections.Released(c, "wiedervorlagen"), _ => "Was steht noch an?") { Page = SectionPages.Notes },
    ];
}
