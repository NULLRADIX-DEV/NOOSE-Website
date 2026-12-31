using System.Globalization;
using NOOSE_Website.Models.Calendar;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;

namespace NOOSE_Website.Services;

/// <summary>When a reminder is announced, and its time in words; days and clocks are Berlin's.</summary>
public static class ReminderTimes
{
    /// <summary>Furthest a lead reaches ahead; the day the clocks go back has 25 hours.</summary>
    public static readonly TimeSpan Reach = TimeSpan.FromHours(25);

    /// <summary>Clock of "morgen früh" and "in einer Woche".</summary>
    private const int MorningHour = 8;

    private const int TitleLimit = 300;

    /// <summary>The instant of the message; a day before means the same clock, not 24 hours.</summary>
    public static DateTime AnnounceAt(DateTime dueUtc, bool hasTime, ReminderLead lead)
        => !hasTime ? dueUtc
            : lead == ReminderLead.OneDay ? MeetingTime.ToUtc(MeetingTime.Local(dueUtc).AddDays(-1))
            : dueUtc.AddMinutes(-(int)lead);

    /// <summary>"18:30 Uhr" or "9 Uhr".</summary>
    public static string Clock(DateTime dueUtc) => WhenWords.Clock(MeetingTime.Local(dueUtc));

    /// <summary>"29.12.2026" or "29.12.2026, 18:30 Uhr".</summary>
    public static string Stamp(DateTime dueUtc, bool hasTime)
    {
        var day = MeetingTime.Local(dueUtc).ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
        return hasTime ? $"{day}, {Clock(dueUtc)}" : day;
    }

    /// <summary>"in 10 Minuten", "um 18:30 Uhr", "morgen um 9 Uhr" or "am 03.01. um 9 Uhr".</summary>
    public static string At(DateTime dueUtc, DateTime nowUtc)
    {
        var minutes = (int)Math.Round((dueUtc - nowUtc).TotalMinutes);
        if (minutes is >= 1 and < 60)
        {
            return minutes == 1 ? "in 1 Minute" : $"in {minutes} Minuten";
        }
        var day = MeetingTime.Day(dueUtc);
        var clock = $"um {Clock(dueUtc)}";
        return (day.DayNumber - MeetingTime.Day(nowUtc).DayNumber) switch
        {
            0 => clock,
            1 => $"morgen {clock}",
            -1 => $"gestern {clock}",
            _ => $"am {day.ToString("dd.MM.", CultureInfo.InvariantCulture)} {clock}",
        };
    }

    /// <summary>"seit 14:30 Uhr", "seit gestern um 14:30 Uhr" or only the days.</summary>
    public static string Since(DateTime dueUtc, DateTime nowUtc)
        => (MeetingTime.Day(nowUtc).DayNumber - MeetingTime.Day(dueUtc).DayNumber) switch
        {
            <= 0 => $"seit {Clock(dueUtc)}",
            1 => $"seit gestern um {Clock(dueUtc)}",
            _ => ListWording.Since(dueUtc, nowUtc),
        };

    /// <summary>The line in the bell and the push: time, record and note.</summary>
    public static string Title(string record, string? note, DateTime dueUtc, bool hasTime, DateTime nowUtc)
    {
        var title = $"{(hasTime ? $"Reminder {At(dueUtc, nowUtc)}" : "Reminder fällig")}: „{record}“";
        if (!string.IsNullOrWhiteSpace(note))
        {
            title += $", {note.Trim()}";
        }
        return Cut(title);
    }

    /// <summary>The line for Discord: when, never which record.</summary>
    public static string Notice(DateTime dueUtc, bool hasTime, DateTime nowUtc)
        => !hasTime ? "⏰ Ein Reminder ist fällig."
            : $"⏰ Ein Reminder {(nowUtc - dueUtc > TimeSpan.FromMinutes(1) ? "war" : "ist")} {At(dueUtc, nowUtc)} fällig.";

    public static string Cut(string title) => title.Length > TitleLimit ? title[..(TitleLimit - 3)] + "…" : title;

    /// <summary>One sentence for the form: when the message comes.</summary>
    public static string Announcement(DateTime? due, bool hasTime, ReminderLead lead, DateTime nowUtc)
    {
        if (due is not { } dueUtc)
        {
            return "Wähl zuerst einen Tag.";
        }
        var at = AnnounceAt(dueUtc, hasTime, lead);
        if (at > nowUtc)
        {
            var local = MeetingTime.Local(at);
            var when = $"{WhenWords.Lower(WhenWords.Day(local, MeetingTime.Local(nowUtc)))} um {WhenWords.Clock(local)}";
            return hasTime ? $"Die Meldung kommt {when}." : $"Ohne Uhrzeit gilt er den ganzen Tag, die Meldung kommt {when}.";
        }
        if (hasTime)
        {
            return $"{(dueUtc > nowUtc ? "Der Vorlauf ist schon vorbei" : "Dieser Zeitpunkt ist schon vorbei")}, die Meldung kommt sofort.";
        }
        return MeetingTime.Day(dueUtc) == MeetingTime.Day(nowUtc)
            ? "Ohne Uhrzeit gilt er den ganzen Tag, die Meldung kommt sofort."
            : "Dieser Tag ist schon vorbei, die Meldung kommt sofort.";
    }

    /// <summary>The quick choices of the form, in Berlin time; no evening once it is over.</summary>
    public static IReadOnlyList<(string Label, DateTime Local)> Quick(DateTime nowUtc)
    {
        var now = MeetingTime.Local(nowUtc);
        var choices = new List<(string, DateTime)>();
        if (now.Hour < 21)
        {
            var evening = now.Hour < 18 ? 18 : 21;
            choices.Add(("Heute Abend", now.Date.AddHours(evening)));
        }
        choices.Add(("Morgen früh", now.Date.AddDays(1).AddHours(MorningHour)));
        choices.Add(("In einer Woche", now.Date.AddDays(7).AddHours(MorningHour)));
        return choices;
    }
}
