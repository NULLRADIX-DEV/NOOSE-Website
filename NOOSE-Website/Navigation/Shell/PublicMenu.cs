using NOOSE_Website.Models.Public;
using NOOSE_Website.Services.Public;

namespace NOOSE_Website.Navigation.Shell;

/// <summary>One link of the public header.</summary>
public sealed record PublicLink(string Label, string Href, bool Current);

/// <summary>One entry of the first header row; several links open as the second row.</summary>
public sealed record PublicArea(string Label, IReadOnlyList<PublicLink> Links)
{
    /// <summary>Where the entry leads without a script.</summary>
    public string Href => Links[0].Href;

    public bool Current => Links.Any(l => l.Current);
}

/// <summary>The public header out of what the module service lists; it adds no page of its own.</summary>
public static class PublicMenu
{
    public const string PeopleHazards = "/gefahr/personen";
    public const string OrganisationHazards = "/gefahr/fraktionen";

    private const string Wanted = "Fahndung";
    private const string Situation = "Lage";
    private const string Agency = "Behörde";

    // the module's own group comes first within an area
    private static readonly (string Name, string[] Modules)[] Areas =
    [
        (Wanted, [PublicModules.Wanted, PublicModules.WantedArchive, PublicModules.Tips]),
        (Situation, [PublicModules.HazardLevel, PublicModules.Warnings, PublicModules.HazardLists]),
        (Agency, [PublicModules.Leadership, PublicModules.Organisations, PublicModules.InfoPages, PublicModules.Press,
            PublicModules.SituationReports, PublicModules.Law, PublicModules.Faq]),
        ("Karriere", [PublicModules.Careers]),
    ];

    /// <summary>Areas for one path; modules that are off are not in <paramref name="snapshot"/>'s entries and leave no gap.</summary>
    /// <param name="path">Path of the address, without query.</param>
    /// <param name="mine">Entries of the signed-in visitor.</param>
    public static IReadOnlyList<PublicArea> Build(PublicModuleSnapshot snapshot, string path, IReadOnlyList<CitizenNavEntry> mine)
    {
        var entries = snapshot.NavEntries();
        var areas = new List<PublicArea> { new("Start", [new("Start", "/", path is "" or "/")]) };
        foreach (var (name, _) in Areas)
        {
            var links = entries
                .Where(m => m.Key != PublicModules.PublicSearch && AreaOf(m.Key) == name)
                // the agency's own pages before the lists that belong to the manhunt
                .OrderBy(m => name == Wanted || m.Group == PublicModuleGroup.Behoerde ? 0 : 1)
                .SelectMany(m => Links(m, snapshot))
                .Select(l => new PublicLink(l.Label, l.Href, IsAt(path, l.Href)))
                .ToList();
            if (links.Count > 0)
            {
                areas.Add(new(links.Count == 1 ? links[0].Label : name, links));
            }
        }
        if (mine.Count > 0)
        {
            areas.Add(new("Mein Bereich", mine.Select(e => new PublicLink(e.Label, e.Href, IsMine(path, e.Href))).ToList()));
        }
        return areas;
    }

    /// <summary>The search page while its module is on.</summary>
    public static PublicLink? Search(PublicModuleSnapshot snapshot)
        => snapshot.NavEntries().FirstOrDefault(m => m.Key == PublicModules.PublicSearch) is { NavRoute: { } route } module
            ? new PublicLink(module.LabelOverride ?? "Suchen", route, false)
            : null;

    /// <summary>Area a module stands in; one nobody sorted belongs to the agency.</summary>
    public static string AreaOf(string module)
        => Areas.FirstOrDefault(a => a.Modules.Contains(module, StringComparer.Ordinal)).Name ?? Agency;

    private static IEnumerable<(string Label, string Href)> Links(PublicModuleState module, PublicModuleSnapshot snapshot)
    {
        if (module.Key == PublicModules.HazardLists)
        {
            // each list needs the module its rows come from, else the link would lead nowhere
            var people = snapshot.IsEnabled(PublicModules.Wanted);
            var organisations = snapshot.IsEnabled(PublicModules.Organisations);
            if (people)
            {
                yield return (HazardLabel(module, "Personen", organisations), PeopleHazards);
            }
            if (organisations)
            {
                yield return (HazardLabel(module, "Organisationen", people), OrganisationHazards);
            }
            yield break;
        }
        // "Lage" would stand twice, once as the area
        var plain = module.Key == PublicModules.HazardLevel && module.LabelOverride is null;
        yield return (plain ? "Gefahrenlage" : module.Label, module.NavRoute!);
    }

    // an own name stands before both
    private static string HazardLabel(PublicModuleState module, string kind, bool both)
        => module.LabelOverride is not { } own ? $"Gefährliche {kind}" : both ? $"{own}: {kind}" : own;

    // a typed /Gesucht is the same page, and a notice belongs to its board
    private static bool IsAt(string path, string href)
        => path.Equals(href, StringComparison.OrdinalIgnoreCase) || path.StartsWith(href + "/", StringComparison.OrdinalIgnoreCase);

    // the overview is no parent of its siblings
    private static bool IsMine(string path, string href)
        => href == "/buerger" ? path.Equals(href, StringComparison.OrdinalIgnoreCase) : IsAt(path, href);
}
