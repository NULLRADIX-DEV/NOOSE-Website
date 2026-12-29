using System.Globalization;

namespace NOOSE_Website.Models.Nr;

/// <summary>When a call-out went out and how long it still runs.</summary>
public static class AlarmWording
{
    /// <summary>"Gerade eben", "Vor 8 Minuten", "Heute, 09:30 Uhr" or "Am 19. Dezember, 21:24 Uhr".</summary>
    public static string Sent(DateTime sentUtc, DateTime nowUtc)
    {
        var minutes = (int)(nowUtc - sentUtc).TotalMinutes;
        return minutes switch
        {
            < 1 => "Gerade eben",
            1 => "Vor einer Minute",
            < 60 => $"Vor {minutes} Minuten",
            _ => $"{ListWording.Day(sentUtc, nowUtc)}, {Clock(sentUtc)}",
        };
    }

    /// <summary>A ping's date, "Termin heute, 15:00 Uhr".</summary>
    public static string Appointment(DateTime atUtc, DateTime nowUtc)
    {
        var until = ListWording.Until(atUtc, nowUtc);
        return $"Termin {until}, {Clock(atUtc)}";
    }

    /// <summary>Time left in whole minutes, for lines that do not tick.</summary>
    public static string TimeLeft(TimeSpan left) => left switch
    {
        { Ticks: <= 0 } => "Abgelaufen",
        { TotalMinutes: < 1 } => "Noch weniger als eine Minute",
        { TotalMinutes: < 2 } => "Noch eine Minute",
        { TotalMinutes: < 120 } => $"Noch {(int)left.TotalMinutes} Minuten",
        { TotalHours: < 48 } => $"Noch {(int)left.TotalHours} Stunden",
        _ => $"Noch {(int)left.TotalDays} Tage",
    };

    /// <summary>The ticking time left, to the second below two hours.</summary>
    public static string Countdown(TimeSpan left)
        => left <= TimeSpan.Zero ? "Noch 0:00"
            // pings span days
            : left.TotalHours >= 24 ? $"Noch {(int)left.TotalDays} {(left.TotalDays < 2 ? "Tag" : "Tage")} {left.Hours} Std."
            : left.TotalMinutes >= 120 ? $"Noch {(int)left.TotalHours}:{left.Minutes:00} Std."
            : $"Noch {(int)left.TotalMinutes}:{left.Seconds:00}";

    private static string Clock(DateTime utc)
        => DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture) + " Uhr";
}
