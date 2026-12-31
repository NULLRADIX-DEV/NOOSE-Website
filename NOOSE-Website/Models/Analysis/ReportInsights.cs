using NOOSE_Website.Models.Dashboard;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Models.Statistics;
using NOOSE_Website.Services.Statistics;

namespace NOOSE_Website.Models.Analysis;

/// <summary>One chapter of a situation report with its looks.</summary>
public sealed record ReportChapter(string Key, string Label, InsightView View);

/// <summary>What a frozen situation report says, chapter by chapter.</summary>
/// <remarks>Any member may be null: old snapshots lack later ones, a partner copy has parts taken out.</remarks>
public static class ReportInsights
{
    private const string TitleStart = "Lagebericht ";
    private const string NotInside = "Dazu steht nichts in diesem Bericht.";

    /// <summary>The month a report is about, out of its title.</summary>
    public static string Month(string title) => title.StartsWith(TitleStart, StringComparison.Ordinal) ? title[TitleStart.Length..] : title;

    /// <summary>The chapters; a partner's leave out what its copy does not hold.</summary>
    public static IReadOnlyList<ReportChapter> Chapters(SituationReportDisplay report, bool partner)
    {
        var month = Month(report.Title);
        var data = report.Report;
        ReportChapter Chapter(string key, string label, params InsightTopic?[] topics)
            => new(key, label, new InsightView(month, topics.OfType<InsightTopic>().Select(t => t with { Note = t.Note ?? Origin(report, partner) }).ToList()));

        var chapters = new List<ReportChapter>
        {
            Chapter("ueberblick", "Überblick", Stock(data.Metrics, partner), Months(data.TimeSeries, partner)),
            Chapter("personen", "Personen", Spread("einstufung", "Einstufung", data.PeopleByClassification, "Personen", "Die einzige Person"),
                Spread("gefaehrdung", "Gefährdung", Falling(data.PeopleByHazard), "Personen", "Die einzige Person"), Spread("leben", "Lebensstatus", data.PeopleByLifeStatus, "Personen", "Die einzige Person"),
                partner ? null : Ranking("spitze", "Gefährlichste", data.TopPeople, true)),
            Chapter("fraktionen", "Fraktionen", Spread("gefaehrdung", "Gefährdung", Falling(data.FactionsByHazard), "Fraktionen", "Die einzige Fraktion"),
                Ranking("spitze", "Gefährlichste", data.TopFactions, false)),
            Chapter("arbeit", "Arbeit", Spread("vorgaenge", "Vorgänge", data.CasesByStatus, "Vorgängen", "Der einzige Vorgang", "einer"),
                partner ? null : Spread("massnahmen", "Maßnahmen", data.MeasureOutcomes, "Maßnahmen", "Die einzige Maßnahme")),
        };
        if (!partner && report.Financing is { } money)
        {
            chapters.Add(Chapter("geld", "Finanzierungen", Granted(money), Requests(money), Budgets(money), Items(money)));
        }
        return chapters;
    }

    /// <summary>The chapter of a <c>?teil=</c> value, else the first.</summary>
    public static ReportChapter Chapter(IReadOnlyList<ReportChapter> chapters, string? key) => chapters.FirstOrDefault(c => c.Key == key) ?? chapters[0];

    private static string Origin(SituationReportDisplay report, bool partner)
        => partner
            ? $"Freigegebene Auswertung, Stand {MonthWords.Moment(report.GeneratedAt)}. Weitergabe nur nach Freigabe durch das FIB."
            : $"Stand {MonthWords.Moment(report.GeneratedAt)}, erzeugt von {report.GeneratedBy ?? "System"}. Weitergabe nur nach Freigabe durch die Führung.";

    private static InsightTopic Stock(DashboardMetrics? metrics, bool partner)
    {
        if (metrics is null)
        {
            return Insight.Nothing("akten", "Akten", NotInside);
        }
        (string Name, int Count)[] kinds =
        [
            ("Personen", metrics.People), ("Organisationen", metrics.FactionsAndGroups), ("Operationen", metrics.Operations), ("Offene Vorgänge", metrics.OpenCases),
            // zeros for partners
            .. partner ? Array.Empty<(string, int)>() : [("Offene Anträge", metrics.OpenRequests), ("Veraltete Akten", metrics.StaleRecords)],
        ];
        var parts = kinds.Select(k => new ScenePart(k.Name, k.Count)).ToList();
        return Insight.Whole("akten", "Akten",
            $"{NumberWords.Start(NumberWords.Count(metrics.People, "eine Person", "Personen"))}, "
                + $"{NumberWords.Count(metrics.FactionsAndGroups, "eine Organisation", "Organisationen")} und "
                + $"{NumberWords.Count(metrics.Operations, "eine Operation", "Operationen")} standen in den Akten.",
            kinds.Select(k => new InsightRow(NumberWords.Digits(k.Count), k.Name)).ToList(), current => AnalysisScenes.Heaps(parts, current));
    }

    private static string Named(StatisticsMonth month) => new DateTime(month.Year, month.Month, 1).ToString("MMMM yyyy", NumberWords.German);

    private static InsightTopic Months(IReadOnlyList<StatisticsMonth>? months, bool partner)
    {
        const string key = "verlauf";
        if (months is not { Count: > 0 } || months.All(m => m.NewEntries == 0 && m.Measures == 0))
        {
            return Insight.Nothing(key, "Verlauf", months is { Count: > 0 } ? "In den zwölf Monaten davor kam nichts dazu." : NotInside);
        }
        List<SceneSeries> series = [new("Neuzugänge", months.Select(m => (double)m.NewEntries).ToList())];
        if (!partner)
        {
            series.Add(new("Maßnahmen", months.Select(m => (double)m.Measures).ToList()));
        }
        var labels = months.Select(m => m.Label).ToList();
        var added = months.Sum(m => m.NewEntries);
        var best = months.MaxBy(m => m.NewEntries)!;
        var rows = months.Reverse().Select(m => new InsightRow(NumberWords.Digits(m.NewEntries), Named(m),
            partner ? null : NumberWords.Count(m.Measures, "eine Maßnahme", "Maßnahmen"),
            Preview: new PreviewView(null, null, [("Neuzugänge", NumberWords.Digits(m.NewEntries)), ("Maßnahmen", partner ? string.Empty : NumberWords.Digits(m.Measures))]))).ToList();
        return Insight.Whole(key, "Verlauf",
            added == 0 ? "In den zwölf Monaten davor kam keine Akte dazu."
                : $"In den zwölf Monaten davor {(added == 1 ? "kam" : "kamen")} {NumberWords.Count(added, "eine Person", "Personen")} dazu, am meisten im {Named(best)}.",
            rows, _ => AnalysisScenes.River(labels, series)) with
        {
            Preview = new PreviewView("Je breiter der Fluss, desto mehr geschah in dieser Zeit.", null, []),
        };
    }

    // most dangerous first
    private static IReadOnlyList<DistributionSegment>? Falling(IReadOnlyList<DistributionSegment>? segments) => segments?.Reverse().ToList();

    private static InsightTopic Spread(string key, string name, IReadOnlyList<DistributionSegment>? segments, string many, string only, string one = "eine")
    {
        var total = segments?.Sum(s => s.Count) ?? 0;
        if (segments is null || total == 0)
        {
            return Insight.Nothing(key, name, NotInside);
        }
        var most = segments.MaxBy(s => s.Count)!;
        return RecordInsights.Counted(key, name,
            total == 1 ? $"{only} stand auf „{most.Designation}“."
                : $"{NumberWords.Part(most.Count, total, many, one)} {NumberWords.Verb(most.Count, "stand", "standen")} auf „{most.Designation}“.",
            segments.Select(s => s.Designation).ToList(), segments.Select(s => s.Count).ToList());
    }

    private static InsightTopic Ranking(string key, string name, IReadOnlyList<StatisticsTopEntry>? entries, bool people)
    {
        if (entries is not { Count: > 0 })
        {
            return Insight.Nothing(key, name, "Noch gab es keine bewerteten Akten.");
        }
        var ranked = entries.Select((e, i) => (Entry: e, Rank: i + 1)).ToList();
        return Insight.Paged(key, name, $"Ganz oben stand {entries[0].Name} mit {NumberWords.Counted(entries[0].Score, "Punkt", "Punkten")}.", ranked,
            r => new InsightRow(NumberWords.Digits(r.Entry.Score), r.Entry.Name, HazardLevelLogic.Name(r.Entry.Level), Scene.LocalAddress(r.Entry.Href),
                new PreviewView(null, null, [("Platz", NumberWords.Digits(r.Rank)), ("Aktenzeichen", r.Entry.CaseNumber), ("Stufe", HazardLevelLogic.Name(r.Entry.Level))])),
            (page, current, from) =>
            {
                var parts = page.Select(r => new ScenePart(r.Entry.Name, r.Entry.Score)).ToList();
                return people ? AnalysisScenes.Heads(parts, true, current, from) : AnalysisScenes.Stars(parts, current, from);
            });
    }

    private static InsightTopic Granted(FinancingReport money)
    {
        var open = money.ApprovedSubsidy - money.PaidSubsidy;
        if (money.ApprovedSubsidy == 0 && money.PaidSubsidy == 0)
        {
            return Insight.Nothing("zuschuss", "Zuschüsse", "In diesem Monat wurde kein Zuschuss genehmigt.");
        }
        (string Name, string Value)[] texts =
            [("Genehmigt", MoneyText.Of(money.ApprovedSubsidy)), ("Ausgezahlt", MoneyText.Of(money.PaidSubsidy)), ("Noch nicht ausgezahlt", MoneyText.Of(open))];
        return Insight.Whole("zuschuss", "Zuschüsse",
            open == 0 ? $"{texts[0].Value} wurden genehmigt und ausgezahlt."
                : $"{texts[0].Value} wurden genehmigt, {texts[1].Value} waren schon ausgezahlt.",
            texts.Select(t => new InsightRow(t.Value, t.Name)).ToList(),
            current => AnalysisScenes.Basin((double)money.ApprovedSubsidy, (double)money.PaidSubsidy, [("Noch nicht ausgezahlt", (double)open)], texts, current)) with
        {
            Wide = true,
        };
    }

    private static InsightTopic Requests(FinancingReport money)
    {
        if (money.RequestCount == 0)
        {
            return Insight.Nothing("antraege", "Anträge", "In diesem Monat wurde nichts beantragt.");
        }
        var open = Math.Max(0, money.RequestCount - money.ApprovedCount - money.RejectedCount);
        return RecordInsights.Counted("antraege", "Anträge",
            money.RequestCount == 1 ? $"Der einzige Antrag wurde {(money.ApprovedCount == 1 ? null : "nicht ")}angenommen."
                : $"{NumberWords.Part(money.ApprovedCount, money.RequestCount, "Anträgen", "einer")} {NumberWords.Verb(money.ApprovedCount, "wurde", "wurden")} angenommen.",
            ["Angenommen", "Abgelehnt", "Noch offen"], [money.ApprovedCount, money.RejectedCount, open]);
    }

    private static InsightTopic Budgets(FinancingReport money)
    {
        var ranks = money.ByRank ?? [];
        return MoneyInsights.Used("budget", "Budget",
            new ChartGrid(ranks.Select(r => r.Rank).ToList(),
                [new("Budget", ranks.Select(r => (double)r.Budget).ToList()), new("Verbraucht", ranks.Select(r => (double)r.Consumed).ToList())]),
            "Für keinen Dienstgrad war ein Budget hinterlegt.", "in diesem Monat", money: true);
    }

    private static InsightTopic Items(FinancingReport money)
        => MoneyInsights.Segments("positionen", "Positionen", money.TopItems ?? [], "Anträge", "In diesem Monat wurde nichts beantragt.",
            top => $"Am häufigsten beantragt wurde: {top}.");
}
