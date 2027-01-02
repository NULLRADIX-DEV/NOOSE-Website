using NOOSE_Website.Models.Nr;

namespace NOOSE_Website.Models.Operations;

/// <summary>What an operation page knows when it decides which sections to offer.</summary>
/// <param name="VisibleTabs">The partner's sections of this record; null means all a partner can get.</param>
public sealed record OperationSectionContext(string OperationId, string Title, bool IsPartner = false, bool MayWrite = false,
    IReadOnlySet<string>? VisibleTabs = null);

/// <summary>All sections of the operation record, in the order and groups of the side list.</summary>
public static class OperationSections
{
    public const string AllOperations = "alle-operationen";

    public const string Overview = "";

    public const string Search = "inhalt";

    public const string Edit = "bearbeiten";

    public const string Master = "stammdaten";

    public const string Log = "einsatztagebuch";

    public const string Agents = "agents";

    public const string Involved = "beziehungen";

    public const string Protocols = "beweisprotokolle";

    public const string Timeline = "historie";

    /// <summary>Sections whose content the search inside a record never reads.</summary>
    public static IReadOnlyList<string> NeverSearched { get; } = ["zusatzfelder", "ki-kurzbrief"];

    /// <summary>Every section; the slugs are the values of <c>?tab=</c>.</summary>
    public static IReadOnlyList<SectionDefinition<OperationSectionContext>> All { get; } =
    [
        new(AllOperations, "Alle Operationen", "", _ => true, _ => "Welchen Einsatz suchst du?"),
        new(Overview, "Überblick", "", _ => true, c => c.Title),
        new(Search, "In dieser Akte suchen", "", HasContent, c => $"Alles zu Operation {c.Title}"),

        new(Master, "Stammdaten", "Einsatz", c => Released(c, Master), c => $"Worum geht es bei {c.Title}?") { Page = SectionPages.Master },
        new("einstufung", "Einstufung", "Einsatz", c => Released(c, "einstufung"), c => $"Wie ist Operation {c.Title} eingestuft?") { Page = SectionPages.Master },
        new("zusatzfelder", "Zusatzfelder", "Einsatz", c => Released(c, "zusatzfelder"), c => $"Was gibt es noch zu Operation {c.Title}?") { Page = SectionPages.Master },
        new(Edit, "Bearbeiten", "Einsatz", c => c.MayWrite, _ => "Was hat sich geändert?"),

        // internal working log
        new(Log, "Einsatztagebuch", "Ablauf", Internal, _ => "Was wurde wann gemeldet?"),
        new(Timeline, "Zeitstrahl", "Ablauf", c => Released(c, Timeline), _ => "Was ist der Reihe nach passiert?"),
        new("kommentare", "Notizen", "Ablauf", c => Released(c, "kommentare"), _ => "Was sollten Kollegen wissen?") { Page = SectionPages.Notes },
        new("wiedervorlagen", "Reminder", "Ablauf", c => Released(c, "wiedervorlagen"), _ => "Was steht noch an?") { Page = SectionPages.Notes },

        new(Agents, "Agenten", "Beteiligte", Internal, _ => "Wer ist im Einsatz?"),
        new(Involved, "Beziehungen", "Beteiligte", c => Released(c, Involved), _ => "Um wen geht es?"),

        new(Protocols, "Beweisprotokolle", "Beweise", Internal, _ => "Was wurde sichergestellt?"),
        new("quellen", "Quellen", "Beweise", c => Released(c, "quellen"), _ => "Worauf stützt sich das?"),

        new("ki-kurzbrief", "Kurzbrief", "Akte", Internal, _ => "Die Operation in einer Minute"),
    ];

    /// <summary>The sections this viewer gets, with question and address.</summary>
    public static IReadOnlyList<SectionLink> For(OperationSectionContext context)
        => All.Where(s => s.Visible(context)).Select(s => Link(s, context)).ToList();

    /// <summary>The section of a <c>?tab=</c> value; missing, unknown or forbidden ones give the overview.</summary>
    public static SectionLink Find(OperationSectionContext context, string? tab)
    {
        var match = All.FirstOrDefault(s => s.Slug == tab && s.Slug != AllOperations && s.Visible(context))
            ?? All.First(s => s.Slug == Overview);
        return Link(match, context);
    }

    private static bool Internal(OperationSectionContext context) => !context.IsPartner;

    private static bool Released(OperationSectionContext context, string tab)
        => !context.IsPartner || context.VisibleTabs is null || context.VisibleTabs.Contains(tab);

    private static bool HasContent(OperationSectionContext context)
        => !context.IsPartner || context.VisibleTabs is null || context.VisibleTabs.Count > 0;

    private static SectionLink Link(SectionDefinition<OperationSectionContext> section, OperationSectionContext context)
    {
        var record = $"/operationen/{Uri.EscapeDataString(context.OperationId)}";
        var href = section.Slug switch
        {
            AllOperations => "/operationen",
            Overview => record,
            Edit => $"{record}/bearbeiten",
            _ => $"{record}?tab={section.Slug}",
        };
        return new SectionLink(section.Slug, section.Name, section.Group, section.Question(context), href) { Page = section.Page };
    }
}
