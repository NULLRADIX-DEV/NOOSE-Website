using System.Globalization;
using System.Text.RegularExpressions;

namespace NOOSE_Website.Models.Nr;

/// <summary>Numbers as agents type them: a comma for decimals, dots only between thousands.</summary>
/// <remarks>The script bedienung.js reads the same way.</remarks>
public static partial class NumberText
{
    [GeneratedRegex(@"[\s\u00a0\u202f']")]
    private static partial Regex Gaps();

    [GeneratedRegex(@"^[+-]?\d{1,3}(\.\d{3})+$")]
    private static partial Regex Thousands();

    /// <summary>False for an empty or unreadable text.</summary>
    public static bool TryRead(string? text, out decimal value)
    {
        var plain = Gaps().Replace(text ?? string.Empty, string.Empty).Replace('\u2212', '-');
        if (plain.Contains(',') || Thousands().IsMatch(plain))
        {
            plain = plain.Replace(".", string.Empty).Replace(',', '.');
        }
        return decimal.TryParse(plain, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value);
    }

    /// <summary>The text of a field: no thousands, no trailing zeros.</summary>
    public static string Write(decimal? value)
        => value?.ToString("0.############", CultureInfo.InvariantCulture).Replace('.', ',') ?? string.Empty;
}
