using System.Globalization;
using NOOSE_Website.Models.Calendar;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Meetings;

/// <summary>Where a meeting stands right now; no column of its own, it follows from times and status.</summary>
public enum MeetingPhase
{
    Planned,
    /// <summary>Starts within the hour before.</summary>
    Soon,
    Running,
    /// <summary>Over, but nobody has closed the attendance.</summary>
    Unclosed,
    Held,
    Postponed,
    Canceled,
}

/// <summary>Which meetings the list shows; the values are the ones of <c>?zeit=</c>.</summary>
public enum MeetingShow
{
    All,
    Ahead,
    Past,
    /// <summary>The viewer signed off for them.</summary>
    SignedOff,
}

/// <summary>Filter of the meeting list.</summary>
public sealed record MeetingFilter(MeetingShow Show = MeetingShow.All);

/// <summary>Phase, rows, order and words of the meetings; only of what the service returned.</summary>
public static class MeetingRules
{
    public const string Address = "/besprechungen";

    /// <summary>Minutes before the start from which the meeting can be opened.</summary>
    public const int SoonMinutes = 60;

    private const string ByNext = "naechste";
    private const string ByName = "titel";

    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    private static readonly (MeetingShow Show, string Key, string Label)[] Choices =
    [
        (MeetingShow.All, "alle", "Alle"),
        (MeetingShow.Ahead, "kommend", "Kommen noch"),
        (MeetingShow.Past, "vorbei", "Vorbei"),
        (MeetingShow.SignedOff, "abgemeldet", "Ohne dich"),
    ];

    public static IReadOnlyList<ListPreset> Orders { get; } =
        [new(ByNext, "Die nächste zuerst"), new("neu", "Nach Datum, neueste oben"), new(ByName, "Nach Titel")];

    public static IReadOnlyList<FilterPreset<MeetingFilter>> Presets { get; } =
        Choices.Select(c => new FilterPreset<MeetingFilter>(c.Key, c.Label, new MeetingFilter(c.Show))).ToList();

    public static string AddressOf(string id) => $"{Address}/{Uri.EscapeDataString(id)}";

    public static string? KeyOf(MeetingFilter filter) => filter.Show == MeetingShow.All ? null : Choices.First(c => c.Show == filter.Show).Key;

    public static MeetingFilter Read(string? key) => new(Choices.FirstOrDefault(c => c.Key == key).Show);

    /// <param name="closed">The attendance is closed.</param>
    public static MeetingPhase Phase(MeetingStatus status, DateTime start, DateTime? end, bool closed, DateTime nowUtc)
        => status switch
        {
            MeetingStatus.Canceled => MeetingPhase.Canceled,
            MeetingStatus.Postponed => MeetingPhase.Postponed,
            MeetingStatus.Held => MeetingPhase.Held,
            _ when closed => MeetingPhase.Held,
            _ when nowUtc < start.AddMinutes(-SoonMinutes) => MeetingPhase.Planned,
            _ when nowUtc < start => MeetingPhase.Soon,
            // it runs over; from here on the agenda is open to everyone
            _ when nowUtc < MeetingVisibility.PublicFrom(start, end) => MeetingPhase.Running,
            _ => MeetingPhase.Unclosed,
        };

    public static MeetingPhase Phase(MeetingListItem item, DateTime nowUtc)
        => Phase(item.Status, item.Start, item.End, item.AttendanceClosedAt is not null, nowUtc);

    private static bool Ahead(MeetingListItem item, DateTime nowUtc)
        => Phase(item, nowUtc) is MeetingPhase.Planned or MeetingPhase.Soon or MeetingPhase.Running
            || (item.Start > nowUtc && MeetingStatusDisplay.IsObsolete(item.Status));

    public static bool Matches(MeetingListItem item, MeetingFilter filter, string? search, DateTime nowUtc)
        => filter.Show switch
            {
                MeetingShow.Ahead => Ahead(item, nowUtc),
                MeetingShow.Past => !Ahead(item, nowUtc),
                MeetingShow.SignedOff => item.OwnSignedOff,
                _ => true,
            }
            && (string.IsNullOrWhiteSpace(search)
                || new[] { item.Title, item.CaseNumber, item.Location }
                    .Any(v => v?.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase) == true));

    /// <summary>What runs, then what comes next, then what is over with the newest first.</summary>
    public static IReadOnlyList<MeetingListItem> Ordered(IEnumerable<MeetingListItem> items, string order, DateTime nowUtc)
        => (order switch
        {
            ByName => items.OrderBy(i => i.Title, StringComparer.CurrentCultureIgnoreCase).ThenByDescending(i => i.Start),
            "neu" => items.OrderByDescending(i => i.Start),
            _ => items.OrderBy(i => Phase(i, nowUtc) == MeetingPhase.Running ? 0 : Ahead(i, nowUtc) ? 1 : 2)
                .ThenBy(i => Ahead(i, nowUtc) ? i.Start : DateTime.MaxValue)
                .ThenByDescending(i => i.Start),
        }).ToList();

    /// <summary>What runs or comes next, in one sentence.</summary>
    public static string Sentence(IReadOnlyList<MeetingListItem> items, DateTime nowUtc)
    {
        if (items.Count == 0)
        {
            return "Noch keine Besprechung angesetzt.";
        }
        if (items.FirstOrDefault(i => Phase(i, nowUtc) == MeetingPhase.Running) is { } running)
        {
            return $"„{running.Title}“ läuft seit {WhenWords.Clock(MeetingTime.Local(running.Start))}.";
        }
        var next = items.Where(i => Phase(i, nowUtc) is MeetingPhase.Planned or MeetingPhase.Soon).MinBy(i => i.Start);
        return next is null
            ? "Es ist keine weitere Besprechung angesetzt."
            : $"{WhenWords.Start(MeetingTime.Local(next.Start), false, MeetingTime.Local(nowUtc))}: {next.Title}"
                + $"{(next.OwnSignedOff ? ", du bist abgemeldet" : null)}.";
    }

    /// <summary>The state in a word; null where the date says enough.</summary>
    public static (string? Word, bool Urgent) State(MeetingListItem item, DateTime nowUtc) => Phase(item, nowUtc) switch
    {
        MeetingPhase.Running => ("Läuft gerade", true),
        MeetingPhase.Canceled => ("Abgesagt", false),
        MeetingPhase.Postponed => ("Verschoben", false),
        _ when item.OwnSignedOff => ("Abgemeldet", false),
        MeetingPhase.Unclosed => ("Anwesenheit offen", false),
        _ => (null, false),
    };

    public static string Points(int count) => count switch { 0 => "noch keiner", 1 => "einer", _ => WhenWords.Number(count) };

    public static RowView View(MeetingListItem item, string order, DateTime nowUtc)
    {
        var start = MeetingTime.Local(item.Start);
        DateTime? end = item.End is { } e ? MeetingTime.Local(e) : null;
        var (word, urgent) = State(item, nowUtc);
        var preview = new PreviewView(item.Title, null,
        [
            ("Zeit", $"{start.ToString("dddd", German)}, {WhenWords.Span(start, end, false)}"),
            ("Ort", item.Location ?? string.Empty),
            ("Punkte", Points(item.AgendaCount)),
        ], item.CaseNumber);
        return new RowView(item.Id, AddressOf(item.Id), item.Title, WhenWords.Short(start),
            string.IsNullOrWhiteSpace(item.Location) ? WhenWords.Clock(start) : $"{WhenWords.Clock(start)}, {item.Location}",
            null, word, urgent, Group(item, order, start, nowUtc), DutyScenes.Day(start, true), preview)
        {
            Short = string.Empty,
        };
    }

    private static string? Group(MeetingListItem item, string order, DateTime start, DateTime nowUtc) => order switch
    {
        ByName => null,
        "neu" => start.ToString("MMMM yyyy", German),
        _ => Phase(item, nowUtc) == MeetingPhase.Running ? "Läuft gerade"
            : Ahead(item, nowUtc) ? "Kommt noch"
            : start.ToString("MMMM yyyy", German),
    };
}
