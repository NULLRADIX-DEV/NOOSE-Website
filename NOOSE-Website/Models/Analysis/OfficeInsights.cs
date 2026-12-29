using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Models.Statistics;
using NOOSE_Website.Services.Usage;

namespace NOOSE_Website.Models.Analysis;

/// <summary>The figures of the page "Dienststelle"; agents carry codenames only.</summary>
public sealed record OfficeFigures(ChartGrid Ranks, ChartGrid Promotions, ChartMatrix Workload, ChartMatrix Missed, IReadOnlyList<ChartDay> Absences,
    ChartGrid Applications);

/// <summary>What the pages about the office and the app itself say.</summary>
public static class OfficeInsights
{
    /// <summary>Below this many measurements the figures still swing.</summary>
    public const int FewSamples = 10;

    private const int TrackPlaceholder = 2;

    public static InsightView Office(OfficeFigures figures, PeriodWords period)
        => new("Wer trägt die Dienststelle?",
        [
            Ranks(figures.Ranks),
            Workload(figures.Workload, period),
            Promotions(figures.Promotions, period),
            Missed(figures.Missed, period),
            ActivityInsights.Days("abmeldungen", "Abmeldungen", figures.Absences, "Abgemeldet", $"{NumberWords.Start(period.Within)} war niemand abgemeldet.",
                day => $"Am {day} fehlten die meisten."),
            Applications(figures.Applications, period),
        ]);

    private static InsightTopic Ranks(ChartGrid grid)
    {
        var parts = Parts(grid);
        var total = parts.Sum(p => p.Count);
        if (total == 0)
        {
            return Insight.Nothing("dienstgrade", "Dienstgrade", "Noch hat niemand einen Dienstgrad.");
        }
        var most = parts.MaxBy(p => p.Count)!;
        return Insight.Whole("dienstgrade", "Dienstgrade",
            $"{NumberWords.Start(NumberWords.Count(total, "ein Agent trägt", "Agenten tragen"))} die Dienststelle, die meisten als {most.Name}.",
            parts.Select(p => new InsightRow(NumberWords.Digits(p.Count), p.Name, NumberWords.Share(p.Count, total),
                Preview: new PreviewView(p.Count == 0 ? "Dieser Dienstgrad ist frei." : null, null, [("Agenten", NumberWords.Digits(p.Count))]))).ToList(),
            current => AnalysisScenes.Heads(parts, false, current));
    }

    private static InsightTopic Workload(ChartMatrix matrix, PeriodWords period)
    {
        var agents = Agents(matrix);
        if (agents.Count == 0 || agents[0].Total == 0)
        {
            return Insight.Nothing("last", "Arbeitslast", $"{NumberWords.Start(period.Within)} wurde nichts bearbeitet.");
        }
        var total = agents.Sum(a => a.Total);
        return Insight.Paged("last", "Arbeitslast",
            $"{agents[0].Name} trägt {NumberWords.Share(agents[0].Total, total)} der Arbeit, mehr als alle anderen.",
            agents,
            a => new InsightRow(NumberWords.Digits(a.Total), a.Name, a.Total == 0 ? "nichts bearbeitet" : NumberWords.Share(a.Total, total),
                Preview: new PreviewView(a.Total == 0 ? $"{NumberWords.Start(period.Within)} nichts bearbeitet." : period.Listed(a.Values), a.Total == 0 ? null : "Bearbeitungen", [])),
            (page, current, from) => page.All(a => a.Total == 0)
                ? AnalysisScenes.Heads(page.Select(a => new ScenePart(a.Name, 0)).ToList(), true, current, from)
                : AnalysisScenes.River(period.Labels, page.Select(a => new SceneSeries(a.Name, a.Values)).ToList(), current, from: from)) with
        {
            Note = "Agenten stehen hier nur mit ihrem Codenamen.",
            Preview = new PreviewView("Jeder Streifen im Fluss ist ein Agent. Je breiter, desto mehr hat er bearbeitet.", null, []),
        };
    }

    private static InsightTopic Promotions(ChartGrid grid, PeriodWords period)
    {
        var (up, down) = grid.Series.Count < 2 ? (0, 0) : ((int)grid.Series[0].Values.Sum(), (int)grid.Series[1].Values.Sum());
        return SeriesInsight.River("befoerderungen", "Beförderungen", grid, period, $"{NumberWords.Start(period.Within)} wurde niemand befördert oder zurückgestuft.",
            $"{NumberWords.Start(NumberWords.Count(up, "eine Beförderung", "Beförderungen"))} und {NumberWords.Count(down, "eine Rückstufung", "Rückstufungen")} {period.Within}.");
    }

    private static InsightTopic Missed(ChartMatrix matrix, PeriodWords period)
    {
        var agents = Agents(matrix).Where(a => a.Total > 0).ToList();
        if (agents.Count == 0)
        {
            return Insight.Nothing("fehlzeiten", "Fehlzeiten", $"{NumberWords.Start(period.Within)} fehlte niemand unentschuldigt.");
        }
        return Insight.Paged("fehlzeiten", "Fehlzeiten",
            $"{NumberWords.Start(NumberWords.Count(agents.Count, "ein Agent hat", "Agenten haben"))} unentschuldigt gefehlt, am öftesten {agents[0].Name}.",
            agents,
            a => new InsightRow(NumberWords.Digits(a.Total), a.Name, a.Total == 1 ? "Besprechung" : "Besprechungen",
                Preview: new PreviewView(period.Listed(a.Values), "Unentschuldigt gefehlt", [])),
            (page, current, from) => AnalysisScenes.Heads(page.Select(a => new ScenePart(a.Name, a.Total)).ToList(), true, current, from)) with
        {
            Note = "Es zählen nur abgeschlossene Besprechungen.",
        };
    }

    private static InsightTopic Applications(ChartGrid grid, PeriodWords period)
    {
        var parts = Parts(grid);
        var total = parts.Sum(p => p.Count);
        return total == 0
            ? Insight.Nothing("bewerbungen", "Bewerbungen", $"{NumberWords.Start(period.Within)} hat sich niemand beworben.")
            : RecordInsights.Counted("bewerbungen", "Bewerbungen",
                $"{NumberWords.Start(NumberWords.Count(total, "eine Bewerbung", "Bewerbungen"))} {period.Within}, die meisten stehen auf „{parts.MaxBy(p => p.Count)!.Name}“.",
                parts.Select(p => p.Name).ToList(), parts.Select(p => p.Count).ToList());
    }

    public static InsightView Usage(UsageStatistics data)
    {
        const string question = "Was wird benutzt?";
        // skip hidden figures
        var used = data.Rows.Where(r => !r.Never && UsageRules.IsShown(r)).OrderByDescending(r => r.Events).ThenBy(r => r.Label, StringComparer.CurrentCultureIgnoreCase).ToList();
        var rare = data.Rows.Where(r => r.Never || !UsageRules.IsShown(r)).OrderBy(r => r.Never ? 0 : 1).ThenBy(r => r.Label, StringComparer.CurrentCultureIgnoreCase).ToList();
        var note = Since(data);
        var all = new InsightList("Was benutzen die Agenten?", "Alle Funktionen ansehen", "Funktion oder Bereich", data.Rows
            .GroupBy(r => r.Group)
            .SelectMany(g => g.OrderByDescending(r => UsageRules.IsShown(r) ? r.Events : 0).ThenBy(r => r.Label, StringComparer.CurrentCultureIgnoreCase))
            .Select(View).ToList());
        var most = used.Count == 0
            ? Insight.Nothing("oft", "Oft benutzt", $"Noch hat keine Funktion an einem Tag {UsageRules.MinShownAgents} Agenten erreicht.")
            : Insight.Paged("oft", "Oft benutzt", $"Am meisten benutzt wird: {used[0].Label}.", used,
                r => new InsightRow(NumberWords.Digits(r.Events), r.Label, $"{NumberWords.Digits(r.AgentDays)} Agenten-Tage",
                    Preview: new PreviewView(null, null, [("Bereich", Area(r)), ("Ereignisse", UsageRules.Events(r)), ("Agenten-Tage", UsageRules.AgentDays(r))])),
                (page, current, from) => AnalysisScenes.Tracks(page.Select(r => new ScenePart(r.Label, (int)Math.Min(int.MaxValue, r.Events))).ToList(), current, from: from));
        var least = rare.Count == 0
            ? Insight.Nothing("kaum", "Kaum benutzt", $"Jede Funktion hatte einen Tag mit {UsageRules.MinShownAgents} oder mehr Agenten.")
            : Insight.Paged("kaum", "Kaum benutzt",
                data.Rows.Count == 1 ? "Die einzige Funktion findet kaum jemand oder niemand."
                    : $"{NumberWords.Part(rare.Count, data.Rows.Count, "Funktionen")} {NumberWords.Verb(rare.Count, "findet", "finden")} kaum jemand oder niemand.", rare,
                r => new InsightRow(r.Never ? "0" : "wenig", r.Label, r.Never ? "nie benutzt" : Area(r),
                    Preview: new PreviewView(r.Never ? "Im Zeitraum nie benutzt." : $"An keinem Tag waren es {UsageRules.MinShownAgents} Agenten, darum steht hier keine Zahl.",
                        null, [("Bereich", Area(r))])),
                (page, current, from) => AnalysisScenes.Tracks(page.Select(r => new ScenePart(r.Label, r.Never ? 0 : TrackPlaceholder)).ToList(), current, true, from));
        return new(question, [most with { Note = note, All = all }, least with { Note = note, All = all }]);

        static RowView View(UsageRow r)
            => new(r.Key, $"{AnalysisPages.Statistics}?tab={AnalysisPages.Usage}&ansicht=alle", r.Label, null,
                UsageRules.IsShown(r) ? $"{UsageRules.AgentDays(r)} Agenten-Tage" : "Zu wenige Agenten für eine Zahl", null,
                r.Never ? "nie" : UsageRules.IsShown(r) ? UsageRules.Events(r) : "wenig", false, Area(r),
                AnalysisScenes.Tracks([new ScenePart(r.Label, r.Never ? 0 : TrackPlaceholder)], 0, true),
                new PreviewView(r.Never ? "Im Zeitraum nie benutzt." : null, null, UsageRules.IsShown(r) ? [("Ereignisse", UsageRules.Events(r)), ("Agenten-Tage", UsageRules.AgentDays(r))] : []));
    }

    private static string Area(UsageRow row) => row.Group.Replace(" · ", ": ", StringComparison.Ordinal);

    private static string Since(UsageStatistics data)
    {
        var note = $"{data.From:dd.MM.yyyy} bis {data.To:dd.MM.yyyy}, {(data.FirstDay is { } first ? $"erfasst seit {first:dd.MM.yyyy}" : "noch nichts erfasst")}.";
        if (data.ClippedByRetention)
        {
            note += " Weiter zurück werden keine Zahlen aufbewahrt.";
        }
        return data.FirstDay is { } start && start > data.From ? $"{note} Davor sagt eine Null nichts." : note;
    }

    public static InsightView LoadTimes(LoadTimeStatistics data)
    {
        const string question = "Wie schnell ist die Seite?";
        var note = $"{data.From:dd.MM.yyyy} bis {data.To:dd.MM.yyyy}, {(data.FirstDay is { } first ? $"gemessen seit {first:dd.MM.yyyy}" : "noch nichts gemessen")}.";
        var rows = data.Rows.OrderBy(r => r.Kind).ThenByDescending(r => r.Figures.Count).ToList();
        var all = new InsightList("Welche Seite lädt wie lange?", "Alle Seiten ansehen", "Seite", rows.Select(View).ToList());
        var topics = Enum.GetValues<LoadTimeKind>().Select(kind => Speed(kind, data) with { Note = note, All = rows.Count == 0 ? null : all }).ToList();
        return new(question, topics);

        static RowView View(LoadTimeRow r)
            => new($"{(int)r.Kind}:{r.Key}", $"{AnalysisPages.Statistics}?tab={AnalysisPages.LoadTimes}&ansicht=alle", PageText.Commas(r.Key), null,
                $"{NumberWords.Count((int)r.Figures.Count, "eine Messung", "Messungen")}{(r.Figures.Count is > 0 and < FewSamples ? ", schwankt noch" : "")}", null,
                Ms(r.Figures.MedianMs) ?? "nicht gemessen", false, LoadTimeRules.Label(r.Kind),
                AnalysisScenes.Runners([(PageText.Commas(r.Key), r.Figures.MedianMs ?? 1, Ms(r.Figures.MedianMs) ?? "")], 0), Preview(r));
    }

    private static InsightTopic Speed(LoadTimeKind kind, LoadTimeStatistics data)
    {
        var (key, name) = kind switch
        {
            LoadTimeKind.Page => ("seiten", "Seiten"),
            LoadTimeKind.Section => ("abschnitte", "Abschnitte"),
            _ => ("neu", "Neu laden"),
        };
        var rows = data.Rows.Where(r => r.Kind == kind && r.Figures.MedianMs is not null).OrderByDescending(r => r.Figures.Count).ThenBy(r => r.Key, StringComparer.Ordinal).ToList();
        if (rows.Count == 0 || !data.Totals.TryGetValue(kind, out var total) || Ms(total.Figures.MedianMs) is not { } middle)
        {
            return Insight.Nothing(key, name, "In diesem Zeitraum wurde nichts gemessen.");
        }
        var compared = total.Compare is { } other && Change(total.Figures.MedianMs, other.MedianMs) is { } change
            ? $" Der andere Build brauchte {Ms(other.MedianMs)}, das ist eine Änderung von {change}." : "";
        return Insight.Paged(key, name, $"{What(kind)} dauert meist {middle}.{compared}", rows,
            r => new InsightRow(Ms(r.Figures.MedianMs)!, PageText.Commas(r.Key),
                r.Compare is { } c && Change(r.Figures.MedianMs, c.MedianMs) is { } moved ? moved : $"{NumberWords.Digits(r.Figures.Count)} Messungen", Preview: Preview(r)),
            (page, current, from) => AnalysisScenes.Runners(page.Select(r => (PageText.Commas(r.Key), r.Figures.MedianMs!.Value, Ms(r.Figures.MedianMs)!)).ToList(), current, from)) with
        {
            Preview = new PreviewView("Wer weiter vorn läuft, ist schneller fertig.", null,
                [.. Fact("90 % unter", Ms(total.Figures.P90Ms)), ("Messungen", NumberWords.Digits(total.Figures.Count))]),
        };
    }

    private static string What(LoadTimeKind kind) => kind switch
    {
        LoadTimeKind.Page => "Ein Seitenwechsel",
        LoadTimeKind.Section => "Ein Wechsel des Abschnitts",
        _ => "Neu laden",
    };

    private static PreviewView Preview(LoadTimeRow row)
    {
        var f = row.Figures;
        if (f.Count == 0)
        {
            return new PreviewView("In diesem Build nicht gemessen.", null, row.Compare is { } only ? [.. Fact("Vergleich", Ms(only.MedianMs))] : []);
        }
        var parts = new List<string>
        {
            NumberWords.Counted(f.Count, "Messung", "Messungen"),
            $"erste Reaktion nach {Ms(f.AvgFirstMs)}",
            $"{f.AvgQueries.ToString("0.#", NumberWords.German)} Abfragen in {Ms(f.AvgDbMs)}",
        };
        if (row.Compare is { } c && Ms(c.MedianMs) is { } before)
        {
            parts.Add($"im anderen Build {before} bei {NumberWords.Counted(c.Count, "Messung", "Messungen")}");
        }
        return new PreviewView($"{string.Join(", ", parts)}.", f.Count < FewSamples ? "Wenige Messungen, schwankt noch" : null,
            [.. Fact("Meist", Ms(f.MedianMs)), .. Fact("90 % unter", Ms(f.P90Ms)), .. Fact("Änderung", Change(f.MedianMs, row.Compare?.MedianMs))]);
    }

    private static IEnumerable<(string Label, string Value)> Fact(string label, string? value) => value is null ? [] : [(label, value)];

    /// <summary>"240 ms" or "1,52 s"; null when nothing was measured.</summary>
    public static string? Ms(int? ms) => ms switch
    {
        null => null,
        < 1000 => $"{ms}\u00a0ms",
        _ => $"{(ms.Value / 1000.0).ToString("0.00", NumberWords.German)}\u00a0s",
    };

    /// <summary>Negative when the chosen build is faster; null without both figures.</summary>
    public static string? Change(int? now, int? before)
        => now is null || before is null or 0 ? null
            : $"{((now.Value - before.Value) * 100.0 / before.Value).ToString("+0;\u22120;0", NumberWords.German)}\u00a0%";

    /// <param name="partner">Reads the released copies, without who made them.</param>
    public static InsightView Reports(IReadOnlyList<SituationReportHead> reports, bool partner = false)
    {
        const string question = "Was stand in den Lageberichten?";
        if (reports.Count == 0)
        {
            return new(question,
                [Insight.Nothing("berichte", "Berichte", "Noch gibt es keinen Lagebericht.") with { Note = "Der erste entsteht von selbst nach Monatsende." }]);
        }
        return new(question,
        [
            Insight.Paged("berichte", "Berichte",
                $"{NumberWords.Start(NumberWords.Count(reports.Count, "ein Lagebericht liegt", "Lageberichte liegen"))} vor, der neueste vom {MonthWords.Moment(reports[0].GeneratedAt)[..10]}.",
                reports,
                r => new InsightRow($"{r.Month:00}/{r.Year}", r.Title, MonthWords.Moment(r.GeneratedAt)[..10], $"/lageberichte/{r.Id}",
                    new PreviewView("Ein eingefrorenes Bild der Lage in diesem Monat.", null,
                        [("Berichtsstand", MonthWords.Moment(r.GeneratedAt)), ("Erzeugt von", partner ? string.Empty : r.GeneratedBy ?? "System")])),
                (page, current, from) => AnalysisScenes.Sheets(page.Select(r => $"{new DateTime(r.Year, r.Month, 1).ToString("MMMM yyyy", NumberWords.German)}").ToList(), current, from)) with
            {
                Note = partner
                    ? "Du liest die Fassung, die für deine Behörde freigegeben ist."
                    : "Ein Bericht zählt offene Akten und FAP. Der des Vormonats entsteht von selbst nach Monatsende.",
            },
        ]);
    }

    private static List<ScenePart> Parts(ChartGrid grid)
        => grid.Series.Count == 0 ? [] : grid.Labels.Select((name, i) => new ScenePart(name, (int)grid.Series[0].Values[i])).ToList();

    private static List<(string Name, int Total, IReadOnlyList<double> Values)> Agents(ChartMatrix matrix)
        => matrix.Rows.Select((name, i) => (Name: name, Total: matrix.Cells[i].Sum(), Values: (IReadOnlyList<double>)matrix.Cells[i].Select(c => (double)c).ToList()))
            .OrderByDescending(a => a.Total).ThenBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
}
