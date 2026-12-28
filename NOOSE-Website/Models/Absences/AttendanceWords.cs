using NOOSE_Website.Models.Analysis;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Models.Statistics;

namespace NOOSE_Website.Models.Absences;

/// <summary>Who misses meetings and how absences spread, from the report of the leadership.</summary>
public static class AttendanceWords
{
    public const string Conspicuous = "auffaellig";
    public const string Agents = "agenten";
    public const string Meetings = "besprechungen";
    public const string Reasons = "gruende";
    public const string Course = "verlauf";

    public static InsightView View(AttendanceReport report)
    {
        var closed = $"die letzten {NumberWords.Of(report.WindowSize)} abgeschlossenen Besprechungen";
        return new("Wer fehlt unentschuldigt?",
        [
            Flagged(report, closed),
            Everyone(report, closed),
            Spread(report),
            Kinds(report),
            Months(report),
        ]);
    }

    private static InsightTopic Flagged(AttendanceReport report, string closed)
    {
        var note = $"Gezählt werden {closed}. Auffällig ist, wer {Times(report.YellowThreshold)} unentschuldigt fehlt, stark auffällig, wer {Times(report.RedThreshold)} fehlt. "
            + "Wer bei weniger Besprechungen gezählt wurde, wird nie markiert.";
        return report.Anomalies.Count == 0
            ? Insight.Nothing(Conspicuous, "Auffällig", report.MeetingsEvaluated == 0 ? "Noch ist keine Besprechung abgeschlossen." : "Niemand fehlt so oft, dass es auffällt.") with { Note = note }
            : Rows(Conspicuous, "Auffällig", $"{NumberWords.Start(NumberWords.Count(report.Anomalies.Count, "ein Agent", "Agenten"))} {NumberWords.Verb(report.Anomalies.Count, "fehlt", "fehlen")} auffällig oft.",
                report.Anomalies) with { Note = note };
    }

    private static string Times(int n)
    {
        var word = NumberWords.Of(n);
        return n == 1 ? "einmal" : char.IsDigit(word[0]) ? $"{word}-mal" : $"{word}mal";
    }

    private static InsightTopic Everyone(AttendanceReport report, string closed)
        => report.AllAgents.Count == 0 ? Insight.Nothing(Agents, "Alle Agenten", "Noch ist kein Agent freigegeben.")
            : Rows(Agents, "Alle Agenten", $"So oft fehlte jeder unentschuldigt, gezählt über {closed}.",
                report.AllAgents.OrderByDescending(a => a.Missing).ThenBy(a => a.Codename, StringComparer.CurrentCultureIgnoreCase).ToList());

    private static InsightTopic Rows(string key, string name, string sentence, IReadOnlyList<AttendanceAgentRow> agents)
        => Insight.Paged(key, name, sentence, agents, Line,
            (page, current, from) => AnalysisScenes.Heads(page.Select(a => new ScenePart(a.Codename, a.Missing)).ToList(), false, current, from));

    private static InsightRow Line(AttendanceAgentRow row)
        => new(NumberWords.Digits(row.Missing), row.Codename, AttendanceAnomalyLevelDisplay.Name(row.Level), row.Href,
            new PreviewView(row.Evaluated == 0 ? "Noch bei keiner Besprechung gezählt." : $"Bei {NumberWords.Digits(row.Evaluated)} Besprechungen gezählt.", null,
                [("Anwesend", NumberWords.Digits(row.Present)), ("Abgemeldet", NumberWords.Digits(row.Excused)), ("Unentschuldigt", NumberWords.Digits(row.Missing))]),
            row.Level is AttendanceAnomalyLevel.Red);

    private static InsightTopic Spread(AttendanceReport report)
    {
        var total = report.AttendanceDistribution.Sum(s => s.Count);
        return total == 0 ? Insight.Nothing(Meetings, "Besprechungen", "Noch ist keine Besprechung abgeschlossen.")
            : RecordInsights.Counted(Meetings, "Besprechungen",
                $"{NumberWords.Start(NumberWords.Count(report.MeetingsEvaluated, "eine Besprechung", "Besprechungen"))} {NumberWords.Verb(report.MeetingsEvaluated, "zählt", "zählen")} mit, so verteilen sich die Plätze.",
                report.AttendanceDistribution.Select(s => s.Designation).ToList(), report.AttendanceDistribution.Select(s => s.Count).ToList());
    }

    private static InsightTopic Kinds(AttendanceReport report)
    {
        var top = report.AbsencesByCategory.MaxBy(s => s.Count);
        return top is not { Count: > 0 } ? Insight.Nothing(Reasons, "Gründe", "Noch hat sich niemand abgemeldet.")
            : RecordInsights.Counted(Reasons, "Gründe", $"Am häufigsten abgemeldet wird wegen: {top.Designation}.",
                report.AbsencesByCategory.Select(s => s.Designation).ToList(), report.AbsencesByCategory.Select(s => s.Count).ToList());
    }

    private static InsightTopic Months(AttendanceReport report)
    {
        (string Name, IReadOnlyList<int> Values)[] series = [("Abmeldungen", report.AbsenceCountsPerMonth), ("Unentschuldigt", report.MissingCountsPerMonth)];
        var labels = report.TimeSeries.Select(m => m.Label).ToList();
        if (labels.Count == 0 || series.All(s => s.Values.All(v => v == 0)))
        {
            return Insight.Nothing(Course, "Verlauf", "In den letzten zwölf Monaten hat niemand gefehlt.");
        }
        var rivers = series.Select(s => new SceneSeries(s.Name, s.Values.Select(v => (double)v).ToList())).ToList();
        return Insight.Whole(Course, "Verlauf", "So viele fehlten in den letzten zwölf Monaten.",
            series.Select(s =>
            {
                var peak = PeriodWords.Best(s.Values.Select(v => (double)v).ToList());
                return new InsightRow(NumberWords.Digits(s.Values.Sum()), s.Name, peak < 0 ? null : $"am meisten {labels[peak]}",
                    Preview: new PreviewView(null, null, peak < 0 ? [] : [("Zusammen", NumberWords.Digits(s.Values.Sum())), ("Höchstwert", NumberWords.Digits(s.Values[peak])), ("Wann", labels[peak])]));
            }).ToList(),
            current => AnalysisScenes.River(labels, rivers, current));
    }
}
