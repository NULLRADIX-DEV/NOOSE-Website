using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Models.Statistics;

namespace NOOSE_Website.Models.Analysis;

/// <summary>The figures of the page "Netzwerk".</summary>
public sealed record NetworkFigures(ChartMatrix Kinds, ChartGrid Relations, ChartGrid LinkKinds, IReadOnlyList<ChartTile> Factions,
    IReadOnlyList<ChartFlow> Moves);

/// <summary>What hangs together and how records move between the levels.</summary>
public static class NetworkInsights
{
    public static InsightView Build(NetworkFigures figures, PeriodWords period)
        => new("Was hängt zusammen?",
        [
            Ties(figures.Kinds),
            Relations(figures.Relations),
            Growth(figures.LinkKinds, period),
            Sizes(figures.Factions),
            Moves(figures.Moves, period),
        ]);

    private static InsightTopic Ties(ChartMatrix matrix)
    {
        const string key = "akten";
        var ties = new List<(int From, int To, int Count)>();
        for (var a = 0; a < matrix.Rows.Count; a++)
        {
            for (var b = a; b < matrix.Rows.Count; b++)
            {
                if (matrix.Cells[a][b] > 0)
                {
                    ties.Add((a, b, matrix.Cells[a][b]));
                }
            }
        }
        if (ties.Count == 0)
        {
            return Insight.Nothing(key, "Akten", "Noch ist keine Akte mit einer anderen verknüpft.");
        }
        var total = ties.Sum(t => t.Count);
        var top = ties.MaxBy(t => t.Count);
        var rows = matrix.Rows.Select((name, i) =>
        {
            var own = ties.Where(t => t.From == i || t.To == i).OrderByDescending(t => t.Count).ToList();
            var count = own.Sum(t => t.Count);
            string Other((int From, int To, int Count) tie) => matrix.Rows[tie.From == i ? tie.To : tie.From];
            return new InsightRow(NumberWords.Digits(count), name, own.Count == 0 ? "allein" : $"meist mit {Other(own[0])}",
                Preview: new PreviewView(own.Count == 0 ? "Noch ohne Verknüpfung." : $"{string.Join(", ", own.Select(t => $"{Other(t)}: {NumberWords.Digits(t.Count)}"))}.",
                    own.Count == 0 ? null : "Verknüpft mit", []));
        }).ToList();
        return Insight.Whole(key, "Akten",
            $"{NumberWords.Start(NumberWords.Count(total, "eine Verknüpfung hält", "Verknüpfungen halten"))} die Akten zusammen, am häufigsten "
                + (top.From == top.To ? $"{matrix.Rows[top.From]} mit {matrix.Rows[top.To]}." : $"{matrix.Rows[top.From]} und {matrix.Rows[top.To]}."),
            rows, current => AnalysisScenes.Ties(matrix.Rows, ties, current)) with
        {
            Preview = new PreviewView("Je dicker das Band, desto mehr Verknüpfungen laufen zwischen den Aktenarten.", null, []),
        };
    }

    private static InsightTopic Relations(ChartGrid grid)
    {
        List<ScenePart> parts = grid.Series.Count == 0 ? []
            : grid.Labels.Select((name, i) => new ScenePart(name, (int)grid.Series[0].Values[i])).OrderByDescending(p => p.Count).ToList();
        var total = parts.Sum(p => p.Count);
        if (total == 0)
        {
            return Insight.Nothing("beziehungen", "Beziehungen", "Noch ist keine Beziehung zwischen Personen eingetragen.");
        }
        return Insight.Paged("beziehungen", "Beziehungen",
            $"Von {NumberWords.Count(total, "einer Beziehung", "Beziehungen")} zwischen Personen sind die meisten: {parts[0].Name}.",
            parts,
            p => new InsightRow(NumberWords.Digits(p.Count), p.Name, NumberWords.Share(p.Count, total),
                Preview: new PreviewView(p.Count == 0 ? "Kommt noch nicht vor." : "Jeder Strahl ist eine Beziehung.", null, [])),
            (page, current, from) => AnalysisScenes.Stars(page, current, from));
    }

    private static InsightTopic Growth(ChartGrid grid, PeriodWords period)
    {
        int Of(LinkKind kind) => grid.Series.Count <= (int)kind ? 0 : (int)grid.Series[(int)kind].Values.Sum();
        var (conflicts, alliances) = (Of(LinkKind.Conflict), Of(LinkKind.Alliance));
        return SeriesInsight.River("zuwachs", "Zuwachs", grid, period, $"{NumberWords.Start(period.Within)} kam keine Verknüpfung dazu.",
            $"{NumberWords.Start(period.Within)} kamen {NumberWords.Count(conflicts, "ein Konflikt", "Konflikte")} und {NumberWords.Count(alliances, "ein Bündnis", "Bündnisse")} dazu.");
    }

    private static InsightTopic Sizes(IReadOnlyList<ChartTile> tiles)
    {
        var factions = tiles.Where(t => t.Weight > 0).OrderByDescending(t => t.Weight).ThenBy(t => t.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        if (factions.Count == 0)
        {
            return Insight.Nothing("groesse", "Größe", "Zu keiner Fraktion sind Mitglieder bekannt.");
        }
        return Insight.Paged("groesse", "Größe",
            $"{factions[0].Name} ist mit {NumberWords.Count(factions[0].Weight, "einem Mitglied", "Mitgliedern")} die größte Fraktion.",
            factions,
            f => new InsightRow(NumberWords.Digits(f.Weight), f.Name, f.Level == HazardLevel.No ? "keine Gefahr" : $"Gefahr {HazardLevelLogic.Name(f.Level).ToLower(NumberWords.German)}", f.Href,
                new PreviewView("Jeder Strahl steht für Mitglieder, je mehr, desto größer.", null,
                    [("Mitglieder", NumberWords.Digits(f.Weight)), ("Gefahr", HazardLevelLogic.Name(f.Level))]), f.Level == HazardLevel.Critical),
            (page, current, from) => AnalysisScenes.Stars(page.Select(f => new ScenePart(f.Name, f.Weight)).ToList(), current, from));
    }

    private static InsightTopic Moves(IReadOnlyList<ChartFlow> flows, PeriodWords period)
    {
        var levels = ClassificationDisplay.All.Select(ClassificationDisplay.Name).ToList();
        // the target name carries a mark that keeps both sides of the old chart apart
        var moves = flows.Select(f => (From: levels.IndexOf(f.From), To: levels.IndexOf(f.To.TrimEnd('›', ' ')), Count: f.Weight))
            .Where(m => m.From >= 0 && m.To >= 0 && m.Count > 0).ToList();
        if (moves.Count == 0)
        {
            return Insight.Nothing("wechsel", "Wechsel", $"{NumberWords.Start(period.Within)} hat keine Akte die Stufe gewechselt.");
        }
        var up = moves.Where(m => m.To > m.From).Sum(m => m.Count);
        var down = moves.Where(m => m.To < m.From).Sum(m => m.Count);
        return Insight.Whole("wechsel", "Wechsel",
            $"{NumberWords.Start(NumberWords.Count(up, "eine Akte", "Akten"))} {NumberWords.Verb(up == 0 ? 2 : up, "stieg", "stiegen")} eine Stufe höher oder mehr, "
                + $"{NumberWords.Count(down, "eine", "Akten")} {NumberWords.Verb(down == 0 ? 2 : down, "sank", "sanken")}.",
            moves.Select(m => new InsightRow(NumberWords.Digits(m.Count), $"{levels[m.From]} zu {levels[m.To]}", m.To > m.From ? "hochgestuft" : "zurückgestuft",
                Preview: new PreviewView("Jeder Bogen führt von der alten Stufe zur neuen.", null, [("Von", levels[m.From]), ("Zu", levels[m.To]), ("Akten", NumberWords.Digits(m.Count))]))).ToList(),
            current => AnalysisScenes.Moves(levels, moves, current));
    }
}
