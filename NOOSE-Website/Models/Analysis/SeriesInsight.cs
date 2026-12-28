using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Models.Statistics;

namespace NOOSE_Website.Models.Analysis;

/// <summary>Series over a period as a river with one line per series.</summary>
public static class SeriesInsight
{
    /// <summary>Sum of all series per span.</summary>
    public static IReadOnlyList<double> Totals(ChartGrid grid)
        => Enumerable.Range(0, grid.Labels.Count).Select(i => grid.Series.Sum(s => i < s.Values.Count ? s.Values[i] : 0)).ToList();

    public static IReadOnlyList<InsightRow> Rows(ChartGrid grid, PeriodWords period, bool money = false)
        => grid.Series.Select(s => Row(s, period, money)).ToList();

    public static InsightTopic River(string key, string name, ChartGrid grid, PeriodWords period, string nothing, string sentence, bool money = false)
    {
        if (grid.IsEmpty)
        {
            return Insight.Nothing(key, name, nothing);
        }
        var series = grid.Series.Select(s => new SceneSeries(s.Name, s.Values)).ToList();
        return Insight.Whole(key, name, sentence, Rows(grid, period, money),
            current => AnalysisScenes.River(period.Labels, series, current, money ? "\u00a0$" : null)) with
        {
            Wide = money,
            Preview = new PreviewView("Je breiter der Fluss, desto mehr geschah in dieser Zeit.", null, []),
        };
    }

    public static InsightRow Row(ChartSeriesData series, PeriodWords period, bool money = false)
    {
        var sum = series.Values.Sum();
        var peak = PeriodWords.Best(series.Values);
        return new InsightRow(Amount(sum, money), series.Name, peak < 0 ? null : $"meist {period.When(peak)}",
            Preview: new PreviewView(peak < 0 ? $"{NumberWords.Start(period.Within)} nichts." : null, null,
                peak < 0 ? [] : [("Zusammen", Amount(sum, money)), ("Höchstwert", Amount(series.Values[peak], money)), ("Wann", period.Labels[peak])]));
    }

    private static string Amount(double value, bool money) => money ? MoneyText.Of((decimal)value) : NumberWords.Digits(value);
}
