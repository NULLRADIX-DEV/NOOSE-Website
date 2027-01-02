using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Organisations;

namespace NOOSE_Website.Models.Factions;

/// <summary>All sections of the faction record, in the order and groups of the side list.</summary>
public static class FactionSections
{
    public const string ListAddress = "/fraktionen";

    public const string Master = OrgSections.Master;

    public const string Members = OrgSections.Members;

    public const string Agents = OrgSections.Agents;

    public const string Stock = "bestaende";

    public const string Activities = OrgSections.Activities;

    public const string Photos = OrgSections.Photos;

    public const string Classification = OrgSections.Classification;

    public const string Hazard = "gefaehrdung";

    public const string Docs = OrgSections.Docs;

    public const string Relations = OrgSections.Relations;

    public const string Informants = "informanten";

    public const string Public = "oeffentlich";

    public const string Timeline = OrgSections.Timeline;

    /// <summary>Sections whose content the search inside a record never reads.</summary>
    public static IReadOnlyList<string> NeverSearched { get; } =
        [Activities, Informants, "entfuehrungen", "asservate-mitglieder", Public, Hazard, Photos, "zusatzfelder", "ki-kurzbrief"];

    /// <summary>Every section; the slugs are the values of <c>?tab=</c>.</summary>
    public static IReadOnlyList<SectionDefinition<OrgSectionContext>> All { get; } =
    [
        new(OrgSections.List, "Alle Fraktionen", "", _ => true, _ => "Welche Fraktion suchst du?"),
        new(OrgSections.Overview, "Überblick", "", _ => true, c => c.Name),
        new(OrgSections.Search, "In dieser Akte suchen", "", OrgSections.HasContent, c => $"Alles zu {c.Name}"),

        new(Master, "Stammdaten", "Akte", c => OrgSections.Released(c, Master), c => $"Was ist {c.Name}?") { Page = SectionPages.Master },
        new(Classification, "Einstufung", "Akte", c => OrgSections.Released(c, Classification), c => $"Wie ist {c.Name} eingestuft?") { Page = SectionPages.Master },
        new(Hazard, "Gefährdung", "Akte", c => OrgSections.Released(c, Hazard), c => $"Wie gefährlich ist {c.Name}?") { Page = SectionPages.Master },
        new("zusatzfelder", "Zusatzfelder", "Akte", c => OrgSections.Released(c, "zusatzfelder"), c => $"Was gibt es noch zu {c.Name}?") { Page = SectionPages.Master },
        new("ki-kurzbrief", "Kurzbrief", "Akte", OrgSections.Internal, _ => "Die Fraktion in einer Minute"),
        new(Public, "Öffentliches Profil", "Akte", OrgSections.Internal, _ => "Was weiß die Öffentlichkeit?"),
        new(OrgSections.Edit, "Bearbeiten", "Akte", c => c.MayWrite, _ => "Was hat sich geändert?"),

        new(Members, "Mitglieder", "Struktur", c => OrgSections.Released(c, Members), _ => "Wer gehört dazu?"),
        new(Agents, "Agenten", "Struktur", OrgSections.Internal, _ => "Wer kümmert sich darum?"),
        new(Stock, "Bestände", "Struktur", c => OrgSections.Released(c, Stock), _ => "Was haben sie?"),
        new(Relations, "Beziehungen", "Struktur", c => OrgSections.Released(c, Relations), _ => "Mit wem im Streit, mit wem im Bund?"),

        new(Docs, "Doks", "Ermittlung", c => OrgSections.Released(c, Docs), _ => "Was wurde gesagt?"),
        new(Activities, "Einsätze", "Ermittlung", c => OrgSections.Released(c, Activities), _ => "Wann waren wir da?"),
        new(Informants, "Informanten", "Ermittlung", OrgSections.Internal, _ => "Wer redet mit uns?"),
        new("entfuehrungen", "Verübte Entführungen", "Ermittlung", OrgSections.Internal, _ => "Wen haben sie mitgenommen?"),
        new("asservate-mitglieder", "Asservate", "Ermittlung", OrgSections.Internal, _ => "Was wurde den Mitgliedern abgenommen?"),

        new(Photos, "Fotos", "Anhänge", c => OrgSections.Released(c, Photos), c => $"Wie sieht {c.Name} aus?"),
        new("quellen", "Quellen", "Anhänge", c => OrgSections.Released(c, "quellen"), _ => "Worauf stützt sich das?"),

        new(Timeline, "Zeitstrahl", "Verlauf", c => OrgSections.Released(c, Timeline), _ => "Was ist der Reihe nach passiert?"),
        new("kommentare", "Notizen", "Verlauf", c => OrgSections.Released(c, "kommentare"), _ => "Was sollten Kollegen wissen?") { Page = SectionPages.Notes },
        new("wiedervorlagen", "Reminder", "Verlauf", c => OrgSections.Released(c, "wiedervorlagen"), _ => "Was steht noch an?") { Page = SectionPages.Notes },
    ];

    /// <summary>The sections this viewer gets.</summary>
    public static IReadOnlyList<SectionLink> For(OrgSectionContext context) => OrgSections.For(All, context, ListAddress);

    /// <summary>The section of a <c>?tab=</c> value.</summary>
    public static SectionLink Find(OrgSectionContext context, string? tab) => OrgSections.Find(All, context, tab, ListAddress);
}
