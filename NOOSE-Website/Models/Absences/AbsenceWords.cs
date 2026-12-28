using System.Globalization;
using NOOSE_Website.Models.Analysis;
using NOOSE_Website.Models.Calendar;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Scenes;

namespace NOOSE_Website.Models.Absences;

/// <summary>Who is away and until when, in words; days only, never a reason.</summary>
public static class AbsenceWords
{
    /// <summary>Lines beside one strip of days.</summary>
    public const int PageSize = MoneyScenes.GapLimit;

    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    private static DateTime Date(DateOnly day) => day.ToDateTime(TimeOnly.MinValue);

    /// <summary>"04.01.", "04. bis 09.01." or "28.12. bis 03.01.".</summary>
    public static string Span(DateOnly from, DateOnly to)
    {
        string Short(DateOnly day) => day.ToString("dd.MM.", CultureInfo.InvariantCulture);
        return from == to ? Short(from)
            : from.Month == to.Month && from.Year == to.Year ? $"{from.ToString("dd.", CultureInfo.InvariantCulture)} bis {Short(to)}"
            : $"{Short(from)} bis {Short(to)}";
    }

    /// <summary>"am 4. Januar", "vom 4. bis 9. Januar" or "vom 28. Dezember bis 3. Januar 2027".</summary>
    public static string Period(DateOnly from, DateOnly to, DateOnly today)
        => from == to ? $"am {WhenWords.Date(Date(from), Date(today))}"
            : from.Month == to.Month && from.Year == to.Year ? $"vom {from.Day}. bis {WhenWords.Date(Date(to), Date(today))}"
            : $"vom {WhenWords.Date(Date(from), Date(today))} bis {WhenWords.Date(Date(to), Date(today))}";

    public static string Days(int days) => days == 1 ? "ein Tag" : $"{NumberWords.Of(days)} Tage";

    /// <summary>"nur heute", "bis morgen", "bis Freitag", "bis 9. Januar".</summary>
    public static string Until(DateOnly to, DateOnly today) => (to.DayNumber - today.DayNumber) switch
    {
        <= 0 => "nur noch heute",
        1 => "bis morgen",
        <= 6 => $"bis {to.ToString("dddd", German)}",
        _ => $"bis {WhenWords.Date(Date(to), Date(today))}",
    };

    /// <summary>"morgen", "am Freitag", "ab dem 4. Januar".</summary>
    public static string FromWhen(DateOnly from, DateOnly today) => (from.DayNumber - today.DayNumber) switch
    {
        <= 1 => "ab morgen",
        <= 6 => $"ab {from.ToString("dddd", German)}",
        _ => $"ab dem {WhenWords.Date(Date(from), Date(today))}",
    };

    public static bool Now(AbsenceRow row, DateOnly today) => row.FromDate <= today && row.ToDate >= today;

    /// <summary>Who is away today, each once with the day that ends it.</summary>
    public static IReadOnlyList<AbsenceRow> Away(IEnumerable<AbsenceRow> rows, DateOnly today)
        => rows.Where(r => Now(r, today))
            .GroupBy(r => r.AgentId, StringComparer.Ordinal)
            .Select(g => g.OrderByDescending(r => r.ToDate).First())
            .OrderBy(r => r.ToDate).ThenBy(r => r.Codename, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

    /// <summary>The next one to leave.</summary>
    public static AbsenceRow? Next(IEnumerable<AbsenceRow> rows, DateOnly today)
        => rows.Where(r => r.FromDate > today).OrderBy(r => r.FromDate).ThenBy(r => r.Codename, StringComparer.CurrentCultureIgnoreCase).FirstOrDefault();

    /// <summary>"Luchs fehlt bis Freitag. Als Nächstes geht Habicht, ab dem 4. Januar."</summary>
    public static string Sentence(IReadOnlyList<AbsenceRow> rows, DateOnly today)
    {
        var away = Away(rows, today);
        var now = away.Count switch
        {
            0 => "Heute fehlt niemand.",
            1 => $"{away[0].Codename} fehlt {Until(away[0].ToDate, today)}.",
            _ => $"Heute fehlen {Names(away.Select(a => a.Codename).ToList())}.",
        };
        return Next(rows, today) is { } next ? $"{now} Als Nächstes geht {next.Codename}, {FromWhen(next.FromDate, today)}." : now;
    }

    // three names stand, the rest is a number
    private static string Names(IReadOnlyList<string> names)
        => names.Count <= 4 ? NumberWords.Join(names)
            : $"{string.Join(", ", names.Take(3))} und {NumberWords.Of(names.Count - 3)} weitere";

    /// <summary>What another month looks like.</summary>
    public static string MonthSentence(IReadOnlyList<AbsenceRow> month, DateOnly shown, DateOnly today)
    {
        var agents = month.Select(r => r.AgentId).Distinct(StringComparer.Ordinal).Count();
        var past = new DateOnly(shown.Year, shown.Month, 1) < new DateOnly(today.Year, today.Month, 1);
        return agents == 0 ? past ? $"Im {MonthName(shown)} hat niemand gefehlt." : $"Für {MonthName(shown)} hat sich noch niemand abgemeldet."
            : past ? $"Im {MonthName(shown)} {NumberWords.Verb(agents, "hat", "haben")} {NumberWords.Count(agents, "ein Agent", "Agenten")} gefehlt."
            : $"Im {MonthName(shown)} {NumberWords.Verb(agents, "fehlt", "fehlen")} bisher {NumberWords.Count(agents, "ein Agent", "Agenten")}.";
    }

    public static string MonthName(DateOnly month) => month.ToString("MMMM yyyy", German);

    /// <summary>A month from the address as "2027-01"; anything else gives this month.</summary>
    public static DateOnly ReadMonth(string? value, DateOnly today)
        => DateOnly.TryParseExact(value, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out var month) ? month : new DateOnly(today.Year, today.Month, 1);

    public static string? KeyOf(DateOnly month, DateOnly today)
        => month.Year == today.Year && month.Month == today.Month ? null : month.ToString("yyyy-MM", CultureInfo.InvariantCulture);

    /// <summary>The gaps of one month: who is away now, who comes next, who is back.</summary>
    public static IReadOnlyList<AbsenceRow> OfMonth(IEnumerable<AbsenceRow> rows, DateOnly month, DateOnly today)
    {
        var first = new DateOnly(month.Year, month.Month, 1);
        var last = first.AddMonths(1).AddDays(-1);
        return rows.Where(r => r.FromDate <= last && r.ToDate >= first)
            .OrderBy(r => Turn(r, today)).ThenBy(r => r.FromDate).ThenBy(r => r.Codename, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    /// <summary>What runs or comes, the next one first; what is over below, the latest first.</summary>
    public static IReadOnlyList<AbsenceRow> Upcoming(IEnumerable<AbsenceRow> rows, DateOnly today)
        => rows.OrderBy(r => r.ToDate < today ? 1 : 0).ThenBy(r => r.ToDate < today ? -r.FromDate.DayNumber : r.FromDate.DayNumber).ToList();

    private static int Turn(AbsenceRow row, DateOnly today) => Now(row, today) ? 0 : row.FromDate > today ? 1 : 2;

    /// <summary>Heading over a run of lines.</summary>
    public static string Heading(AbsenceRow row, DateOnly today) => Turn(row, today) switch
    {
        0 => "Jetzt weg",
        1 => "Kommt noch",
        _ => "Schon zurück",
    };

    /// <summary>The strip of days for a page of lines.</summary>
    public static Scene Strip(IReadOnlyList<AbsenceRow> page, DateOnly month, DateOnly today, int current = -1)
        => MoneyScenes.Gaps(month, page.Select(r => new GapRow(r.Codename, r.FromDate, r.ToDate)).ToList(), today, current);

    /// <summary>One's own state in a sentence.</summary>
    public static string Own(IReadOnlyList<AbsenceRow> rows, DateOnly today)
    {
        var next = Upcoming(rows, today).FirstOrDefault(r => r.ToDate >= today);
        return next is null ? "Du bist nicht abgemeldet. Wer abgemeldet ist, gilt bei Besprechungen als entschuldigt."
            : Now(next, today) ? $"Du bist gerade abgemeldet, {Until(next.ToDate, today)}."
            : $"Du bist {Period(next.FromDate, next.ToDate, today)} abgemeldet.";
    }

    /// <summary>How much the leadership has not seen yet.</summary>
    public static string Open(int open) => open == 0 ? "Alles ist zur Kenntnis genommen."
        : $"{NumberWords.Start(NumberWords.Count(open, "eine Abmeldung", "Abmeldungen"))} hat noch niemand zur Kenntnis genommen.";

    /// <summary>Loud hint when the chosen period lies in the past, the usual typo.</summary>
    public static string? PastWarning(DateTime? from, DateTime? to, DateOnly today)
    {
        if (from is not { } start || DateOnly.FromDateTime(start) >= today)
        {
            return null;
        }
        return to is { } end && DateOnly.FromDateTime(end) < today
            ? "Der ganze Zeitraum liegt in der Vergangenheit. Stimmen Von und Bis?"
            : "Der Zeitraum beginnt in der Vergangenheit. Stimmt das Von?";
    }
}
