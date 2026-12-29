using System.Globalization;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Nr;

/// <summary>Turns fields into instants in Berlin time and tells midnight from no time entered.</summary>
public static class KnownTime
{
    private const string DayField = "yyyy-MM-dd";

    private const string MomentField = "yyyy-MM-ddTHH:mm";

    /// <summary>The flag of the row; on rows from before the flag midnight meant that no time was entered.</summary>
    public static bool Of(DateTime utc, bool? hasTime) => hasTime ?? MeetingTime.Local(utc).TimeOfDay != TimeSpan.Zero;

    /// <summary>"28.12.2026 14:30", or the day alone when nobody knows the time.</summary>
    public static string Text(DateTime utc, bool hasTime)
        => MeetingTime.Local(utc).ToString(hasTime ? "dd.MM.yyyy HH:mm" : "dd.MM.yyyy", CultureInfo.InvariantCulture);

    /// <summary>The text of a WhenInput.</summary>
    public static string Field(DateTime utc, bool hasTime)
        => MeetingTime.Local(utc).ToString(hasTime ? MomentField : DayField, CultureInfo.InvariantCulture);

    /// <summary>Reads a WhenInput; an untouched field keeps the stored instant, even in autumn's doubled hour.</summary>
    public static (DateTime Utc, bool HasTime)? Read(string? field, DateTime? stored = null)
    {
        if (!DateTime.TryParseExact(field, [MomentField, DayField], CultureInfo.InvariantCulture, DateTimeStyles.None, out var local))
        {
            return null;
        }
        var hasTime = field!.Contains('T');
        return stored is { } known && Field(known, hasTime) == field ? (known, hasTime) : (MeetingTime.ToUtc(local), hasTime);
    }
}
