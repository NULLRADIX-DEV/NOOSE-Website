using NOOSE_Website.Navigation.Shell;

namespace NOOSE_Website.Models.WantedDesk;

/// <summary>The pages of the wanted desk and their addresses.</summary>
public static class WantedPages
{
    public const string Address = "/fahndung";

    public const string Board = "fahndung";
    public const string Notices = "oeffentlich";
    public const string Profiles = "organisationen";
    public const string Objections = "einsprueche";
    public const string Observations = "observationen";
    public const string Docs = "doks";

    private static readonly (string Tab, string Label, bool InternalOnly)[] All =
    [
        (Board, "Gesucht", false),
        (Notices, "Öffentliche Ausschreibungen", true),
        (Profiles, "Öffentliche Organisationsprofile", true),
        (Objections, "Einsprüche", true),
        (Observations, "Observationen", false),
        (Docs, "Vernehmungen und Maßnahmen", false),
    ];

    /// <summary>Slugs a partner never gets.</summary>
    public static IReadOnlyList<string> InternalOnly { get; } = All.Where(p => p.InternalOnly).Select(p => p.Tab).ToList();

    public static string Of(string tab) => tab == Board ? Address : $"{Address}?tab={tab}";

    public static string Entry(string tab, string id) => $"{Address}?tab={tab}&eintrag={Uri.EscapeDataString(id)}";

    /// <summary>The page of a <c>?tab=</c> value; unknown or forbidden ones give the board.</summary>
    public static string Known(string? tab, bool internalAgent)
        => All.Any(p => p.Tab == tab && (internalAgent || !p.InternalOnly)) ? tab! : Board;

    public static IReadOnlyList<SideLink> Pages(string current, bool internalAgent)
        => All.Where(p => internalAgent || !p.InternalOnly)
            .Select(p => new SideLink(p.Label, Of(p.Tab), null, p.Tab == current))
            .ToList();
}
