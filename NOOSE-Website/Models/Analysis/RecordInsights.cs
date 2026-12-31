using NOOSE_Website.Models.Dashboard;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Models.Statistics;
using NOOSE_Website.Services.Statistics;

namespace NOOSE_Website.Models.Analysis;

/// <summary>What the pages "Überblick" and "Bestand" say about the records.</summary>
public static class RecordInsights
{
    private const string NoRecords = "Noch steht keine Akte in deinem Bestand.";

    public static InsightView Overview(DashboardMetrics metrics, ThreatHeadline threat, ChartGrid histogram, ChartGrid growth,
        IReadOnlyList<ChartRatio> recency, PeriodWords period)
        => new("Wie steht es um die Akten?",
        [
            Danger(threat, histogram),
            Stock(metrics),
            Growth(growth, period),
            Recency(recency),
        ]);

    public static InsightView Inventory(ChartGrid classification, ChartGrid hazard, IReadOnlyList<DistributionSegment> life, ChartGrid cases,
        ChartGrid outcomes, IReadOnlyList<ChartRatio> recency, PeriodWords period)
        => new("Woraus besteht der Bestand?",
        [
            Classified(classification),
            Hazard(hazard),
            Alive(life),
            Cases(cases),
            Measures(outcomes, period),
            Recency(recency),
        ]);

    /// <summary>How many records are rated high, over the scale of the scores.</summary>
    public static InsightTopic Danger(ThreatHeadline threat, ChartGrid histogram)
    {
        const string key = "gefahr";
        if (threat.ScoredRecords == 0 || histogram.IsEmpty)
        {
            return Insight.Nothing(key, "Gefahr", "Noch ist keine Akte bewertet.");
        }
        var sentence = threat.ScoredRecords == 1
            ? $"Die einzige bewertete Akte liegt {(threat.Elevated == 1 ? "bei 50 Punkten oder mehr" : "unter 50 Punkten")}."
            : $"{NumberWords.Part(threat.Elevated, threat.ScoredRecords, "bewerteten Akten")} "
                + $"{NumberWords.Verb(threat.Elevated, "liegt", "liegen")} bei 50 Punkten oder mehr.";
        return Scale(key, "Gefahr", sentence, histogram) with
        {
            Preview = new PreviewView("Jedes Korn ist ein Teil der bewerteten Akten.", null,
            [
                ("Ab 75 Punkten", NumberWords.Digits(threat.Critical)),
                ("Im Schnitt", NumberWords.Counted((long)Math.Round(threat.AverageScore), "Punkt", "Punkte")),
                ("Konfidenz", $"{NumberWords.Digits(Math.Round(threat.AverageConfidence))}\u00a0%"),
            ]),
        };
    }

    /// <summary>The scores in five steps, highest first.</summary>
    public static InsightTopic Scale(string key, string name, string sentence, ChartGrid histogram)
    {
        var series = histogram.Series.Select(s => new SceneSeries(s.Name, s.Values)).ToList();
        var total = histogram.Series.Sum(s => s.Values.Sum());
        var rows = Enumerable.Range(0, 5).Select(i =>
        {
            var from = 80 - i * 20;
            var parts = histogram.Series.Select(s => (s.Name, Count: s.Values.Skip(from / 10).Take(2).Sum())).ToList();
            var count = parts.Sum(p => p.Count);
            return new InsightRow(NumberWords.Digits(count), $"{from} bis {(from == 80 ? 100 : from + 19)} Punkte", NumberWords.Share(count, total),
                Preview: new PreviewView(null, null, parts.Select(p => (p.Name, NumberWords.Digits(p.Count))).ToList()));
        }).ToList();
        return Insight.Whole(key, name, sentence, rows, current => AnalysisScenes.Mountain(series, current));
    }

    public static InsightTopic Stock(DashboardMetrics metrics)
    {
        (string Name, int Count, string? Href, string? Hint)[] kinds =
        [
            ("Personen", metrics.People, "/personen", null),
            ("Organisationen", metrics.FactionsAndGroups, "/fraktionen", null),
            ("Operationen", metrics.Operations, "/operationen", null),
            ("Offene Vorgänge", metrics.OpenCases, "/vorgaenge", null),
            ("Offene Anträge", metrics.OpenRequests, null, null),
            ("Veraltete Akten", metrics.StaleRecords, null, "Zu lange nicht angefasst, gemessen an der Frist ihrer Aktenart."),
        ];
        var parts = kinds.Select(k => new ScenePart(k.Name, k.Count)).ToList();
        if (parts.All(p => p.Count == 0))
        {
            return Insight.Nothing("akten", "Akten", NoRecords);
        }
        var sentence = $"{NumberWords.Start(NumberWords.Count(metrics.People, "eine Person", "Personen"))}, "
            + $"{NumberWords.Count(metrics.FactionsAndGroups, "eine Organisation", "Organisationen")} und "
            + $"{NumberWords.Count(metrics.Operations, "eine Operation", "Operationen")} stehen in den Akten.";
        return Insight.Whole("akten", "Akten", sentence,
            kinds.Select(k => new InsightRow(NumberWords.Digits(k.Count), k.Name, Href: k.Href,
                Preview: new PreviewView(k.Hint, null, [(k.Name, NumberWords.Digits(k.Count))]))).ToList(),
            current => AnalysisScenes.Heaps(parts, current));
    }

    public static InsightTopic Growth(ChartGrid growth, PeriodWords period)
    {
        var all = SeriesInsight.Totals(growth);
        var total = (int)all.Sum();
        if (growth.IsEmpty)
        {
            return Insight.Nothing("zuwachs", "Zuwachs", $"{NumberWords.Start(period.Within)} kam keine Akte dazu.");
        }
        var series = growth.Series.Select(s => new SceneSeries(s.Name, s.Values)).ToList();
        return Insight.Whole("zuwachs", "Zuwachs",
            $"{NumberWords.Start(period.Within)} {(total == 1 ? "kam" : "kamen")} {NumberWords.Count(total, "eine Akte", "Akten")} dazu, am meisten {period.Peak(all)}.",
            SeriesInsight.Rows(growth, period), current => AnalysisScenes.Rings(period.Labels, series, current)) with
        {
            Preview = new PreviewView("Jeder Ring ist ein Abschnitt, außen liegt der neueste. Je breiter, desto mehr kam dazu.", null, []),
        };
    }

    public static InsightTopic Recency(IReadOnlyList<ChartRatio> recency)
    {
        const string key = "aktualitaet";
        var (fresh, all) = (recency.Sum(r => r.Value), recency.Sum(r => r.Total));
        if (all == 0)
        {
            return Insight.Nothing(key, "Aktualität", NoRecords);
        }
        var old = all - fresh;
        var sentence = all == 1 ? (old == 1 ? "Die einzige Akte wurde zu lange nicht angefasst." : "Die einzige Akte ist aktuell.")
            : $"{NumberWords.Part(old, all, "Akten")} {NumberWords.Verb(old, "wurde", "wurden")} zu lange nicht angefasst.";
        var kinds = recency.Select(r => (r.Label, r.Value, r.Total)).ToList();
        return Insight.Whole(key, "Aktualität", sentence,
            recency.Select(r => new InsightRow(NumberWords.Share(r.Value, r.Total), r.Label, $"{NumberWords.Digits(r.Value)} von {NumberWords.Digits(r.Total)}", r.Href,
                new PreviewView("Was fest steht, ist aktuell. Der Staub darunter ist veraltet.", null,
                    [("Aktuell", NumberWords.Digits(r.Value)), ("Veraltet", NumberWords.Digits(r.Total - r.Value))]))).ToList(),
            current => AnalysisScenes.Dust(kinds, current));
    }

    private static InsightTopic Classified(ChartGrid grid)
    {
        var counts = First(grid);
        var total = counts.Sum();
        if (total == 0)
        {
            return Insight.Nothing("einstufung", "Einstufung", "Noch steht keine Person in den Akten.");
        }
        var top = grid.Labels.Count - 1;
        return Counted("einstufung", "Einstufung",
            total == 1 ? $"Die einzige Person steht {(counts[top] == 1 ? null : "nicht ")}auf „{grid.Labels[top]}“."
                : $"{NumberWords.Part(counts[top], total, "Personen")} {NumberWords.Verb(counts[top], "steht", "stehen")} auf „{grid.Labels[top]}“.",
            grid.Labels, counts, i => $"/personen?einstufung={ClassificationDisplay.All[i]}");
    }

    private static InsightTopic Hazard(ChartGrid grid)
    {
        if (grid.IsEmpty || grid.Series.Count < 2)
        {
            return Insight.Nothing("gefaehrdung", "Gefährdung", "Noch gibt es weder Personen noch Fraktionen.");
        }
        // critical first
        var levels = Enumerable.Range(0, grid.Labels.Count).Reverse()
            .Select(i => new ScenePart(grid.Labels[i], (int)grid.Series[0].Values[i], (int)grid.Series[1].Values[i])).ToList();
        var total = levels.Sum(l => l.Total);
        var high = levels.Take(2).Sum(l => l.Total);
        return Insight.Whole("gefaehrdung", "Gefährdung",
            total == 1 ? $"Die einzige Akte ist {(high == 1 ? null : "nicht ")}hoch oder kritisch bewertet."
                : $"{NumberWords.Part(high, total, "Akten")} {NumberWords.Verb(high, "ist", "sind")} hoch oder kritisch bewertet.",
            levels.Select(l => new InsightRow(NumberWords.Digits(l.Total), l.Name, NumberWords.Share(l.Total, total),
                Preview: new PreviewView("Personen liegen unten, Fraktionen leuchten oben drauf.", null,
                    [(grid.Series[0].Name, NumberWords.Digits(l.Count)), (grid.Series[1].Name, NumberWords.Digits(l.Second ?? 0))]))).ToList(),
            current => AnalysisScenes.Heaps(levels, current));
    }

    private static InsightTopic Alive(IReadOnlyList<DistributionSegment> segments)
    {
        var total = segments.Sum(s => s.Count);
        if (total == 0)
        {
            return Insight.Nothing("leben", "Lebensstatus", "Noch steht keine Person in den Akten.");
        }
        var parts = segments.Skip(1).Select(s => $"{NumberWords.Digits(s.Count)} {s.Designation.ToLower(NumberWords.German)}").ToList();
        return Counted("leben", "Lebensstatus",
            $"Von {NumberWords.Counted(total, "Person", "Personen")} {(segments[0].Count == 1 ? "ist" : "sind")} {NumberWords.Digits(segments[0].Count)} {segments[0].Designation.ToLower(NumberWords.German)}, {NumberWords.Join(parts)}.",
            segments.Select(s => s.Designation).ToList(), segments.Select(s => s.Count).ToList());
    }

    private static InsightTopic Cases(ChartGrid grid)
    {
        var counts = First(grid);
        var total = counts.Sum();
        if (total == 0)
        {
            return Insight.Nothing("vorgaenge", "Vorgänge", "Noch gibt es keinen Vorgang.");
        }
        var open = CaseStatusDisplay.All.Select((status, i) => CaseStatusDisplay.IsOpen(status) ? counts[i] : 0).Sum();
        return Counted("vorgaenge", "Vorgänge",
            total == 1 ? $"Der einzige Vorgang ist {(open == 1 ? "noch nicht " : null)}abgeschlossen."
                : $"{NumberWords.Part(open, total, "Vorgängen", "einer")} {NumberWords.Verb(open, "ist", "sind")} noch nicht abgeschlossen.",
            grid.Labels, counts, i => $"/vorgaenge?status={CaseStatusDisplay.All[i]}");
    }

    private static InsightTopic Measures(ChartGrid outcomes, PeriodWords period)
    {
        var all = SeriesInsight.Totals(outcomes);
        var total = (int)all.Sum();
        return SeriesInsight.River("massnahmen", "Maßnahmen", outcomes, period, $"{NumberWords.Start(period.Within)} wurde keine Maßnahme erfasst.",
            $"{NumberWords.Start(period.Within)} {(total == 1 ? "wurde" : "wurden")} {NumberWords.Count(total, "eine Maßnahme", "Maßnahmen")} erfasst, am meisten {period.Peak(all)}.");
    }

    /// <summary>One heap per name, in the order given.</summary>
    public static InsightTopic Counted(string key, string name, string sentence, IReadOnlyList<string> names, IReadOnlyList<int> counts,
        Func<int, string>? href = null)
    {
        var total = counts.Sum();
        var parts = names.Select((n, i) => (Part: new ScenePart(n, counts[i]), Index: i)).ToList();
        return Insight.Paged(key, name, sentence, parts,
            p => new InsightRow(NumberWords.Digits(p.Part.Count), p.Part.Name, NumberWords.Share(p.Part.Count, total), href?.Invoke(p.Index),
                new PreviewView(null, null, [(p.Part.Name, NumberWords.Digits(p.Part.Count)), ("Anteil", NumberWords.Share(p.Part.Count, total))])),
            (page, current, from) => AnalysisScenes.Heaps(page.Select(p => p.Part).ToList(), current, from));
    }

    private static List<int> First(ChartGrid grid) => grid.Series.Count == 0 ? [] : grid.Series[0].Values.Select(v => (int)v).ToList();
}
