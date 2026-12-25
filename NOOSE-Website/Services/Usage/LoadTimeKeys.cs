using System.Reflection;
using Microsoft.AspNetCore.Components;

namespace NOOSE_Website.Services.Usage;

/// <summary>Turns the open page into an anonymous key: its route template, never the address.</summary>
public static class LoadTimeKeys
{
    /// <summary>The page's route template that fits the path, without constraints; null for a page without one.</summary>
    public static string? Template(Type? pageType, string path)
    {
        if (pageType is null)
        {
            return null;
        }
        var templates = pageType.GetCustomAttributes<RouteAttribute>(inherit: false)
            .Select(r => r.Template)
            .ToList();
        if (templates.Count == 0)
        {
            return null;
        }
        var segments = Split(path);
        var match = templates.FirstOrDefault(t => Fits(Split(t), segments)) ?? templates[0];
        return Normalize(match);
    }

    /// <summary>A route template as it is stored: leading slash, no constraints.</summary>
    public static string Normalize(string template) => "/" + string.Join('/', Split(template).Select(Plain));

    /// <summary>Key of a section switch on a page.</summary>
    public static string Section(string template, string slug) => $"{template} · {slug}";

    private static string[] Split(string value)
    {
        var path = value.Split('?', '#')[0];
        return path.Split('/', StringSplitOptions.RemoveEmptyEntries);
    }

    private static bool Fits(string[] template, string[] path)
        => template.Length == path.Length
           && template.Zip(path).All(p => IsParameter(p.First)
                                          || string.Equals(p.First, Uri.UnescapeDataString(p.Second),
                                              StringComparison.OrdinalIgnoreCase));

    private static bool IsParameter(string segment) => segment.StartsWith('{') && segment.EndsWith('}');

    // strips constraints
    private static string Plain(string segment)
    {
        if (!IsParameter(segment))
        {
            return segment;
        }
        var name = segment[1..^1].Split(':')[0].TrimStart('*').TrimEnd('?');
        return "{" + name + "}";
    }
}
