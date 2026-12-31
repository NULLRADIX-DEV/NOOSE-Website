using System.Globalization;
using System.Text.RegularExpressions;

namespace NOOSE_Website.Models.Nr;

/// <summary>A time of day as people type it: 18:30, 18.30, 1830, 7 or "18 Uhr".</summary>
public static partial class ClockText
{
    [GeneratedRegex(@"^\s*(?:(\d{1,2})(?:\s*[:.,h]\s*(\d{1,2}))?|(\d{1,2})(\d{2}))\s*(?:uhr)?\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Typed();

    public static bool TryRead(string? text, out TimeSpan time)
    {
        time = default;
        if (Typed().Match(text ?? string.Empty) is not { Success: true } match)
        {
            return false;
        }
        var packed = match.Groups[3].Success;
        var hour = Number(match.Groups[packed ? 3 : 1]);
        var minute = Number(match.Groups[packed ? 4 : 2]);
        if (hour > 23 || minute > 59)
        {
            return false;
        }
        time = new TimeSpan(hour, minute, 0);
        return true;
    }

    public static string Write(TimeSpan? time) => time is { } at ? at.ToString(@"hh\:mm", CultureInfo.InvariantCulture) : string.Empty;

    private static int Number(Group part) => part.Success ? int.Parse(part.ValueSpan, CultureInfo.InvariantCulture) : 0;
}
