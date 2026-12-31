using NOOSE_Website.Models.Navigation;

namespace NOOSE_Website.Navigation.Shell;

/// <summary>What one viewer may see in the shell.</summary>
public sealed record ShellViewer(Func<NavEntry, bool> Allowed, NavPreferences Prefs, IReadOnlyList<NavEntry> PartnerEntries)
{
    /// <summary>Nothing until the rights are known.</summary>
    public static readonly ShellViewer Closed = new(_ => false, new NavPreferences(), []);

    /// <summary>Listed entries of one area, personalised.</summary>
    public IReadOnlyList<NavEntry> Entries(NavArea area)
        => NavPersonalization.Apply(
            area == NavArea.Partner ? PartnerEntries : NavAreaCatalog.DrawerEntries(area, Allowed), Prefs);

    /// <summary>Entry of a path; partner routes win.</summary>
    public NavEntry? PageAt(string path)
    {
        var clean = path.Split('?', '#')[0].Trim('/');
        return PartnerEntries
                   .Where(e => Covers(e.Route.Trim('/'), clean))
                   .MaxBy(e => e.Route.Length)
               ?? NavCatalog.ByRoute(clean);
    }

    // whole segments only
    private static bool Covers(string route, string path)
        => path.Equals(route, StringComparison.OrdinalIgnoreCase)
           || path.StartsWith(route + "/", StringComparison.OrdinalIgnoreCase);
}
