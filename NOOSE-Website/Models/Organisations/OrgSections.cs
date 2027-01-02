using NOOSE_Website.Models.Nr;

namespace NOOSE_Website.Models.Organisations;

/// <summary>What the record page of an organisation knows when it decides which sections to offer.</summary>
/// <param name="VisibleTabs">The partner's sections of this record; null means all a partner can get.</param>
public sealed record OrgSectionContext(string RecordId, string Name, bool IsPartner = false, bool MayWrite = false,
    IReadOnlySet<string>? VisibleTabs = null);

/// <summary>What the section lists of factions, person groups and parties share.</summary>
public static class OrgSections
{
    public const string List = "alle-akten";

    public const string Overview = "";

    public const string Search = "inhalt";

    public const string Edit = "bearbeiten";

    public const string Master = "stammdaten";

    public const string Members = "mitglieder";

    public const string Agents = "agents";

    public const string Activities = "aktivitaeten";

    public const string Photos = "fotos";

    public const string Classification = "einstufung";

    public const string Docs = "doks";

    public const string Relations = "beziehungen";

    public const string Timeline = "historie";

    /// <summary>Sections of groups and parties whose content the search inside a record never reads.</summary>
    public static IReadOnlyList<string> PlainNeverSearched { get; } =
        [Activities, "entfuehrungen", Photos, "zusatzfelder", "ki-kurzbrief"];

    /// <summary>The sections of a person group or a party, in the order and groups of the side list.</summary>
    /// <param name="shortName">"Gruppe" or "Partei".</param>
    /// <param name="deployments">True where operations and abductions can name the record.</param>
    public static IReadOnlyList<SectionDefinition<OrgSectionContext>> Plain(string listName, string listQuestion,
        string shortName, bool deployments)
    {
        List<SectionDefinition<OrgSectionContext>> sections =
        [
            new(List, listName, "", _ => true, _ => listQuestion),
            new(Overview, "Überblick", "", _ => true, c => c.Name),
            new(Search, "In dieser Akte suchen", "", HasContent, c => $"Alles zu {c.Name}"),

            new(Master, "Stammdaten", "Akte", c => Released(c, Master), c => $"Was ist {c.Name}?") { Page = SectionPages.Master },
            new(Classification, "Einstufung", "Akte", c => Released(c, Classification), c => $"Wie ist {c.Name} eingestuft?") { Page = SectionPages.Master },
            new("zusatzfelder", "Zusatzfelder", "Akte", c => Released(c, "zusatzfelder"), c => $"Was gibt es noch zu {c.Name}?") { Page = SectionPages.Master },
            new("ki-kurzbrief", "Kurzbrief", "Akte", Internal, _ => $"Die {shortName} in einer Minute"),
            new(Edit, "Bearbeiten", "Akte", c => c.MayWrite, _ => "Was hat sich geändert?"),

            new(Members, "Mitglieder", "Struktur", c => Released(c, Members), _ => "Wer gehört dazu?"),
            new(Agents, "Agenten", "Struktur", Internal, _ => "Wer kümmert sich darum?"),
            new(Relations, "Beziehungen", "Struktur", c => Released(c, Relations), _ => "Mit wem im Streit, mit wem im Bund?"),

            new(Docs, "Doks", "Ermittlung", c => Released(c, Docs), _ => "Was wurde gesagt?"),
        ];
        if (deployments)
        {
            sections.Add(new(Activities, "Einsätze", "Ermittlung", c => Released(c, Activities), _ => "Wann waren wir da?"));
            sections.Add(new("entfuehrungen", "Verübte Entführungen", "Ermittlung", Internal, _ => "Wen haben sie mitgenommen?"));
        }
        sections.AddRange(
        [
            new(Photos, "Fotos", "Anhänge", c => Released(c, Photos), c => $"Wie sieht {c.Name} aus?"),
            new("quellen", "Quellen", "Anhänge", c => Released(c, "quellen"), _ => "Worauf stützt sich das?"),

            new(Timeline, "Zeitstrahl", "Verlauf", c => Released(c, Timeline), _ => "Was ist der Reihe nach passiert?"),
            new("kommentare", "Notizen", "Verlauf", c => Released(c, "kommentare"), _ => "Was sollten Kollegen wissen?") { Page = SectionPages.Notes },
            new("wiedervorlagen", "Reminder", "Verlauf", c => Released(c, "wiedervorlagen"), _ => "Was steht noch an?") { Page = SectionPages.Notes },
        ]);
        return sections;
    }

    public static bool Internal(OrgSectionContext context) => !context.IsPartner;

    public static bool Released(OrgSectionContext context, string tab)
        => !context.IsPartner || context.VisibleTabs is null || context.VisibleTabs.Contains(tab);

    public static bool HasContent(OrgSectionContext context)
        => !context.IsPartner || context.VisibleTabs is null || context.VisibleTabs.Count > 0;

    /// <summary>The sections this viewer gets, with question and address.</summary>
    public static IReadOnlyList<SectionLink> For(IReadOnlyList<SectionDefinition<OrgSectionContext>> all,
        OrgSectionContext context, string listAddress)
        => all.Where(s => s.Visible(context)).Select(s => Link(s, context, listAddress)).ToList();

    /// <summary>The section of a <c>?tab=</c> value; missing, unknown or forbidden ones give the overview.</summary>
    public static SectionLink Find(IReadOnlyList<SectionDefinition<OrgSectionContext>> all, OrgSectionContext context,
        string? tab, string listAddress)
    {
        var match = all.FirstOrDefault(s => s.Slug == tab && s.Slug != List && s.Visible(context))
            ?? all.First(s => s.Slug == Overview);
        return Link(match, context, listAddress);
    }

    private static SectionLink Link(SectionDefinition<OrgSectionContext> section, OrgSectionContext context, string listAddress)
    {
        var record = $"{listAddress}/{Uri.EscapeDataString(context.RecordId)}";
        var href = section.Slug switch
        {
            List => listAddress,
            Overview => record,
            Edit => $"{record}/bearbeiten",
            _ => $"{record}?tab={section.Slug}",
        };
        return new SectionLink(section.Slug, section.Name, section.Group, section.Question(context), href) { Page = section.Page };
    }
}
