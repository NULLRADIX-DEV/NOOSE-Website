using System.Globalization;

namespace NOOSE_Website.Models.Nr;

/// <summary>Turns a stored moment (UTC, round trip form) into the value of a date field with time, and back.</summary>
public static class MomentText
{
    private const string Field = "yyyy-MM-ddTHH:mm";

    public static string ToField(string? stored)
        => DateTime.TryParse(stored, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var value)
            ? value.ToLocalTime().ToString(Field, CultureInfo.InvariantCulture)
            : string.Empty;

    /// <summary>Null for an empty or unreadable field.</summary>
    public static string? FromField(string? value)
        => DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal | DateTimeStyles.AdjustToUniversal,
            out var utc)
            ? utc.ToString("o", CultureInfo.InvariantCulture)
            : null;
}
