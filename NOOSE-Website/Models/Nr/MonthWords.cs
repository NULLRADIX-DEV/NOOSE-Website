using System.Globalization;

namespace NOOSE_Website.Models.Nr;

/// <summary>Dates as list rows and their headings say them.</summary>
public static class MonthWords
{
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    public static DateTime Local(DateTime utc) => DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime();

    public static string Month(DateTime utc) => Local(utc).ToString("MMMM yyyy", German);

    public static string Day(DateTime utc) => Local(utc).ToString("dd.MM.", CultureInfo.InvariantCulture);

    public static string Moment(DateTime utc) => Local(utc).ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture);
}
