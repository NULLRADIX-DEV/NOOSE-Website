using NOOSE_Website.Models.Analysis;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.CounterIntel;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Leads;
using NOOSE_Website.Models.Timeline;

namespace NOOSE_Website.Tests.Models;

/// <summary>Rows, filters and sentences of the evidence log, the counter-intelligence and the leads.</summary>
public class EvidenceViewTests
{
    private static readonly DateTime Today = new(2026, 12, 27, 12, 0, 0, DateTimeKind.Local);
    private static readonly IReadOnlyDictionary<string, string> NoNames = new Dictionary<string, string>();

    private static readonly ChronikFilterOptions Options = new(["Person", "Case"], [new ChronikAgentOption("a1", "Falke")]);

    [Fact]
    public void The_address_of_the_chronicle_keeps_every_filter_and_drops_strangers()
    {
        var filter = ChronicleViews.Read("?zeit=7&typ=Person,Unfug&agent=a1,a2&kat=Doc,Quatsch&ab=2026-12-20T00:00", Options);

        Assert.Equal(new ChronicleFilter(7, null, null, "Person", "a1", "Doc", new DateTime(2026, 12, 20)), filter);
        Assert.Equal(filter, ChronicleViews.Read("?" + string.Join('&', ChronicleViews.Pairs(filter).Where(p => !string.IsNullOrEmpty(p.Value)).Select(p => $"{p.Name}={p.Value}")), Options));
    }

    [Fact]
    public void A_reversed_period_is_put_in_order()
    {
        var filter = ChronicleViews.Read("?von=2026-12-20&bis=2026-12-10", Options);

        Assert.Equal((new DateTime(2026, 12, 10), new DateTime(2026, 12, 20)), filter.Period(Today));
        // one day alone is no period
        Assert.Null(ChronicleViews.Read("?von=2026-12-20", Options).From);
    }

    [Fact]
    public void An_event_lies_where_its_span_lies()
    {
        var density = new ChronikDensity([.. Enumerable.Range(0, 4).Select(i => new ChronikDensityBucket(Today.Date.AddDays(i - 3), i, []))], ChronikBucketUnit.Day, 6, 2, 3, 4, false);

        Assert.Equal(0, ChronicleViews.Place(density, Today.Date.AddDays(-9)));
        Assert.Equal(0.875, ChronicleViews.Place(density, Today.Date.AddHours(12)), 3);
        Assert.Null(ChronicleViews.Stock(ChronikDensity.Empty, null));
        Assert.Contains("\"werte\":[0,1,2,3]", ChronicleViews.Stock(density, null));
    }

    [Fact]
    public void New_events_say_so_and_deleted_records_lead_nowhere()
    {
        var density = new ChronikDensity([new ChronikDensityBucket(Today.Date, 1, [])], ChronikBucketUnit.Day, 1, 1, 1, 1, false);
        var at = Today.AddHours(-1).ToUniversalTime();
        var row = new ChronicleRow("k", new ChronikEvent(at, TimelineCategory.Deletion, "Person", "p", "Muster", "Gelöscht", null, "Falke", "/personen/p", true, null, "a1"));

        var view = ChronicleViews.View(row, density, Today.AddDays(-1), Today, new Dictionary<string, string> { ["a1"] = "Beispiel" }, "/nachweis");

        Assert.Equal<(string, string?, string?)>(("/nachweis", "Neu, Heute", "im Papierkorb"), (view.Href, view.Group, view.Status));
        Assert.Contains("Falke (Beispiel)", view.Place);
        Assert.Equal("Heute", ChronicleViews.View(row, density, Today, Today, NoNames, "/nachweis").Group);
    }

    [Fact]
    public void A_whole_day_counts_until_its_end()
    {
        var query = ProtocolViews.Read("?ag=a1&aktion=Deleted&bis=2026-12-20", withAction: true).Query;

        Assert.Equal<(AuditAction?, string?)>((AuditAction.Deleted, "a1"), (query.Action, query.AgentId));
        Assert.Equal(new DateTime(2026, 12, 21).ToUniversalTime(), query.ToUtc);
        Assert.Null(ProtocolViews.Read("?aktion=Deleted", withAction: false).Action);
        Assert.Equal("1.204 Treffer, hier stehen die neuesten 1.000. Filtere enger für ältere.", ProtocolViews.Cut(1204, 1000));
        Assert.Null(ProtocolViews.Cut(4, 4));
    }

    [Fact]
    public void Towers_hold_only_the_agents_of_the_rows()
    {
        var rows = Enumerable.Range(0, 15).Select(i => new AuditAccessRow(i, Today.ToUniversalTime(), $"Agent {i:00}", "Person", "p", $"a{i}")).ToList();
        var towers = new AccessTowers(rows);

        Assert.Contains("\"current\":0,\"stunde\":12", towers.SceneOf(rows[0], 12).ToAttribute());
        // beyond the towers nothing is marked
        Assert.Contains("\"current\":-1", towers.SceneOf(rows.Last(r => !towers.Stock!.Contains(r.AgentName!, StringComparison.Ordinal)), 12).ToAttribute());
        Assert.Null(new AccessTowers([]).Stock);
    }

    private static InsiderFlag Flag(string agent, string rule, CounterIntelSeverity grade)
        => new(agent, agent, rule, "20 Ereignisse (Schwelle 15).", 20, null, rule, grade);

    [Fact]
    public void The_situation_counts_agents_and_not_hits()
    {
        var view = CounterIntelInsights.Situation(new CounterIntelOverview(240, 31, 90, 24, 30), new CounterIntelHeatmap([], 0),
            [Flag("Falke", "A", CounterIntelSeverity.High), Flag("Falke", "B", CounterIntelSeverity.Info), Flag("Eule", "A", CounterIntelSeverity.High)]);

        Assert.Equal("Zwei von 31 aktiven Agenten fallen auf.", view.Topics[0].Sentence);
        Assert.Equal(["3", "31", "240", "90", "24"], view.Topics[0].Rows.Select(r => r.Figure));
        Assert.Equal("aus zwei Regeln", view.Topics[0].Rows[0].End);
    }

    [Fact]
    public void The_worst_rule_comes_first_and_a_filter_narrows()
    {
        var rows = CounterIntelInsights.Ordered([Flag("Eule", "B", CounterIntelSeverity.Info), Flag("Falke", "A", CounterIntelSeverity.Critical)], f => f.AgentId == "Eule");

        Assert.Equal(["Falke", "Eule"], rows.Select(r => r.Flag.AgentName));
        Assert.Equal(["Eule"], rows.Where(r => CounterIntelInsights.Matches(r, new FlagFilter(Fresh: true), null)).Select(r => r.Flag.AgentName));
        Assert.Equal(["Falke"], rows.Where(r => CounterIntelInsights.Matches(r, new FlagFilter(Grade: CounterIntelSeverity.Critical), "falke")).Select(r => r.Flag.AgentName));
        Assert.Equal("/nachweis?tab=auffaelligkeiten", CounterIntelInsights.View(rows[0], "/nachweis?tab=auffaelligkeiten").Href);
    }

    [Fact]
    public void A_switched_off_rule_shows_no_hits()
    {
        CounterIntelRuleView Rule(string id, bool active) => new(id, id, null, CounterIntelSeverity.High, active, 1, new CounterIntelRuleDefinition { Threshold = 15 });

        var topic = CounterIntelInsights.Rules([Rule("an", true), Rule("aus", false)], new Dictionary<string, int> { ["an"] = 2, ["aus"] = 9 }, [null, null]).Topics[0];

        Assert.Equal("Die eine eingeschaltete Regel hat angeschlagen.", topic.Sentence);
        Assert.Equal(["2", "aus"], topic.Rows.Select(r => r.Figure));
        Assert.DoesNotContain("9", topic.Rows[1].Scene!.ToAttribute());
        Assert.Contains("ab 15", topic.Rows[0].Preview!.Summary);
        Assert.DoesNotContain("·", topic.Rows[0].Preview!.Summary);
    }

    [Fact]
    public void Leads_are_one_sentence_and_one_reason()
    {
        var pair = new Lead(LeadKind.LinkPrediction, "k", "t", "A & B teilen 4 gemeinsame Kontakte", 4, "Person", "a", "A", "/personen/a", "Person", "b", "B", "/personen/b");
        var old = new Lead(LeadKind.StaleHighClassification, "s", "t", "C (Prüffall) – seit 40 Tagen nicht aktualisiert.", 40, "Person", "c", "C", "/personen/c");

        Assert.Equal("Ein Paar kennt sich vielleicht und eine Einstufung ist veraltet.",
            LeadViews.Sentence([new LeadGroup(LeadKind.LinkPrediction, [pair]), new LeadGroup(LeadKind.StaleHighClassification, [old])]));
        Assert.Equal("Vier gemeinsame Kontakte, aber nicht verknüpft.", LeadViews.Reason(pair));
        Assert.Equal("Dante Okafor", LeadViews.Short(pair, "Dante Okafor (FIB-P-2026-0002)"));
        Assert.Equal("Milo (der Kleine)", LeadViews.Short(pair, "Milo (der Kleine)"));
        Assert.Equal("Milo (FIB-P-2026-0003)", LeadViews.Short(pair with { Kind = LeadKind.Duplicate }, "Milo (FIB-P-2026-0003)"));
        Assert.Equal("Hoch eingestuft, aber seit 40 Tagen nicht angefasst.", LeadViews.Reason(old));
        Assert.Equal("Gerade gibt es keine neue Spur.", LeadViews.Sentence([]));
    }
}
