using System.Globalization;
using NOOSE_Website.Models.Nr;

namespace NOOSE_Website.Models.Calendar;

/// <summary>How the calendar is laid out.</summary>
public enum CalendarView
{
    Month,
    Week,
    Day,
    List,
}

/// <summary>Views, periods, entries per day and words of the calendar; only of what the service returned.</summary>
public static class CalendarPlan
{
    public const string Address = "/kalender";

    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    private static readonly CalendarSource[] My =
    [
        CalendarSource.Appointment, CalendarSource.Job, CalendarSource.Followup, CalendarSource.Meeting, CalendarSource.Absence,
    ];

    private static readonly CalendarSource[] Authority =
    [
        CalendarSource.Appointment, CalendarSource.Operation, CalendarSource.Observation, CalendarSource.PersonDoc,
        CalendarSource.FactionActivity, CalendarSource.Meeting, CalendarSource.TeamAbsence,
    ];

    /// <summary>The views in the order of the side list, with the values of <c>?ansicht=</c>.</summary>
    public static IReadOnlyList<(CalendarView View, string Key, string Label)> Views { get; } =
    [
        (CalendarView.Month, "monat", "Monat"), (CalendarView.Week, "woche", "Woche"), (CalendarView.Day, "tag", "Tag"),
        (CalendarView.List, "liste", "Liste"),
    ];

    public static CalendarView ReadView(string? key) => Views.FirstOrDefault(v => v.Key == key).View;

    /// <summary>Value for the address; null for the default.</summary>
    public static string? KeyOf(CalendarView view) => view == CalendarView.Month ? null : Views.First(v => v.View == view).Key;

    /// <summary>The kinds a calendar holds, in the order of the side list.</summary>
    public static IReadOnlyList<CalendarSource> Sources(CalendarMode mode) => mode == CalendarMode.My ? My : Authority;

    /// <summary>The hidden kinds of <c>?ohne=</c>; unknown names are left out.</summary>
    public static HashSet<CalendarSource> ReadHidden(string? value)
        => (value ?? string.Empty).Split('.', StringSplitOptions.RemoveEmptyEntries)
            .SelectMany(slug => CalendarDisplay.All.Where(s => Slug(s) == slug))
            .ToHashSet();

    public static string? WriteHidden(IReadOnlySet<CalendarSource> hidden)
        => hidden.Count == 0 ? null : string.Join('.', CalendarDisplay.All.Where(hidden.Contains).Select(Slug));

    private static string Slug(CalendarSource source) => source switch
    {
        CalendarSource.Operation => "operationen",
        CalendarSource.Observation => "observationen",
        CalendarSource.Job => "aufgaben",
        CalendarSource.Followup => "wiedervorlagen",
        CalendarSource.FactionActivity => "aktivitaeten",
        CalendarSource.PersonDoc => "doks",
        CalendarSource.Meeting => "besprechungen",
        CalendarSource.Absence => "abmeldungen",
        CalendarSource.TeamAbsence => "team",
        _ => "termine",
    };

    /// <summary>A day of <c>?tag=</c>, else today.</summary>
    public static DateOnly ReadDay(string? value, DateOnly today)
        => DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
            // the edges of the calendar have no neighbours
            && day.Year is > 1900 and < 2200 ? day : today;

    public static string WriteDay(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>First and last day a view shows around a day.</summary>
    public static (DateOnly From, DateOnly To) Period(CalendarView view, DateOnly day)
    {
        switch (view)
        {
            case CalendarView.Week:
                var monday = day.AddDays(-(((int)day.DayOfWeek + 6) % 7));
                return (monday, monday.AddDays(6));
            case CalendarView.Day:
                return (day, day);
            default:
                var first = new DateOnly(day.Year, day.Month, 1);
                return (first, first.AddMonths(1).AddDays(-1));
        }
    }

    /// <summary>The day the view stands on after paging.</summary>
    public static DateOnly Step(CalendarView view, DateOnly day, int by) => view switch
    {
        CalendarView.Week => day.AddDays(7 * by),
        CalendarView.Day => day.AddDays(by),
        _ => day.AddMonths(by),
    };

    /// <summary>What the page is about: a month, a week or a day.</summary>
    public static string Title(CalendarView view, DateOnly day)
    {
        var (from, to) = Period(view, day);
        return view switch
        {
            CalendarView.Week => from.Month == to.Month
                ? $"{from.Day}. bis {to.Day}. {to.ToString("MMMM", German)}"
                : $"{from.Day}. {from.ToString("MMMM", German)} bis {to.Day}. {to.ToString("MMMM", German)}",
            CalendarView.Day => day.ToString("dddd, d. MMMM", German),
            _ => day.ToString("MMMM yyyy", German),
        };
    }

    /// <summary>The words of a paging button.</summary>
    public static string StepWord(CalendarView view, DateOnly day, int by) => view switch
    {
        CalendarView.Week => by < 0 ? "Vorige Woche" : "Nächste Woche",
        CalendarView.Day => Step(view, day, by).ToString("dddd", German),
        _ => Step(view, day, by).ToString("MMMM", German),
    };

    /// <summary>How much an entry of this kind stands out.</summary>
    public static CalendarTone Tone(CalendarSource source) => source switch
    {
        CalendarSource.Appointment or CalendarSource.Meeting or CalendarSource.Operation => CalendarTone.Strong,
        CalendarSource.Job or CalendarSource.Followup => CalendarTone.Plain,
        _ => CalendarTone.Quiet,
    };

    /// <summary>The kind of one entry in a word.</summary>
    public static string Word(CalendarSource source) => source switch
    {
        CalendarSource.Appointment => "Termin",
        CalendarSource.Operation => "Operation",
        CalendarSource.Observation => "Observation",
        CalendarSource.Job => "Aufgabe",
        CalendarSource.Followup => "Reminder",
        CalendarSource.FactionActivity => "Aktivität einer Fraktion",
        CalendarSource.PersonDoc => "Dok zu einer Person",
        CalendarSource.Meeting => "Besprechung",
        CalendarSource.Absence => "Deine Abmeldung",
        CalendarSource.TeamAbsence => "Abmeldung",
        _ => "Eintrag",
    };

    /// <summary>The title as a line of the calendar; the kind stands in front where the title does not say it.</summary>
    public static string Line(CalendarEntry entry) => entry.Source switch
    {
        CalendarSource.Job => $"Fällig: {entry.Title}",
        CalendarSource.Operation when !entry.Title.StartsWith("Operation", StringComparison.OrdinalIgnoreCase) => $"Operation {entry.Title}",
        CalendarSource.Meeting when !entry.Title.Contains("besprechung", StringComparison.OrdinalIgnoreCase) => $"Besprechung: {entry.Title}",
        CalendarSource.FactionActivity => $"Aktivität: {entry.Title}",
        CalendarSource.Followup => RecordNames.WithoutNumbers(entry.Title).Replace(" · ", ", ", StringComparison.Ordinal),
        _ => entry.Title,
    };

    /// <summary>One line for every day an entry touches within the period.</summary>
    public static List<CalendarItemView> Items(IEnumerable<CalendarEntry> entries, DateOnly from, DateOnly to)
    {
        var items = new List<CalendarItemView>();
        foreach (var entry in entries)
        {
            var first = DateOnly.FromDateTime(entry.StartLocal);
            var last = Last(entry);
            var start = first < from ? from : first;
            var end = last > to ? to : last;
            for (var day = start; day <= end; day = day.AddDays(1))
            {
                var begins = day == first;
                items.Add(new CalendarItemView(entry.Id, day, Line(entry), begins && !Timeless(entry) ? TimeOnly.FromDateTime(entry.StartLocal) : null)
                {
                    Href = entry.Href,
                    Tone = Tone(entry.Source),
                    Over = entry.Obsolete,
                    Word = Word(entry.Source),
                    Span = entry.Source == CalendarSource.Job ? "Bis zu diesem Tag"
                        : begins || entry.WholeDay
                        ? entry is { Source: CalendarSource.Followup, WholeDay: false } ? $"Um {WhenWords.Clock(entry.StartLocal)}"
                        : WhenWords.Span(entry.StartLocal, entry.EndLocal, entry.WholeDay)
                        : $"Seit {WhenWords.Short(entry.StartLocal)}, bis {WhenWords.Short(entry.EndLocal ?? entry.StartLocal)}",
                });
            }
        }
        return items;
    }

    // a due date is a plain day
    private static bool Timeless(CalendarEntry entry) => entry.WholeDay || entry.Source == CalendarSource.Job;

    private static DateOnly Last(CalendarEntry entry)
    {
        if (entry.EndLocal is not { } end || end <= entry.StartLocal)
        {
            return DateOnly.FromDateTime(entry.StartLocal);
        }
        // midnight closes the day before
        return DateOnly.FromDateTime(!entry.WholeDay && end.TimeOfDay == TimeSpan.Zero ? end.AddDays(-1) : end);
    }

    /// <summary>What comes next, or how full the shown period is.</summary>
    /// <param name="current">True while the period holds today.</param>
    public static string Sentence(IReadOnlyList<CalendarEntry> shown, DateTime now, bool current)
    {
        if (!current)
        {
            return shown.Count switch
            {
                0 => "Hier steht nichts im Kalender.",
                1 => "Ein Eintrag.",
                _ => $"{WhenWords.Upper(WhenWords.Number(shown.Count))} Einträge.",
            };
        }
        var next = shown
            .Where(e => !e.Obsolete && Tone(e.Source) != CalendarTone.Quiet
                && (Timeless(e) ? e.StartLocal.Date >= now.Date : e.StartLocal > now))
            .OrderBy(e => e.StartLocal)
            .FirstOrDefault();
        return next is null
            ? shown.Count == 0 ? "Hier steht nichts im Kalender." : "In diesem Zeitraum steht nichts mehr an."
            : $"Als Nächstes {WhenWords.Lower(Timeless(next) ? WhenWords.Day(next.StartLocal, now) : WhenWords.Start(next.StartLocal, false, now))}: {Line(next)}.";
    }
}
