using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Models.Statistics;
using NOOSE_Website.Models.Threat;

namespace NOOSE_Website.Models.Analysis;

/// <summary>The figures of the page "Bedrohungslage".</summary>
public sealed record ThreatFigures(ChartMatrix Bands, ChartGrid Histogram, IReadOnlyList<ThreatMover> Movers, IReadOnlyList<ThreatRaceFrame> Race,
    ChartGrid FactionParts, ChartGrid PeopleParts, IReadOnlyList<(string Name, IReadOnlyList<ChartPoint> Points)> Clouds);

/// <summary>Whether it is getting more dangerous, who moves and what drives the scores.</summary>
public static class ThreatInsights
{
    private const int FactionMax = 55;
    private const int PersonMax = 40;

    private const int HighScore = 50;
    private const int ThinKnowledge = 50;

    private const string Restricted = "Eingestuft";

    public static InsightView Build(ThreatFigures figures, PeriodWords period)
        => new("Wird es gefährlicher?",
        [
            Swell(figures.Bands, period),
            Spread(figures.Histogram),
            Movers(figures.Movers),
            Leaders(figures.Race),
            Drivers(figures.FactionParts, figures.PeopleParts),
            Knowledge(figures.Clouds),
        ]);

    private static InsightTopic Swell(ChartMatrix bands, PeriodWords period)
    {
        const string key = "verlauf";
        var known = Enumerable.Range(0, bands.Columns.Count).Where(i => bands.Cells.Any(c => c[i] > 0)).ToList();
        if (bands.IsEmpty || known.Count == 0)
        {
            return Insight.Nothing(key, "Verlauf", $"{NumberWords.Start(period.Within)} wurde keine Fraktion bewertet.");
        }
        var (first, last) = (known[0], known[^1]);
        int High(int span) => bands.Cells[(int)HazardLevel.High][span] + bands.Cells[(int)HazardLevel.Critical][span];
        var (now, before) = (High(last), High(first));
        var total = bands.Cells.Sum(c => c[last]);
        var trend = first == last ? "" : now > before ? ", mehr als am Anfang" : now < before ? ", weniger als am Anfang" : ", so viele wie am Anfang";
        var rows = Enumerable.Range(0, bands.Rows.Count).Reverse().Select(level =>
        {
            var values = bands.Cells[level];
            var change = values[last] - values[first];
            return new InsightRow(NumberWords.Digits(values[last]), bands.Rows[level], change == 0 ? "unverändert" : $"{NumberWords.Signed(change)} seit {bands.Columns[first]}",
                Preview: new PreviewView(period.Listed(values.Select(v => (double)v).ToList()) is { Length: > 0 } listed ? listed : "In dieser Zeit nie.", null, []),
                Urgent: level == (int)HazardLevel.Critical && values[last] > 0);
        }).ToList();
        return Insight.Whole(key, "Verlauf",
            total == 1 ? $"Die einzige Fraktion steht {(now == 1 ? null : "nicht ")}auf Hoch oder Kritisch."
                : $"{NumberWords.Part(now, total, "Fraktionen")} {NumberWords.Verb(now, "steht", "stehen")} auf Hoch oder Kritisch{trend}.",
            rows, current => AnalysisScenes.Swell(period.Labels, bands.Cells, current)) with
        {
            Preview = new PreviewView("Die Linie ist die mittlere Gefahr aller Fraktionen, die in der Zeit bewertet wurden.", null, []),
        };
    }

    private static InsightTopic Spread(ChartGrid histogram)
    {
        if (histogram.IsEmpty)
        {
            return Insight.Nothing("verteilung", "Verteilung", "Noch ist keine Akte bewertet.");
        }
        var totals = SeriesInsight.Totals(histogram);
        return RecordInsights.Scale("verteilung", "Verteilung",
            $"Die meisten Akten liegen bei {histogram.Labels[PeriodWords.Best(totals)].Replace("–", " bis ", StringComparison.Ordinal)} Punkten.", histogram);
    }

    private static InsightTopic Movers(IReadOnlyList<ThreatMover> movers)
    {
        if (movers.Count == 0)
        {
            return Insight.Nothing("bewegung", "Bewegung", "In den letzten 30 Tagen hat sich kein Wert bewegt.");
        }
        var top = movers[0];
        return Insight.Paged("bewegung", "Bewegung",
            $"{top.Name} {(top.Delta < 0 ? "fiel" : "stieg")} in 30 Tagen um {NumberWords.Count(Math.Abs(top.Delta), "einen Punkt", "Punkte")}, so stark wie sonst niemand.",
            movers,
            m => new InsightRow(NumberWords.Signed(m.Delta), m.Name, m.Classified ? Restricted : Kind(m.EntityType), m.Href,
                new PreviewView($"Von {m.FromScore} auf {m.ToScore} {(m.ToScore == 1 ? "Punkt" : "Punkte")}.", m.Classified ? Restricted : null,
                    [("Art", Kind(m.EntityType)), ("Vor 30 Tagen", $"{m.FromScore}"), ("Heute", $"{m.ToScore}")])),
            (page, current, from) => AnalysisScenes.Comets(page.Select(m => (m.Name, m.FromScore, m.ToScore)).ToList(), current, from));
    }

    private static InsightTopic Leaders(IReadOnlyList<ThreatRaceFrame> race)
    {
        var last = race.LastOrDefault(f => f.Entries.Count > 0);
        if (last is null)
        {
            return Insight.Nothing("spitze", "Spitze", "Noch ist keine Fraktion bewertet.");
        }
        var leaders = last.Entries.Select(e =>
        {
            var past = race.Select(f => (f.Month, Entry: f.Entries.FirstOrDefault(x => x.EntityId == e.EntityId)))
                .Where(x => x.Entry is not null).Select(x => (x.Month, x.Entry!.Score)).ToList();
            return (Entry: e, Past: past);
        }).ToList();
        var traces = leaders.Select(l => DashboardScenes.Trace(l.Past.Select(p => p.Score).ToList(), l.Entry.Score)).ToList();
        var rows = leaders.Select((l, i) =>
        {
            var change = l.Past.Count < 2 ? 0 : l.Past[^1].Score - l.Past[0].Score;
            return new InsightRow($"{l.Entry.Score}", l.Entry.Name, change == 0 ? "unverändert" : $"{NumberWords.Signed(change)} in {l.Past.Count} Monaten",
                $"/fraktionen/{l.Entry.EntityId}",
                new PreviewView(string.Join(", ", l.Past.AsEnumerable().Reverse().Select(p => $"{p.Month.ToString("MMM yy", NumberWords.German)}: {p.Score}")),
                    l.Entry.Classified ? Restricted : null, [("Platz", $"{i + 1}"), ("Stufe", HazardLevelLogic.Name(HazardLevelLogic.From(l.Entry.Score)))]));
        }).ToList();
        return Insight.Whole("spitze", "Spitze", $"{last.Entries[0].Name} führt die Fraktionen mit {NumberWords.Counted(last.Entries[0].Score, "Punkt", "Punkten")} an.",
            rows, current => DashboardScenes.History(traces, current));
    }

    private static InsightTopic Drivers(ChartGrid factions, ChartGrid people)
    {
        var records = Records(factions, "Fraktion", FactionMax).Concat(Records(people, "Person", PersonMax)).ToList();
        if (records.Count == 0)
        {
            return Insight.Nothing("treiber", "Treiber", "Noch ist kein Wert aufgeschlüsselt.");
        }
        var top = records[0].Parts.MaxBy(p => p.Value);
        return new InsightTopic("treiber", "Treiber", $"{records[0].Name} treibt vor allem: {top.Name}.",
            records.Select(r =>
            {
                var strongest = r.Parts.OrderByDescending(p => p.Value).ToList();
                return new InsightRow(NumberWords.Digits(r.Parts.Sum(p => p.Value)), r.Name, r.Kind,
                    Preview: new PreviewView($"{string.Join(", ", strongest.Select(p => $"{p.Name}: {p.Value}"))}.", "Punkte je Teil", []),
                    Scene: AnalysisScenes.Rays(r.Parts, r.Max));
            }).ToList(),
            [AnalysisScenes.Rays(records[0].Parts, records[0].Max)])
        {
            Preview = new PreviewView($"Jeder Strahl ist ein Teil des Werts von {records[0].Name}.", null, []),
        };
    }

    private static IEnumerable<(string Name, string Kind, int Max, IReadOnlyList<(string Name, int Value)> Parts)> Records(ChartGrid grid, string kind, int max)
        => grid.Series.Select(s => (s.Name, kind, max,
            (IReadOnlyList<(string Name, int Value)>)grid.Labels.Select((label, i) => (label, (int)Math.Round(s.Values[i]))).ToList()));

    private static InsightTopic Knowledge(IReadOnlyList<(string Name, IReadOnlyList<ChartPoint> Points)> clouds)
    {
        var points = clouds.SelectMany(c => c.Points.Select(p => (Kind: c.Name == "Fraktionen" ? "Fraktion" : "Person", Point: p)))
            .OrderByDescending(x => x.Point.Y - x.Point.X).ThenBy(x => x.Point.Label, StringComparer.CurrentCultureIgnoreCase).ToList();
        if (points.Count == 0)
        {
            return Insight.Nothing("datenlage", "Datenlage", "Noch ist keine Akte bewertet.");
        }
        var thin = points.Count(p => p.Point.Y >= HighScore && p.Point.X < ThinKnowledge);
        return Insight.Paged("datenlage", "Datenlage",
            thin == 0
                ? "Kein hoher Wert steht auf dünner Datenlage."
                : $"{NumberWords.Start(NumberWords.Count(thin, "ein hoher Wert", "hohe Werte"))} {NumberWords.Verb(thin, "steht", "stehen")} auf dünner Datenlage.",
            points.Select((p, i) => (p.Kind, p.Point, Index: i)).ToList(),
            p => new InsightRow(NumberWords.Digits(p.Point.Y), p.Point.Label, $"{NumberWords.Digits(p.Point.X)}\u00a0% belegt", p.Point.Href,
                new PreviewView(p.Point.Y >= HighScore && p.Point.X < ThinKnowledge ? "Hoch bewertet, aber wenig belegt." : null, null,
                    [("Art", p.Kind), ("Wert", NumberWords.Digits(p.Point.Y)), ("Konfidenz", $"{NumberWords.Digits(p.Point.X)}\u00a0%")])),
            (page, current, from) => AnalysisScenes.Cloud(page.Select(p => p.Index).ToList(), current, from)) with
        {
            Stock = AnalysisScenes.CloudStock(points.Select(p => ((int)p.Point.X, (int)p.Point.Y, p.Point.Label))),
            Preview = new PreviewView("Links wissen wir wenig, rechts viel. Oben links lohnt sich das Nachforschen.", null, []),
        };
    }

    private static string Kind(string entityType) => entityType == nameof(Faction) ? "Fraktion" : "Person";
}
