using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Models.Statistics;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Statistics;

namespace NOOSE_Website.Models.Analysis;

/// <summary>What the pages "Entführungen" and "Routen" say.</summary>
public static class FieldInsights
{
    private const string Abductions = "/entfuehrungen";
    private const string Routes = "/drogenrouten";

    public static InsightView Abducted(AbductionStatistics data, PeriodWords period)
    {
        var nothing = $"{NumberWords.Start(period.Within)} wurde niemand entführt.";
        var way = ("Alle Entführungen", Abductions);
        if (data.Total == 0)
        {
            return new("Wie gehen Entführungen aus?", [Insight.Nothing("ausgang", "Ausgang", nothing) with { Way = way }]);
        }
        return new("Wie gehen Entführungen aus?",
        [
            Outcomes(data) with { Way = way },
            Leaks(data) with { Way = way },
            SeriesInsight.River("verlauf", "Verlauf", data.OverTime, period, nothing,
                $"{NumberWords.Start(NumberWords.Count(data.Total, "eine Entführung", "Entführungen"))} {period.Within}, die meisten {period.Peak(SeriesInsight.Totals(data.OverTime))}.") with { Way = way },
            Offenders(data) with { Way = way },
        ]);
    }

    private static InsightTopic Outcomes(AbductionStatistics data)
    {
        var groups = AbductionOutcomeDisplay.All.Select((outcome, i) => (Outcome: outcome, Name: data.Outcomes.Labels[i], Count: (int)data.Outcomes.Series[0].Values[i]))
            .OrderByDescending(g => g.Count).ToList();
        var held = groups.First(g => g.Outcome == AbductionOutcome.StillHeld).Count;
        var threads = groups.Select(g => (g.Name, g.Count, g.Outcome is not (AbductionOutcome.StillHeld or AbductionOutcome.Killed))).ToList();
        return Insight.Whole("ausgang", "Ausgang",
            held == 0
                ? $"{NumberWords.Start(NumberWords.Count(data.Total, "eine Entführung", "Entführungen"))}, niemand ist mehr gefangen."
                : $"{NumberWords.Part(held, data.Total, "Entführten", "einer")} {NumberWords.Verb(held, "ist", "sind")} noch gefangen.",
            groups.Select(g => new InsightRow(NumberWords.Digits(g.Count), g.Name, NumberWords.Share(g.Count, data.Total), Urgent: g.Outcome == AbductionOutcome.StillHeld && g.Count > 0,
                Preview: new PreviewView("Jeder Faden ist eine Entführung. Wer zurückkam, schließt den Kreis wieder.", null, []))).ToList(),
            current => AnalysisScenes.Threads(threads, current));
    }

    private static InsightTopic Leaks(AbductionStatistics data)
    {
        var groups = data.Severity.Select(s => (Name: s.Designation, s.Count, Back: false)).Reverse()
            .Append((Name: "Nichts verraten", Count: data.Total - data.WithLeak, Back: true)).ToList();
        return Insight.Whole("abfluss", "Abfluss",
            $"Bei {(data.WithLeak == 0 ? "keiner" : data.WithLeak == 1 ? "einer" : NumberWords.Of(data.WithLeak))} von {NumberWords.Count(data.Total, "einer Entführung", "Entführungen")} sind Informationen abgeflossen.",
            groups.Select(g => new InsightRow(NumberWords.Digits(g.Count), g.Back ? g.Name : $"Abfluss {g.Name.ToLower(NumberWords.German)}", NumberWords.Share(g.Count, data.Total),
                Preview: new PreviewView(g.Back ? "Hier blieb der Kreis zu." : "Jeder Faden, der hinausführt, hat etwas mitgenommen.", null, []))).ToList(),
            current => AnalysisScenes.Threads(groups, current)) with
        {
            Note = data.ActiveCompromised == 0 ? "Gerade gilt keine Akte als kompromittiert."
                : $"{NumberWords.Start(NumberWords.Count(data.ActiveCompromised, "eine Akte gilt", "Akten gelten"))} gerade als kompromittiert.",
        };
    }

    private static InsightTopic Offenders(AbductionStatistics data)
    {
        if (data.TopPerpetrators.IsEmpty)
        {
            return Insight.Nothing("taeter", "Täter", "Bei keiner Entführung ist ein Täter eingetragen.");
        }
        var parts = data.TopPerpetrators.Labels.Select((name, i) => new ScenePart(name, (int)data.TopPerpetrators.Series[0].Values[i])).ToList();
        return Insight.Paged("taeter", "Täter", $"Am häufigsten steckt dahinter: {parts[0].Name}.", parts,
            p => new InsightRow(NumberWords.Digits(p.Count), p.Name, p.Count == 1 ? "Entführung" : "Entführungen",
                Preview: new PreviewView(null, null, [("Entführungen", NumberWords.Digits(p.Count))])),
            (page, current, from) => AnalysisScenes.Heads(page, true, current, from));
    }

    public static InsightView Roads(DrugRouteComparison data, PeriodWords period)
    {
        const string question = "Wo läuft die Ware?";
        var way = ("Alle Routenakten", Routes);
        if (data.Routes.Count == 0)
        {
            return new(question,
            [
                Insight.Nothing("routen", "Routen", $"{NumberWords.Start(period.Within)} wurde keine Route beobachtet.") with
                {
                    Note = "Sichtungen trägst du in der Routenakte unter Aktivität ein.", Way = way,
                },
            ]);
        }
        var routes = data.Routes.OrderByDescending(r => r.Figures.Average).ThenBy(r => r.Designation, StringComparer.CurrentCultureIgnoreCase).ToList();
        var roads = Insight.Paged("routen", "Routen",
            $"Auf {routes[0].Designation} sind im Schnitt {DrugRouteActivityCalculator.Average(routes[0].Figures)} Leute unterwegs, so viele wie nirgends.",
            routes, Road, (page, current, from) => AnalysisScenes.Roads(page.Select(r => (r.Designation, r.Figures.Average, r.Figures.Sightings)).ToList(), current, from)) with
        {
            Preview = new PreviewView("Je breiter die Straße, desto mehr Leute. Je schneller sie fließt, desto öfter gesehen.", null,
            [
                ("Sichtungen", NumberWords.Digits(data.Total.Sightings)),
                ("Im Schnitt", $"{DrugRouteActivityCalculator.Average(data.Total)} Personen"),
                ("Höchstens", $"{DrugRouteActivityCalculator.Peak(data.Total)} Personen"),
            ]),
            Note = $"{NumberWords.Start(NumberWords.Count(data.Total.Sightings, "eine Sichtung", "Sichtungen"))} auf {NumberWords.Count(routes.Count, "einer Route", "Routen")}.",
            Way = way,
            All = routes.Count <= Insight.PageSize ? null : new InsightList("Welche Route wurde beobachtet?", "Alle Routen ansehen", "Route oder Ware",
                routes.Select(View).ToList()),
        };
        if (data.Busy.IsEmpty)
        {
            return new(question, [roads]);
        }
        var (day, hour) = ActivityInsights.Strongest(data.Busy);
        return new(question,
        [
            roads,
            ActivityInsights.Towers("stosszeiten", "Stoßzeiten", $"Am vollsten ist es {ActivityInsights.Weekdays[day].ToLower(NumberWords.German)}s gegen {hour} Uhr.", data.Busy, "Personen", average: true) with
            {
                Preview = new PreviewView("Jeder Turm ist ein Wochentag. Je heller ein Fenster, desto mehr Leute waren in der Stunde im Schnitt unterwegs.", null, []),
                Way = way,
            },
        ]);
    }

    private static string Address(DrugRouteComparisonRow route) => $"{Routes}/{route.RouteId}?tab=aktivitaet";

    private static InsightRow Road(DrugRouteComparisonRow route)
        => new(DrugRouteActivityCalculator.Average(route.Figures), route.Designation, NumberWords.Count(route.Figures.Sightings, "eine Sichtung", "Sichtungen"), Address(route), Preview(route));

    private static PreviewView Preview(DrugRouteComparisonRow route)
        => new(string.IsNullOrWhiteSpace(route.Substance) ? null : $"Ware: {route.Substance}", null, Facts(route));

    private static List<(string, string)> Facts(DrugRouteComparisonRow route)
    {
        var facts = new List<(string, string)>
        {
            ("Sichtungen", NumberWords.Digits(route.Figures.Sightings)),
            ("Höchstens", $"{DrugRouteActivityCalculator.Peak(route.Figures)} Personen"),
        };
        if (route.Figures.LastAt is not null)
        {
            facts.Add(("Zuletzt", DrugRouteActivityCalculator.Last(route.Figures)));
        }
        return facts;
    }

    private static RowView View(DrugRouteComparisonRow route)
        => new(route.RouteId, Address(route), route.Designation, route.Substance, NumberWords.Count(route.Figures.Sightings, "eine Sichtung", "Sichtungen"), null,
            $"{DrugRouteActivityCalculator.Average(route.Figures)} Personen", false, null, AnalysisScenes.Roads([(route.Designation, route.Figures.Average, route.Figures.Sightings)], 0), Preview(route));
}
