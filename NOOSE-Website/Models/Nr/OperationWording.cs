using System.Globalization;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Models.Nr;

/// <summary>When an operation happens, as its list row says it.</summary>
public static class OperationWording
{
    public const string Open = "Noch offen";

    /// <summary>"Morgen, 04:00 Uhr", "Seit dem 21. Dezember" or "Am 19. Dezember".</summary>
    public static string When(OperationStatus status, DateTime? startUtc, DateTime nowUtc)
    {
        if (startUtc is not { } start)
        {
            return Open;
        }
        return status switch
        {
            OperationStatus.Planned => Planned(start, nowUtc),
            OperationStatus.Running => start > nowUtc ? Planned(start, nowUtc) : Capital(ListWording.Since(start, nowUtc)),
            _ => ListWording.Day(start, nowUtc),
        };
    }

    private static string Planned(DateTime startUtc, DateTime nowUtc)
    {
        var (start, now) = (Local(startUtc), Local(nowUtc));
        var day = (start.Date - now.Date).Days switch
        {
            -1 => "Gestern",
            0 => "Heute",
            1 => "Morgen",
            _ => "Am " + DayMonth(start, now),
        };
        return $"{day}, {start.ToString("HH:mm", CultureInfo.InvariantCulture)} Uhr";
    }

    // day and month stay on one line
    private static string DayMonth(DateTime day, DateTime today)
        => $"{day.Day}.\u00a0{day.ToString(day.Year == today.Year ? "MMMM" : "MMMM yyyy", CultureInfo.GetCultureInfo("de-DE"))}";

    private static DateTime Local(DateTime utc) => DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime();

    private static string Capital(string text) => char.ToUpperInvariant(text[0]) + text[1..];
}
