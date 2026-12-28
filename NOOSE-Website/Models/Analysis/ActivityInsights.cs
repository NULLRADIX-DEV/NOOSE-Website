using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Models.Statistics;

namespace NOOSE_Website.Models.Analysis;

/// <summary>The figures of the page "Aktivität"; the parts from the log are null outside the leadership.</summary>
public sealed record ActivityFigures(ChartGrid Capture, ChartGrid Backlog, IReadOnlyList<ChartBucket> CycleTime, IReadOnlyList<ChartRatio> Followups,
    ChartMatrix? WeekHours = null, IReadOnlyList<ChartDay>? Days = null, ChartMatrix? Kinds = null);

/// <summary>When work happens and how fast it moves.</summary>
public static class ActivityInsights
{
    public static readonly IReadOnlyList<string> Weekdays = ["Montag", "Dienstag", "Mittwoch", "Donnerstag", "Freitag", "Samstag", "Sonntag"];

    // two years and the days still ahead
    private const int MonthLimit = 30;

    public static InsightView Build(ActivityFigures figures, PeriodWords period)
    {
        var topics = new List<InsightTopic>();
        if (figures.WeekHours is { } hours)
        {
            topics.Add(Week(hours, period));
        }
        if (figures.Days is { } days)
        {
            topics.Add(Days("tage", "Tage", days, "Bearbeitungen", $"{NumberWords.Start(period.Within)} wurde nichts bearbeitet.",
                day => $"Am {day} war am meisten los."));
        }
        if (figures.Kinds is { } kinds)
        {
            topics.Add(Kinds(kinds, period));
        }
        topics.Add(Capture(figures.Capture, period));
        topics.Add(Backlog(figures.Backlog, period));
        topics.Add(CycleTime(figures.CycleTime, period));
        topics.Add(Followups(figures.Followups));
        return new(figures.WeekHours is null ? "Wie schnell kommen wir voran?" : "Wann wird gearbeitet?", topics);
    }

    private static InsightTopic Week(ChartMatrix hours, PeriodWords period)
    {
        if (hours.IsEmpty)
        {
            return Insight.Nothing("woche", "Woche", $"{NumberWords.Start(period.Within)} wurde nichts bearbeitet.");
        }
        var (day, hour) = Strongest(hours);
        return Towers("woche", "Woche", $"Am meisten los ist {Weekdays[day].ToLower(NumberWords.German)}s gegen {hour} Uhr.", hours, "Bearbeitungen");
    }

    /// <summary>One tower per weekday; the figures of an hour show under the pointer.</summary>
    public static InsightTopic Towers(string key, string name, string sentence, ChartMatrix hours, string unit, bool average = false)
    {
        var rows = hours.Cells.Select((cells, i) =>
        {
            var best = cells.ToList().IndexOf(cells.Max());
            var quiet = cells.Max() == 0;
            return new InsightRow(NumberWords.Digits(average ? cells.Max() : cells.Sum()), Weekdays[i], quiet ? null : $"meist um {best} Uhr",
                Preview: new PreviewView(quiet ? "An diesem Tag nichts." : null, null,
                    quiet ? [] : [(average ? "Höchstens" : unit, NumberWords.Digits(average ? cells.Max() : cells.Sum())), ("Stärkste Stunde", $"{best} Uhr")]));
        }).ToList();
        return Insight.Whole(key, name, sentence, rows, current => AnalysisScenes.Windows(hours.Rows, hours.Cells, current)) with
        {
            Preview = new PreviewView("Jeder Turm ist ein Wochentag, jedes Fenster eine Stunde. Je heller, desto mehr los.", null, []),
        };
    }

    public static (int Row, int Column) Strongest(ChartMatrix matrix)
    {
        var best = (Row: 0, Column: 0);
        for (var r = 0; r < matrix.Cells.Count; r++)
        {
            for (var c = 0; c < matrix.Cells[r].Count; c++)
            {
                if (matrix.Cells[r][c] > matrix.Cells[best.Row][best.Column])
                {
                    best = (r, c);
                }
            }
        }
        return best;
    }

    /// <summary>A sheet per month; the lines are the strongest days.</summary>
    public static InsightTopic Days(string key, string name, IReadOnlyList<ChartDay> days, string unit, string nothing, Func<string, string> sentence)
    {
        var strongest = days.Where(d => d.Count > 0).OrderByDescending(d => d.Count).ThenByDescending(d => d.Day).Take(Insight.PageSize).ToList();
        if (strongest.Count == 0)
        {
            return Insight.Nothing(key, name, nothing);
        }
        var (first, last) = (days.Min(d => d.Day), days.Max(d => d.Day));
        var counts = days.GroupBy(d => d.Day).ToDictionary(g => g.Key, g => g.Sum(d => d.Count));
        var months = Math.Min(MonthLimit, (last.Year - first.Year) * 12 + last.Month - first.Month + 1);
        // empty months keep their sheet
        var sheets = Enumerable.Range(0, months).Select(i =>
        {
            var from = i == 0 ? first : new DateOnly(first.Year, first.Month, 1).AddMonths(i);
            var until = (from.Year, from.Month) == (last.Year, last.Month) ? last.Day : DateTime.DaysInMonth(from.Year, from.Month);
            return new SceneMonth(from.ToString("MMMM", NumberWords.German), ((int)from.DayOfWeek + 6) % 7,
                Enumerable.Range(0, until - from.Day + 1).Select(d => counts.GetValueOrDefault(from.AddDays(d))).ToList(), from.Day);
        }).ToList();
        var places = strongest.Select(s =>
        {
            var month = (s.Day.Year - first.Year) * 12 + s.Day.Month - first.Month;
            return (Month: month, Day: s.Day.Day - (month < sheets.Count ? sheets[month].From : 1));
        }).ToList();
        return Insight.Whole(key, name, sentence(strongest[0].Day.ToString("d. MMMM", NumberWords.German)),
            strongest.Select(s => new InsightRow(NumberWords.Digits(s.Count), s.Day.ToString("d. MMMM yyyy", NumberWords.German), s.Day.ToString("dddd", NumberWords.German),
                Preview: new PreviewView(null, null, [(unit, NumberWords.Digits(s.Count)), ("Tag", s.Day.ToString("dd.MM.yyyy", NumberWords.German))]))).ToList(),
            current => AnalysisScenes.Days(sheets, places, current)) with
        {
            Preview = new PreviewView("Jedes Feld ist ein Tag. Je heller, desto mehr war los.", null, [("Zusammen", NumberWords.Digits(days.Sum(d => d.Count)))]),
        };
    }

    private static InsightTopic Kinds(ChartMatrix matrix, PeriodWords period)
    {
        var grid = new ChartGrid(matrix.Columns,
            matrix.Rows.Select((name, i) => new ChartSeriesData(name, matrix.Cells[i].Select(c => (double)c).ToList())).ToList());
        var idle = grid.Series.Where(s => s.Values.Sum() == 0).Select(s => s.Name).ToList();
        var most = grid.Series.OrderByDescending(s => s.Values.Sum()).FirstOrDefault();
        return SeriesInsight.River("arten", "Aktenarten", grid, period, $"{NumberWords.Start(period.Within)} wurde keine Akte bearbeitet.",
            idle.Count == 0
                ? $"Die meiste Arbeit steckt in: {most?.Name}. Keine Aktenart bleibt liegen."
                : $"Die meiste Arbeit steckt in: {most?.Name}. Liegen {(idle.Count == 1 ? "bleibt" : "bleiben")}: {NumberWords.Join(idle)}.");
    }

    private static InsightTopic Capture(ChartGrid grid, PeriodWords period)
    {
        var (people, measures) = grid.Series.Count < 2 ? (0, 0) : ((int)grid.Series[0].Values.Sum(), (int)grid.Series[1].Values.Sum());
        return SeriesInsight.River("erfassung", "Erfassung", grid, period, $"{NumberWords.Start(period.Within)} kam weder eine Personenakte noch eine Maßnahme dazu.",
            $"{NumberWords.Start(NumberWords.Count(people, "eine neue Personenakte", "neue Personenakten"))} und {NumberWords.Count(measures, "eine Maßnahme", "Maßnahmen")} {period.Within}.");
    }

    private static InsightTopic Backlog(ChartGrid grid, PeriodWords period)
    {
        const string key = "rueckstand";
        if (grid.IsEmpty || grid.Series.Count < 2)
        {
            return Insight.Nothing(key, "Rückstand", $"{NumberWords.Start(period.Within)} wurde kein Vorgang eröffnet oder abgeschlossen.");
        }
        var (opened, closed) = ((int)grid.Series[0].Values.Sum(), (int)grid.Series[1].Values.Sum());
        var more = opened - closed;
        var third = more >= 0 ? "Mehr offen als vorher" : "Weniger offen als vorher";
        (string Name, string Value)[] texts = [("Eröffnet", NumberWords.Digits(opened)), ("Abgeschlossen", NumberWords.Digits(closed)), (third, NumberWords.Digits(Math.Abs(more)))];
        IReadOnlyList<InsightRow> rows =
        [
            SeriesInsight.Row(grid.Series[0], period),
            SeriesInsight.Row(grid.Series[1], period),
            new(NumberWords.Digits(Math.Abs(more)), third, Preview: new PreviewView("Was hereinfließt, wurde eröffnet. Was unten herausläuft, ist erledigt.", null, [])),
        ];
        return Insight.Whole(key, "Rückstand", more switch
        {
            0 => "Es wird genauso viel abgeschlossen, wie dazukommt.",
            > 0 => $"Der Rückstand wächst, {NumberWords.Count(more, "ein Vorgang ist", "Vorgänge sind")} dazugekommen.",
            _ => $"Der Rückstand schrumpft, {NumberWords.Count(-more, "ein Vorgang ist", "Vorgänge sind")} weniger offen.",
        }, rows, current => AnalysisScenes.Basin(opened, closed, [(third, Math.Max(more, 0))], texts, current));
    }

    private static InsightTopic CycleTime(IReadOnlyList<ChartBucket> buckets, PeriodWords period)
    {
        var total = buckets.Sum(b => b.Count);
        if (total == 0)
        {
            return Insight.Nothing("dauer", "Dauer", $"{NumberWords.Start(period.Within)} wurde kein Vorgang abgeschlossen.");
        }
        var quick = buckets.Where(b => b.Until <= 7).Sum(b => b.Count);
        return RecordInsights.Counted("dauer", "Dauer",
            $"{NumberWords.Part(quick, total, "Vorgängen", "einer")} {NumberWords.Verb(quick, "war", "waren")} nach einer Woche fertig.",
            buckets.Select(Span).ToList(), buckets.Select(b => b.Count).ToList());
    }

    private static string Span(ChartBucket bucket)
        => bucket.From == 0 ? "Bis zu einem Tag"
            : double.IsInfinity(bucket.Until) ? $"Über {bucket.From:0} Tage"
            : $"{bucket.From + 1:0} bis {bucket.Until:0} Tage";

    private static InsightTopic Followups(IReadOnlyList<ChartRatio> ratios)
    {
        const string key = "wiedervorlagen";
        if (ratios.Count < 3 || ratios[1].Total == 0)
        {
            return Insight.Nothing(key, "Wiedervorlagen", "In diesem Zeitraum gab es keine Wiedervorlage.");
        }
        var glasses = ratios.Select(r => (r.Label, (double)r.Value, (double)r.Total)).ToList();
        var late = ratios[2].Value;
        return Insight.Whole(key, "Wiedervorlagen",
            $"{NumberWords.Part(late, ratios[2].Total, "Wiedervorlagen")} {NumberWords.Verb(late, "ist", "sind")} offen und überfällig.",
            ratios.Select((r, i) => new InsightRow(NumberWords.Share(r.Value, r.Total), r.Label, $"{NumberWords.Digits(r.Value)} von {NumberWords.Digits(r.Total)}",
                Preview: new PreviewView(i == 0 ? "Gemessen an den erledigten Wiedervorlagen." : "Gemessen an allen Wiedervorlagen.", null, []), Urgent: i == 2 && r.Value > 0)).ToList(),
            current => AnalysisScenes.Glasses(glasses, current));
    }
}
