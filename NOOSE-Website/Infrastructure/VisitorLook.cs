using System.Collections.Concurrent;
using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Endpoints;
using Microsoft.AspNetCore.Components.Routing;
using NOOSE_Website.Authorization;
using NOOSE_Website.Components.Layout;
using NOOSE_Website.Components.Pages;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Infrastructure;

/// <summary>Decides which files a page loads: a visitor of the public site gets its own small set and nothing else.</summary>
public static class VisitorLook
{
    private static readonly ConcurrentDictionary<Type, bool> Known = new();

    /// <summary>Scripts the public pages import; the import map of a visitor names these and no others.</summary>
    public static readonly IReadOnlySet<string> Modules = new HashSet<string>(StringComparer.Ordinal)
    {
        "nr/amt.js", "nr/amt-bilder.js", "nr/schwarm.js", "nr/faden.js", "nr/gesicht.js", "nr/linien.js",
        "nr/vorschau.js", "nr/uhr.js", "nr/titel.js", "js/fotoeinfuegen.js",
    };

    /// <summary>True for a page that renders in the public shell, whoever looks at it.</summary>
    public static bool IsPublicPage(HttpContext context) => PageOf(context) is { } page && IsPublicPage(page);

    /// <summary>True when the visitor's own set is enough: a public page, and nobody who may see the internal shell there.</summary>
    /// <remarks>Signed in, a circuit can lead on to pages that need the full set.</remarks>
    public static bool Applies(HttpContext context, ClaimsPrincipal user)
        => IsPublicPage(context) && !(user.Identity?.IsAuthenticated == true
            // status pages may show the internal shell
            && (user.GetStatus() == AgentStatus.Active || context.AcceptsInteractiveRouting()));

    /// <summary>True when the page's layout is the public shell or may turn into it.</summary>
    public static bool IsPublicPage(Type page)
        => Known.GetOrAdd(page, static type =>
        {
            var layout = type.GetCustomAttribute<LayoutAttribute>()?.LayoutType;
            return layout == typeof(PublicSiteLayout) || layout == typeof(PublicLayout) || layout == typeof(StatusPageLayout)
                // answers every unknown address with the status page
                || type == typeof(UnmatchedRoute);
        });

    /// <summary>True when the page draws with the public script: public pages and the own areas.</summary>
    public static bool Draws(HttpContext context) => IsPublicPage(context) || PageOf(context) is { } page && IsOwnArea(page);

    /// <summary>True for a page of the own area or of the applicant portal.</summary>
    public static bool IsOwnArea(Type page)
        => page.GetCustomAttribute<LayoutAttribute>()?.LayoutType is { } layout
            && (layout == typeof(BuergerLayout) || layout == typeof(ApplicantPortalLayout));

    /// <summary>The import map without the names of internal scripts.</summary>
    public static ImportMapDefinition ImportMap(ResourceAssetCollection assets)
    {
        var full = ImportMapDefinition.FromResourceCollection(assets);
        var imports = (full.Imports ?? new Dictionary<string, string>())
            .Where(i => Modules.Contains(Plain(i.Key)))
            .ToDictionary(i => i.Key, i => i.Value, StringComparer.Ordinal);
        var integrity = full.Integrity?
            .Where(i => imports.ContainsKey(i.Key) || imports.ContainsValue(i.Key))
            .ToDictionary(i => i.Key, i => i.Value, StringComparer.Ordinal);
        return new ImportMapDefinition(imports, null, integrity);
    }

    private static string Plain(string key) => key.StartsWith("./", StringComparison.Ordinal) ? key[2..] : key;

    private static Type? PageOf(HttpContext context) => context.GetEndpoint()?.Metadata.GetMetadata<ComponentTypeMetadata>()?.Type;
}
