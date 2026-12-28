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
            Outcomes(data, period) with { Way = way },
            Leaks(data) with { Way = way },
            SeriesInsight.River("verlauf", "Verlauf", data.OverTime, period, nothing,
                $"{NumberWords.Start(NumberWords.Count(data.Total, "eine Entführung", "Entführungen"))} {period.Within}, die meisten {period.Peak(SeriesInsight.Totals(data.OverTime))}.") with { Way = way },
            Offenders(data) with { Way = way },
        ]);
    }

    private static InsightTopic Outcomes(AbductionStatistics data, PeriodWords period)
    {
        var groups = AbductionOutcomeDisplay.All.Select((outcome, i) => (Outcome: outcome, Name: data.Outcomes.Labels[i], Count: (int)data.Outcomes.Series[0].Values[i]))
            .OrderByDescending(g => g.Count).ToList();
        var kinds = groups.Select(g => (g.Name, Fate(g.Outcome))).ToList();
        // the lines and the figures share one order
        var series = groups.Select(g => data.OutcomesOverTime.Series.FirstOrDefault(s => s.Name == g.Name)?.Values ?? []).ToList();
        var counts = period.Labels.Select((_, i) => (IReadOnlyList<int>)series.Select(s => i < s.Count ? (int)s[i] : 0).ToList()).ToList();
        return Insight.Whole("ausgang", "Ausgang", Ending(data.Total, groups.Where(g => Fate(g.Outcome) == SceneFate.Held).Sum(g => g.Count),
                groups.Where(g => Fate(g.Outcome) == SceneFate.Dead).Sum(g => g.Count), period),
            groups.Select(g => new InsightRow(NumberWords.Digits(g.Count), g.Name, NumberWords.Share(g.Count, data.Total), Urgent: g.Outcome == AbductionOutcome.StillHeld && g.Count > 0,
                Preview: new PreviewView(g.Count == 0 ? $"{NumberWords.Start(period.Within)} kein Mal."
                    : $"{period.Listed(series[kinds.FindIndex(k => k.Name == g.Name)])}.", null, []))).ToList(),
            current => AnalysisScenes.Abductions(period.Labels, kinds, counts, current)) with
        {
            Preview = new PreviewView("Jede Figur ist eine Entführung und steht in der Zeit, in der sie geschah.", null, []),
        };
    }

    private static SceneFate Fate(AbductionOutcome outcome) => outcome switch
    {
        AbductionOutcome.StillHeld => SceneFate.Held,
        AbductionOutcome.Killed => SceneFate.Dead,
        _ => SceneFate.Back,
    };

    /// <summary>"14 Entführungen in den letzten zwölf Monaten: elf kamen zurück, zwei sind noch gefangen, eine Person wurde getötet."</summary>
    private static string Ending(int total, int held, int dead, PeriodWords period)
    {
        var back = total - held - dead;
        var said = new List<string>();
        if (back > 0)
        {
            said.Add(back == 1 ? "eine Person kam zurück" : back == total ? "alle kamen zurück" : $"{NumberWords.Of(back)} kamen zurück");
        }
        if (held > 0)
        {
            said.Add(held == 1 ? "eine Person ist noch gefangen" : $"{NumberWords.Of(held)} sind noch gefangen");
        }
        if (dead > 0)
        {
            said.Add(dead == 1 ? "eine Person wurde getötet" : $"{NumberWords.Of(dead)} wurden getötet");
        }
        return $"{NumberWords.Start(NumberWords.Count(total, "eine Entführung", "Entführungen"))} {period.Within}: {string.Join(", ", said)}.";
    }

    private static InsightTopic Leaks(AbductionStatistics data)
    {
        var groups = data.Severity.Select(s => (Name: $"Abfluss {s.Designation.ToLower(NumberWords.German)}", s.Count)).Reverse()
            .Append((Name: "Nichts verraten", Count: data.Total - data.WithLeak)).ToList();
        var heaps = groups.Select(g => new ScenePart(g.Name, g.Count)).ToList();
        return Insight.Whole("abfluss", "Abfluss",
            $"Bei {(data.WithLeak == 0 ? "keiner" : data.WithLeak == 1 ? "einer" : NumberWords.Of(data.WithLeak))} von {NumberWords.Count(data.Total, "einer Entführung", "Entführungen")} sind Informationen abgeflossen.",
            groups.Select(g => new InsightRow(NumberWords.Digits(g.Count), g.Name, NumberWords.Share(g.Count, data.Total))).ToList(),
            current => AnalysisScenes.Heaps(heaps, current)) with
        {
            Preview = new PreviewView("Jeder Punkt ist eine Entführung.", null, []),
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
                Preview = new PreviewView("Jede Säule ist ein Wochentag, von oben nach unten die Stunden. Je breiter und heller, desto mehr Leute waren im Schnitt unterwegs.", null, []),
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
