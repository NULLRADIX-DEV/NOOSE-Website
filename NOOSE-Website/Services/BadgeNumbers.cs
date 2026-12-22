using System.Globalization;

namespace NOOSE_Website.Services;

/// <summary>Allowed badge numbers, 01 to 99.</summary>
public static class BadgeNumbers
{
    public static IReadOnlyList<string> All { get; } =
        Enumerable.Range(1, 99).Select(n => n.ToString("00", CultureInfo.InvariantCulture)).ToList();

    /// <summary>Numeric order, with missing and legacy values last.</summary>
    public static int SortKey(string? value)
        => int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : int.MaxValue;

    public static bool IsAllowed(string? value)
        => string.IsNullOrWhiteSpace(value)
            || All.Contains(Normalize(value), StringComparer.Ordinal);

    /// <summary>Trims and pads 4 to 04.</summary>
    public static string? Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        return trimmed is [>= '1' and <= '9'] ? "0" + trimmed : trimmed;
    }
}
