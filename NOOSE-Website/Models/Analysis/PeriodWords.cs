using NOOSE_Website.Models.Statistics;

namespace NOOSE_Website.Models.Analysis;

/// <summary>A period and its spans in words.</summary>
public sealed record PeriodWords(StatisticsScope Scope, DateTime NowUtc)
{
    private readonly List<DateTime> _starts = StatisticsBuckets.Starts(Scope, NowUtc);

    /// <summary>"in den letzten zwölf Monaten".</summary>
    public string Within => Scope.Range switch
    {
        StatisticsRange.Days30 => "in den letzten 30 Tagen",
        StatisticsRange.Days90 => "in den letzten 90 Tagen",
        StatisticsRange.Months24 => "in den letzten 24 Monaten",
        _ => "in den letzten zwölf Monaten",
    };

    /// <summary>Axis labels of the spans.</summary>
    public IReadOnlyList<string> Labels => _starts.Select(s => StatisticsBuckets.Label(s, Scope)).ToList();

    /// <summary>"im Oktober", with the year outside this one; "in der Woche ab 3. Oktober"; "am 3. Oktober".</summary>
    public string When(int span)
    {
        if (span < 0 || span >= _starts.Count)
        {
            return Within;
        }
        var start = _starts[span];
        return Scope.Granularity switch
        {
            StatisticsGranularity.Day => $"am {start.ToString("d. MMMM", NumberWords.German)}",
            StatisticsGranularity.Week => $"in der Woche ab {start.ToString("d. MMMM", NumberWords.German)}",
            _ => $"im {start.ToString(start.Year == NowUtc.Year ? "MMMM" : "MMMM yyyy", NumberWords.German)}",
        };
    }

    /// <summary>When a series was highest; null when it never moved.</summary>
    public string? Peak(IReadOnlyList<double> values) => Best(values) is var best && best >= 0 ? When(best) : null;

    /// <summary>Every span with a figure, newest first: "Okt 26: 4, Sep 26: 2".</summary>
    public string Listed(IReadOnlyList<double> values)
    {
        var labels = Labels;
        return string.Join(", ", values.Select((v, i) => (Value: v, Label: i < labels.Count ? labels[i] : string.Empty))
            .Reverse().Where(x => x.Value > 0).Select(x => $"{x.Label}: {NumberWords.Digits(x.Value)}"));
    }

    /// <summary>Place of the highest figure, -1 without any.</summary>
    public static int Best(IReadOnlyList<double> values)
    {
        var best = -1;
        for (var i = 0; i < values.Count; i++)
        {
            if (values[i] > 0 && (best < 0 || values[i] > values[best]))
            {
                best = i;
            }
        }
        return best;
    }
}
