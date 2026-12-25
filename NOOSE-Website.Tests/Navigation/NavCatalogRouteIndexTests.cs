using System.Runtime.CompilerServices;
using NOOSE_Website.Navigation;

namespace NOOSE_Website.Tests.Navigation;

/// <summary>The route index answers exactly like the longest-prefix scan it replaced.</summary>
public class NavCatalogRouteIndexTests
{
    private static NavEntry? LinearScan(string? relativePath)
    {
        var path = (relativePath ?? string.Empty).Split('?')[0].Split('#')[0].Trim('/').ToLowerInvariant();
        if (path.Length == 0)
        {
            return NavCatalog.ByKey("dashboard");
        }
        NavEntry? best = null;
        var bestLen = -1;
        foreach (var e in NavCatalog.Internal)
        {
            var route = e.Route.Trim('/').ToLowerInvariant();
            if (route.Length == 0)
            {
                continue;
            }
            if ((path == route || path.StartsWith(route + "/", StringComparison.Ordinal)) && route.Length > bestLen)
            {
                best = e;
                bestLen = route.Length;
            }
        }
        return best;
    }

    [Fact]
    public void Index_matches_the_linear_scan_for_every_catalog_route_and_subpaths()
    {
        var paths = new List<string?> { null, string.Empty, "/", "unbekannt", "/unbekannt/abc", "a//b", "?tab=x", "#a" };
        foreach (var route in NavCatalog.Internal.Select(e => e.Route).Distinct())
        {
            var r = route.TrimEnd('/');
            paths.AddRange([route, r + "/neu", r + "/{id}", r + "/{id}/bearbeiten", r + "/abc/def/ghi", route.ToUpperInvariant(),
                r + "?tab=x", r + "/abc?tab=x", r + "#a", r + "/abc#a", r + "x", r + "//abc", "/" + r.Trim('/') + "/"]);
        }

        foreach (var path in paths)
        {
            Assert.Equal(LinearScan(path)?.Key, NavCatalog.ByRoute(path)?.Key);
        }
    }

    [Fact]
    public void Equal_routes_keep_the_first_entry()
    {
        var groups = NavCatalog.Internal.GroupBy(e => e.Route.Trim('/').ToLowerInvariant()).Where(g => g.Key.Length > 0 && g.Count() > 1).ToList();

        Assert.NotEmpty(groups);
        foreach (var g in groups)
        {
            Assert.Equal(g.First().Key, NavCatalog.ByRoute(g.Key)?.Key);
        }
        Assert.Equal("fraktionen", NavCatalog.ByRoute("/fraktionen")!.Key);
    }

    [Fact]
    public void Error_boundary_key_ignores_the_query()
    {
        var layout = File.ReadAllText(Path.Combine(SourceRoot(), "Components", "Layout", "MainLayout.razor"));

        Assert.Contains("<PageErrorBoundary @key=\"CurrentLocation.Path\"", layout);
        Assert.DoesNotContain("<PageErrorBoundary @key=\"CurrentPath\"", layout);
        Assert.DoesNotContain("<PageErrorBoundary @key=\"Nav.Uri\"", layout);
    }

    private static string SourceRoot([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website"));
}
