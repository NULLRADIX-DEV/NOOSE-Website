using System.Reflection;

namespace NOOSE_Website.Infrastructure;

/// <summary>The running build number.</summary>
public static class AppBuild
{
    private const int MaxLength = 20;

    /// <summary>Informational version of the app; "?" if it has none.</summary>
    public static string Name { get; } = Read();

    /// <summary>True only if both are version numbers and the first is higher.</summary>
    public static bool IsNewer(string? build, string? than)
        => Version.TryParse(build, out var newer) && Version.TryParse(than, out var older) && newer > older;

    private static string Read()
    {
        var raw = Assembly.GetEntryAssembly()
            ?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return "?";
        }
        return raw.Length > MaxLength ? raw[..MaxLength] : raw;
    }
}
