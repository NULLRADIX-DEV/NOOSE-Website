using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Investigations;

/// <summary>The sections of an investigation record, as the loaded detail allows them.</summary>
public static class InvestigationSections
{
    public const string ListAddress = "/ermittlungen";

    public const string List = "alle-akten";

    public const string Overview = "";

    public const string Search = "suche";

    public const string Edit = "bearbeiten";

    /// <summary>Sections whose content the search inside a record never reads.</summary>
    public static IReadOnlyList<string> NeverSearched { get; } =
        [InvestigationTabs.Warrants, InvestigationService.LinksSlug, InvestigationTabs.History];

    private const string Cover = "Tat und Vorwurf";
    private const string File = "Akte";
    private const string Structure = "Struktur";
    private const string Work = "Ermittlung";
    private const string Course = "Verlauf";

    public static string Address(string id) => $"{ListAddress}/{id}";

    /// <summary>A section, with one of its entries where an id is given.</summary>
    public static string Address(string id, string slug, string? entryId = null)
        => entryId is null ? $"{Address(id)}?tab={slug}" : $"{Address(id)}?tab={slug}&eintrag={entryId}";

    /// <summary>The sections this viewer gets, in the order of the side list.</summary>
    public static IReadOnlyList<SectionLink> For(InvestigationDetail detail)
    {
        var access = detail.Access;
        var id = detail.Id;
        var links = new List<SectionLink>
        {
            new(List, $"Alle {InvestigationDisplay.Plural(detail.Kind)}", "", string.Empty,
                $"{ListAddress}{InvestigationKindQuery.Suffix(detail.Kind)}"),
            new(Overview, "Überblick", "", detail.Title, Address(id)),
            new(Search, "In dieser Akte suchen", "", $"Alles zu {detail.Title}", Address(id, Search)),
        };

        void Tab(string slug, string name, string group, string question, string? page = null)
        {
            if (access.CanRead(slug))
            {
                links.Add(new SectionLink(slug, name, group, question, Address(id, slug)) { Page = page });
            }
        }

        Tab(InvestigationTabs.Overview, "Deckblatt", File, "Worum geht es?", Cover);
        Tab(InvestigationTabs.Charges, InvestigationTabs.Label(InvestigationTabs.Charges), File, "Was wird vorgeworfen?", Cover);
        Tab(InvestigationTabs.Narrative, InvestigationTabs.Label(InvestigationTabs.Narrative), File, "Was ist passiert?", Cover);
        Tab(InvestigationTabs.Warrants, InvestigationTabs.Label(InvestigationTabs.Warrants), File, "Was wurde angeordnet?");
        if (access.CanEdit(InvestigationTabs.Overview))
        {
            links.Add(new SectionLink(Edit, "Bearbeiten", File, "Was hat sich geändert?", $"{Address(id)}/bearbeiten"));
        }

        // overview right governs
        if (access.CanRead(InvestigationTabs.Overview))
        {
            links.Add(new SectionLink(InvestigationService.LinksSlug, InvestigationService.LinksSection, Structure,
                "Welche Akten hängen damit zusammen?", Address(id, InvestigationService.LinksSlug)));
        }
        Tab(InvestigationTabs.Participants, InvestigationTabs.Label(InvestigationTabs.Participants), Structure, "Wer darf was?");

        Tab(InvestigationTabs.People, InvestigationTabs.Label(InvestigationTabs.People), Work, "Wer ist beteiligt?");
        Tab(InvestigationTabs.Evidence, InvestigationTabs.Label(InvestigationTabs.Evidence), Work, "Was ist sichergestellt?");
        Tab(InvestigationTabs.Interrogations, InvestigationTabs.Label(InvestigationTabs.Interrogations), Work, "Wer hat was gesagt?");
        Tab(InvestigationTabs.Tasks, InvestigationTabs.Label(InvestigationTabs.Tasks), Work, "Was ist noch zu tun?");

        Tab(InvestigationTabs.Notes, InvestigationTabs.Label(InvestigationTabs.Notes), Course, "Was sollten Kollegen wissen?");
        Tab(InvestigationTabs.History, InvestigationTabs.Label(InvestigationTabs.History), Course, "Was ist der Reihe nach passiert?");
        return links;
    }

    /// <summary>The section of a <c>?tab=</c> value; missing, unknown or forbidden ones give the overview.</summary>
    public static SectionLink Find(IReadOnlyList<SectionLink> links, string? tab)
        => links.FirstOrDefault(l => l.Slug == tab && l.Slug != List && l.Slug != Edit)
           ?? links.First(l => l.Slug == Overview);

    /// <summary>True where the viewer only reads a file that others may change.</summary>
    public static bool ReadsOnly(InvestigationAccessView access)
        => !access.MayWrite && (access.FullAccess || InvestigationTabs.Slugs.Any(s => access.Level(s) == InvestigationAccessLevel.Edit));
}
