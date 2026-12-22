using System.Globalization;

namespace NOOSE_Website.Services;

/// <summary>Allowed badge numbers, 1 to 40.</summary>
public static class BadgeNumbers
{
    public static IReadOnlyList<string> All { get; } =
        Enumerable.Range(1, 40).Select(n => n.ToString(CultureInfo.InvariantCulture)).ToList();

    /// <summary>Numeric order, with missing and legacy values last.</summary>
    public static int SortKey(string? value)
        => int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : int.MaxValue;

    public static bool IsAllowed(string? value)
        => string.IsNullOrWhiteSpace(value)
            || All.Contains(value.Trim(), StringComparer.Ordinal);

    public static string? Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return value.Trim();
    }
}
