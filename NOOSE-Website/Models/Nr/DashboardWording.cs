using System.Globalization;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Dashboard;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Nr;

/// <summary>The sentences of the dashboard.</summary>
public static class DashboardWording
{
    public const int UrgentFollowupLimit = 5;

    public static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("de-DE");

    public static string Number(int n) => n.ToString("N0", Culture);

    public static string Percent(int n, int of)
        => $"{(of == 0 ? 0 : (int)Math.Round(100.0 * n / of, MidpointRounding.AwayFromZero))}\u00a0%";

    // two words stay on one line
    public static string Greeting(int hour) => hour switch
    {
        < 5 => "Noch\u00a0wach",
        < 11 => "Guten\u00a0Morgen",
        < 18 => "Guten\u00a0Tag",
        _ => "Guten\u00a0Abend",
    };

    /// <summary>One line for the first steps: how far, and the next open one; null once all are done.</summary>
    public static UrgentView? FirstSteps(IReadOnlyList<Onboarding.Step> steps)
        => steps.FirstOrDefault(s => !s.Done) is { } next
            ? new UrgentView($"Erste Schritte, {steps.Count(s => s.Done)} von {steps.Count} erledigt", next.Text, next.Href, false)
            : null;

    public static string PulseHeading(bool ownOnly) => ownOnly ? "Deine Änderungen" : "Was ist im Dienst los?";

    public static string DotSentence(int per)
        => per <= 1 ? "Jeder Punkt ist eine Akte." : $"Jeder Punkt steht für {Number(per)} Akten.";

    public static string BallSentence(int per)
        => per <= 1 ? "Jede Kugel ist ein Antrag." : $"Jede Kugel steht für {Number(per)} Anträge.";

    /// <summary>Null while every change has its own bead.</summary>
    public static string? BeadSentence(int per)
        => per <= 1 ? null : $"Jede Perle steht für {Number(per)} Änderungen.";

    /// <summary>The sentence under the greeting; a part that is unknown or not the viewer's is null.</summary>
    public static string? Summary(int? due, int? requests)
    {
        var followups = due switch
        {
            null => null,
            0 => "Gerade ist nichts fällig",
            1 => "Ein Reminder steht an",
            _ => $"{Number(due.Value)} Reminder stehen an",
        };
        var open = requests switch
        {
            null => null,
            0 => "kein Antrag wartet auf eine Entscheidung",
            1 => "ein Antrag wartet auf eine Entscheidung",
            _ => $"{Number(requests.Value)} Anträge warten auf eine Entscheidung",
        };
        if (followups is null)
        {
            return open is null ? null : $"{char.ToUpper(open[0], Culture)}{open[1..]}.";
        }
        return open is null ? $"{followups}." : $"{followups}, {open}.";
    }

    /// <summary>Follow-ups up to the end of today for "Jetzt wichtig", the most overdue first.</summary>
    public static IReadOnlyList<UrgentView> Followups(IEnumerable<FollowupDashboardItem> due, DateTime nowUtc)
    {
        var today = MeetingTime.Day(nowUtc);
        return due.OrderBy(f => f.DueAt)
            .Take(UrgentFollowupLimit)
            .Select(f =>
            {
                var day = MeetingTime.Day(f.DueAt);
                var overdue = day < today;
                var clock = f.HasTime ? $" um {ReminderTimes.Clock(f.DueAt)}" : null;
                var when = overdue ? $"seit {ShortDay(day, today)}{clock} überfällig"
                    : f.HasTime ? f.DueAt > nowUtc ? $"heute{clock}" : $"{ReminderTimes.Since(f.DueAt, nowUtc)} fällig"
                    : "heute fällig";
                var note = f.Note?.Trim();
                var sub = string.IsNullOrEmpty(note) ? $"{char.ToUpper(when[0], Culture)}{when[1..]}" : $"{note}, {when}";
                return new UrgentView(f.Display, sub, f.Href ?? FollowupPlanRules.Route, overdue);
            })
            .ToList();
    }

    /// <summary>The line about open requests; null while none waits.</summary>
    public static UrgentView? Requests(IReadOnlyList<DistributionSegment> kinds, string href, int chapter)
    {
        var total = kinds.Sum(k => k.Count);
        if (total == 0)
        {
            return null;
        }
        var parts = kinds.Where(k => k.Count > 0).Take(2).Select(k => Kind(k.Designation, k.Count)).ToList();
        var title = total == 1 ? "Ein offener Antrag" : $"{Number(total)} offene Anträge";
        return new UrgentView(title, $"Darunter {string.Join(" und ", parts)}", href, false, chapter);
    }

    /// <summary>Which way a score went over its last states.</summary>
    public static string Trend(IReadOnlyList<int> history)
    {
        var change = history.Count < 2 ? 0 : history[^1] - history[0];
        return change > 2 ? $"Um {change} gestiegen" : change < -2 ? $"Um {-change} gesunken" : "Unverändert";
    }

    /// <summary>A day in words; day and month stay on one line.</summary>
    public static string LongDay(DateOnly day) => day.ToString("dddd, d.\u00a0MMMM", Culture);

    /// <summary>What stands under the figure of the chosen day.</summary>
    public static string PulseLine(DateOnly day, int count, bool today)
        => $"{(count == 1 ? "Änderung" : "Änderungen")} am {LongDay(day)}{(today ? " bis jetzt" : "")}";

    /// <summary>"d.M.", with the year only outside this one.</summary>
    public static string ShortDay(DateOnly day, DateOnly today)
        => day.ToString(day.Year == today.Year ? "d.M." : "d.M.yyyy", Culture);

    private static string Kind(string designation, int count)
    {
        var (one, many) = designation switch
        {
            "Hochstufung" => ("eine Hochstufung", "Hochstufungen"),
            "Registrierung" => ("eine Registrierung", "Registrierungen"),
            "Namensänderung" => ("eine Namensänderung", "Namensänderungen"),
            "Taskforce" => ("eine Taskforce", "Taskforces"),
            "Beförderung" => ("eine Beförderung", "Beförderungen"),
            _ => ($"ein {designation}", designation),
        };
        return count == 1 ? one : $"{Number(count)} {many}";
    }
}
