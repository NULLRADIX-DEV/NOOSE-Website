using NOOSE_Website.Models.Navigation;

namespace NOOSE_Website.Navigation.Shell;

/// <summary>One tab of the two header rows: a link, or an area to open.</summary>
public sealed record ShellTab(string Label, string? Href, NavArea? Opens, bool Selected, NavEntry? Entry);

/// <summary>Builds both header rows for one viewer.</summary>
public sealed class ShellNav(Func<NavEntry, bool> allowed, NavPreferences prefs, IReadOnlyList<NavEntry> partnerEntries)
{
    /// <summary>Primary links, then every area that lists something.</summary>
    public IReadOnlyList<ShellTab> FirstRow(ShellNavState state)
    {
        var page = Page(state);
        var shown = state.Opened ?? page?.Area;

        // open to everyone
        var links = NavAreaCatalog.ListedEntries(NavArea.Primary)
            .Where(e => e.Section == NavSection.Primary || allowed(e))
            .Select(e => new ShellTab(e.Label, e.Route, null, state.Opened is null && e.Key == page?.Key, e));

        NavArea[] areas = partnerEntries.Count > 0 ? [NavArea.Partner] : NavAreaCatalog.Areas;
        var openers = areas
            .Where(a => Entries(a).Count > 0)
            .Select(a => new ShellTab(NavAreaCatalog.Name(a), null, a, a == shown, null));

        return [.. links, .. openers];
    }

    /// <summary>Entries of the opened area, else of the page's own; empty on primary pages.</summary>
    public IReadOnlyList<ShellTab> SecondRow(ShellNavState state)
    {
        var page = Page(state);
        if ((state.Opened ?? page?.Area) is not { } area || area == NavArea.Primary)
        {
            return [];
        }

        return Entries(area)
            .Select(e => new ShellTab(e.Label, Target(e), null, page is not null && Holds(e, page.Key), e))
            .ToList();
    }

    private IReadOnlyList<NavEntry> Entries(NavArea area)
        => NavPersonalization.Apply(
            area == NavArea.Partner ? partnerEntries : NavAreaCatalog.DrawerEntries(area, allowed), prefs);

    // partner routes win
    private NavEntry? Page(ShellNavState state)
        => partnerEntries
               .Where(e => Covers(e.Route.Trim('/'), state.Path))
               .MaxBy(e => e.Route.Length)
           ?? Listed(state.CurrentKey is { } key ? NavCatalog.ByKey(key) : null);

    // sections mark the workspace entry
    private static NavEntry? Listed(NavEntry? entry)
        => entry?.Section == NavSection.Administration
            ? NavCatalog.ByKey(AdministrationSections.Key(AdministrationSections.All[0]))
            : entry;

    // whole segments only
    private static bool Covers(string route, string path)
        => path.Equals(route, StringComparison.OrdinalIgnoreCase)
           || path.StartsWith(route + "/", StringComparison.OrdinalIgnoreCase);

    private static bool Holds(NavEntry entry, string key)
        => entry.Key == key || entry.Bundle?.Contains(key, StringComparer.Ordinal) == true;

    private string Target(NavEntry entry)
        => entry.Bundle is null ? entry.Route : NavAreaCatalog.Members(entry, allowed).FirstOrDefault()?.Route ?? entry.Route;
}
