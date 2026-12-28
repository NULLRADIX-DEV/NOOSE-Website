using NOOSE_Website.Models.Analysis;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Personnel;

/// <summary>One figure with what the team does.</summary>
public sealed record SupervisionLine(string Figure, string Name, string? Team, bool Urgent = false, Scene? Scene = null);

/// <summary>One look at the sheet with a handful of figures.</summary>
public sealed record SupervisionLook(string Key, string Name, string Note, IReadOnlyList<SupervisionLine> Rows, Scene Scene);

/// <summary>The supervision sheet as looks; counter-intelligence only where the service sent it.</summary>
public static class SupervisionWords
{
    public const string CounterIntel = "gegenaufklaerung";

    private const int TypeLimit = 4;

    /// <summary>What was last heard, in one sentence.</summary>
    public static string Sentence(SupervisionSheet sheet)
    {
        var last = $"Zuletzt {InactivityDisplay.Trace(sheet.Activity.Kind)} am {StaffRows.Date(MeetingTime.Day(sheet.Activity.LastTraceAt).ToDateTime(TimeOnly.MinValue))}";
        return sheet.Activity.AbsentDays > 0
            ? $"{last}, {NumberWords.Of(sheet.Activity.AbsentDays)} der Tage seitdem abgemeldet."
            : $"{last}.";
    }

    public static IReadOnlyList<SupervisionLook> Looks(SupervisionSheet sheet)
    {
        List<SupervisionLook> looks =
        [
            Look("aktivitaet", "Aktivität", "Daneben steht die Mitte aller aktiven Agenten.",
            [
                new(NumberWords.Digits(sheet.Activity.SilentDays), "Tage ohne Lebenszeichen", null),
                new(SupervisionDisplay.PerWeek(sheet.Writes.Value, sheet.Days), "Einträge in der Woche", Empty(SupervisionDisplay.TeamPerWeek(sheet.Writes.Team, sheet.Days))),
                Line("Einträge insgesamt", sheet.Writes),
                Line("Punkte wie in der Bestenliste", sheet.Points),
            ]),
            Look("wiedervorlagen", "Wiedervorlagen", "Verantwortlich, im Zeitraum fällig.",
            [
                Line("Pünktlich erledigt", sheet.FollowupsOnTime), Line("Verspätet erledigt", sheet.FollowupsLate),
                Line("Offen und überfällig", sheet.FollowupsOverdue, sheet.FollowupsOverdue.Value > 0),
            ]),
            Look("besprechungen", "Besprechungen", "Nur mit abgeschlossener Anwesenheit.",
            [
                Line("Anwesend", sheet.MeetingsPresent), Line("Abgemeldet", sheet.MeetingsSignedOff), Line("Gefehlt", sheet.MeetingsMissing),
                Line("Abmeldetage", sheet.AbsenceDays),
            ]),
            Look("akte", "Akte", "Abzeichen zählen insgesamt, nicht nur im Zeitraum.",
            [
                Line("Belobigungen", sheet.Commendations), Line("Negative Vermerke", sheet.Disciplinary, sheet.Disciplinary.Value > 0),
                Line("Abzeichen", sheet.Badges),
            ]),
        ];
        if (sheet.CounterIntel is { } intel)
        {
            List<SupervisionLine> rows =
            [
                Line("Zugriffe", intel.Accesses),
                new(NumberWords.Digits(intel.DistinctRecords), "Verschiedene Akten", null),
                new(NumberWords.Digits(intel.OffHours), "Zugriffe zwischen 22 und 6 Uhr", null),
                .. intel.ByType.Take(TypeLimit).Select(t => new SupervisionLine(NumberWords.Digits(t.Count), $"davon {AuditEntityDisplay.Label(t.EntityType)}", null)),
                .. intel.Flags.Select(f => new SupervisionLine("Treffer", $"{f.Rule}: {f.Detail}", null, true)),
            ];
            looks.Add(Look(CounterIntel, "Gegenaufklärung", intel.Flags.Count == 0
                ? "Nur für die Führung. Keine aktive Regel schlägt an." : "Nur für die Führung, nicht für die Aufsicht.", rows));
        }
        return looks;
    }

    // each line lights its own pair of columns
    private static SupervisionLook Look(string key, string name, string note, IReadOnlyList<SupervisionLine> rows)
    {
        var pairs = rows.Select(r => (Number(r.Figure), Number(r.Team))).ToList();
        return new SupervisionLook(key, name, note, rows.Select((r, i) => r with { Scene = StaffScenes.Pairs(pairs, i) }).ToList(), StaffScenes.Pairs(pairs, -1));
    }

    private static SupervisionLine Line(string name, SupervisionFigure figure, bool urgent = false)
        => new(NumberWords.Digits(figure.Value), name, Empty(SupervisionDisplay.Team(figure.Team)), urgent);

    private static string? Empty(string text) => text.Length == 0 ? null : text;

    // a figure as written back to a number for the drawing
    private static double? Number(string? words)
        => double.TryParse(words?.Split(' ')[^1], System.Globalization.NumberStyles.Number, NumberWords.German, out var value) ? value : null;
}
