using NOOSE_Website.Models.Dashboard;
using NOOSE_Website.Models.Kasse;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Models.Statistics;

namespace NOOSE_Website.Models.Analysis;

/// <summary>What the pages "Kasse", "Finanzierungen" and "Verpflegung" say.</summary>
public static class MoneyInsights
{
    private const string Treasury = "/kasse";
    private const string Financing = "/finanzierungen";
    private const string Food = "/verpflegung";

    public static InsightView Cash(KasseStatistics data, PeriodWords period)
    {
        var way = ("Zur Kasse", Treasury);
        var nothing = $"{NumberWords.Start(period.Within)} wurde nichts gebucht.";
        return new("Kommt mehr rein, als rausgeht?",
        [
            Balance(data, period) with { Way = way },
            SeriesInsight.River("verlauf", "Verlauf", data.MovementsOverTime, period, nothing,
                $"Am meisten Geld floss {period.Peak(SeriesInsight.Totals(data.MovementsOverTime))}.", money: true) with { Way = way },
            Segments("zwecke", "Zwecke", data.TopReasons, "Buchungen", nothing, top => $"Am häufigsten gebucht wird: {top}.") with { Way = way },
        ]);
    }

    private static InsightTopic Balance(KasseStatistics data, PeriodWords period)
    {
        var (into, outOf) = (data.TotalDeposits, data.TotalWithdrawals);
        if (into == 0 && outOf == 0 && data.SchwarzgeldBalance == 0 && data.GruengeldBalance == 0)
        {
            return Insight.Nothing("kasse", "Kasse", "Beide Kassen sind leer, und es wurde nichts gebucht.");
        }
        (string Name, string Value)[] texts =
        [
            ("Einzahlungen", MoneyText.Of(into)), ("Auszahlungen", MoneyText.Of(outOf)),
            ("Schwarzgeld", MoneyText.Of(data.SchwarzgeldBalance)), ("Grüngeld", MoneyText.Of(data.GruengeldBalance)),
        ];
        string?[] ends = [period.Within, period.Within, "gerade in der Kasse", "gerade in der Kasse"];
        var difference = into - outOf;
        return Insight.Whole("kasse", "Kasse",
            into == 0 && outOf == 0 ? $"{NumberWords.Start(period.Within)} wurde nichts gebucht."
                : difference == 0 ? $"{NumberWords.Start(period.Within)} kam genauso viel rein, wie rausging."
                : difference > 0 ? $"{NumberWords.Start(period.Within)} kamen {MoneyText.Of(difference)} mehr rein, als rausgingen."
                : $"{NumberWords.Start(period.Within)} gingen {MoneyText.Of(-difference)} mehr raus, als reinkamen.",
            texts.Select((t, i) => new InsightRow(t.Value, t.Name, ends[i], i < 2 ? null : Treasury,
                new PreviewView(i < 2 ? null : "Der Stand von heute, unabhängig vom Zeitraum.", null, []))).ToList(),
            current => AnalysisScenes.Basin((double)into, (double)outOf,
                [("Schwarzgeld", (double)data.SchwarzgeldBalance), ("Grüngeld", (double)data.GruengeldBalance)], texts, current)) with
        {
            Wide = true,
            Note = data.Outlook is { Fate: not CashFate.Empty } outlook ? $"Beide Kassen zusammen: {CashWords.Lasts(outlook)}" : null,
            Preview = new PreviewView("Oben fließt herein, was eingezahlt wurde. Unten läuft heraus, was ausgezahlt wurde.", null, []),
        };
    }

    public static InsightView Grants(FinancingStatistics data, PeriodWords period)
    {
        var way = ("Alle Finanzierungen", Financing);
        var nothing = $"{NumberWords.Start(period.Within)} wurde keine Finanzierung beantragt.";
        return new("Wohin geht das Geld?",
        [
            Granted(data, period) with { Way = way },
            Requests(data, nothing) with { Way = ("Alle Anträge", $"{Financing}?tab=alle") },
            SeriesInsight.River("verlauf", "Verlauf", data.VolumeOverTime, period, $"{NumberWords.Start(period.Within)} wurde nichts genehmigt.",
                $"Am meisten Geld bewegte sich {period.Peak(SeriesInsight.Totals(data.VolumeOverTime))}.", money: true) with { Way = way },
            Used("budget", "Budget", data.UtilisationByRank, "Für keinen Dienstgrad ist ein Budget hinterlegt.", "in diesem Monat", money: true) with { Way = way },
            Segments("positionen", "Positionen", data.TopItems, "Anträge", nothing, top => $"Am häufigsten beantragt wird: {top}.") with { Way = way },
        ]);
    }

    private static InsightTopic Granted(FinancingStatistics data, PeriodWords period)
    {
        var open = data.ApprovedSubsidy - data.PaidSubsidy;
        if (data.ApprovedSubsidy == 0 && data.PaidSubsidy == 0)
        {
            return Insight.Nothing("zuschuss", "Zuschüsse", $"{NumberWords.Start(period.Within)} wurde kein Zuschuss genehmigt.");
        }
        (string Name, string Value)[] texts =
        [
            ("Genehmigt", MoneyText.Of(data.ApprovedSubsidy)), ("Ausgezahlt", MoneyText.Of(data.PaidSubsidy)), ("Noch nicht ausgezahlt", MoneyText.Of(open)),
        ];
        return Insight.Whole("zuschuss", "Zuschüsse",
            $"{MoneyText.Of(data.ApprovedSubsidy)} sind genehmigt, {(open == 0 ? "alles davon" : MoneyText.Of(data.PaidSubsidy))} {(open == 0 ? "ist" : "sind")} schon ausgezahlt.",
            texts.Select((t, i) => new InsightRow(t.Value, t.Name, null, i switch { 0 => Financing, 1 => Treasury, _ => null })).ToList(),
            current => AnalysisScenes.Basin((double)data.ApprovedSubsidy, (double)data.PaidSubsidy, [("Noch nicht ausgezahlt", (double)open)], texts, current)) with
        {
            Wide = true,
            Preview = new PreviewView($"Gezählt werden Anträge, die {period.Within} gestellt wurden.", null, []),
        };
    }

    private static InsightTopic Requests(FinancingStatistics data, string nothing)
    {
        if (data.RequestCount == 0)
        {
            return Insight.Nothing("antraege", "Anträge", nothing);
        }
        var decided = data.RequestCount - data.OpenCount;
        return RecordInsights.Counted("antraege", "Anträge",
            data.OpenCount == 0 ? $"Kein Antrag ist offen. {Rejected(data.RejectedCount, decided)}"
                : data.RequestCount == 1 ? $"Der einzige Antrag wartet noch. {Rejected(data.RejectedCount, decided)}"
                : $"{NumberWords.Part(data.OpenCount, data.RequestCount, "Anträgen", "einer")} {NumberWords.Verb(data.OpenCount, "wartet", "warten")} noch. {Rejected(data.RejectedCount, decided)}",
            ["Offen", "Abgelehnt", "Nicht abgelehnt"], [data.OpenCount, data.RejectedCount, decided - data.RejectedCount]);
    }

    public static InsightView Meals(FoodStatistics data, PeriodWords period)
    {
        var way = ("Zur Verpflegung", Food);
        var nothing = $"{NumberWords.Start(period.Within)} wurde keine Verpflegung angefordert.";
        var issued = data.IssuedFood + data.IssuedDrink;
        return new("Wer wird satt?",
        [
            (issued == 0
                ? Insight.Nothing("ausgabe", "Ausgabe", $"{NumberWords.Start(period.Within)} wurde nichts ausgegeben.")
                : RecordInsights.Counted("ausgabe", "Ausgabe",
                    $"{NumberWords.Start(data.IssuedFood == 0 ? "kein Essen" : NumberWords.Count(data.IssuedFood, "ein Essen", "Essen"))} und {(data.IssuedDrink == 0 ? "kein Getränk" : NumberWords.Count(data.IssuedDrink, "ein Getränk", "Getränke"))} gingen {period.Within} raus.",
                    ["Essen", "Trinken"], [data.IssuedFood, data.IssuedDrink])) with { Way = way },
            (data.RequestCount == 0
                ? Insight.Nothing("anforderungen", "Anforderungen", nothing)
                : RecordInsights.Counted("anforderungen", "Anforderungen",
                    $"{(data.OpenCount == 0 ? "Keine Anforderung ist offen." : data.RequestCount == 1 ? "Die einzige Anforderung wartet noch." : $"{NumberWords.Part(data.OpenCount, data.RequestCount, "Anforderungen")} {NumberWords.Verb(data.OpenCount, "wartet", "warten")} noch.")} {Rejected(data.RejectedCount, data.DecidedCount)}",
                    data.ByStatus.Select(s => s.Designation).ToList(), data.ByStatus.Select(s => s.Count).ToList())) with { Way = way },
            SeriesInsight.River("verlauf", "Verlauf", data.IssuedOverTime, period, $"{NumberWords.Start(period.Within)} wurde nichts ausgegeben.",
                $"Am meisten ausgegeben wurde {period.Peak(SeriesInsight.Totals(data.IssuedOverTime))}.") with { Way = way },
            Segments("positionen", "Positionen", data.TopItems, "Stück", nothing, top => $"Am häufigsten ausgegeben wird: {top}.") with { Way = way },
            Used("essen", "Essen", data.FoodUtilisationByRank, "Für keinen Dienstgrad ist ein Wochenlimit hinterlegt.", "in dieser Woche") with { Way = way },
            Used("trinken", "Trinken", data.DrinkUtilisationByRank, "Für keinen Dienstgrad ist ein Wochenlimit hinterlegt.", "in dieser Woche") with { Way = way },
        ]);
    }

    private static string Rejected(int rejected, int decided) => (rejected, decided) switch
    {
        (_, 0) => "Entschieden ist noch nichts.",
        (0, _) => "Abgelehnt wurde nichts.",
        _ => $"Abgelehnt: {NumberWords.Digits(rejected)} von {NumberWords.Digits(decided)} entschiedenen, {NumberWords.Share(rejected, decided)}.",
    };

    /// <summary>One heap per name, the most frequent named in the sentence.</summary>
    public static InsightTopic Segments(string key, string name, IReadOnlyList<DistributionSegment> segments, string unit, string nothing, Func<string, string> sentence)
        => segments.All(s => s.Count == 0)
            ? Insight.Nothing(key, name, nothing)
            : Insight.Paged(key, name, sentence(segments[0].Designation), segments,
                s => new InsightRow(NumberWords.Digits(s.Count), s.Designation, Preview: new PreviewView(null, null, [(unit, NumberWords.Digits(s.Count))])),
                (page, current, from) => AnalysisScenes.Heaps(page.Select(s => new ScenePart(s.Designation, s.Count)).ToList(), current, from));

    /// <summary>Series 0 is the limit, series 1 what was used of it.</summary>
    public static InsightTopic Used(string key, string name, ChartGrid grid, string nothing, string when, bool money = false)
    {
        if (grid.Labels.Count == 0 || grid.Series.Count < 2 || grid.IsEmpty)
        {
            return Insight.Nothing(key, name, nothing);
        }
        var ranks = grid.Labels.Select((rank, i) => (Rank: rank, Used: grid.Series[1].Values[i], Limit: grid.Series[0].Values[i])).ToList();
        var top = ranks.OrderByDescending(r => r.Limit > 0 ? r.Used / r.Limit : 0).First();
        string Amount(double value) => money ? MoneyText.Of((decimal)value) : NumberWords.Digits(value);
        return Insight.Paged(key, name,
            top.Used <= 0 ? $"Noch hat niemand {when} etwas verbraucht."
                : $"{top.Rank} hat {when} am meisten ausgeschöpft, {NumberWords.Share(top.Used, top.Limit)} vom Limit.",
            ranks,
            r => new InsightRow(r.Limit > 0 ? NumberWords.Share(r.Used, r.Limit) : Amount(r.Used), r.Rank, $"{Amount(r.Used)} von {Amount(r.Limit)}",
                Preview: new PreviewView(r.Limit > 0 && r.Used > r.Limit ? "Mehr verbraucht, als vorgesehen war." : null, null,
                    [("Verbraucht", Amount(r.Used)), (money ? "Budget" : "Limit", Amount(r.Limit))]), Urgent: r.Limit > 0 && r.Used > r.Limit),
            (page, current, from) => AnalysisScenes.Glasses(page, current, from));
    }
}
