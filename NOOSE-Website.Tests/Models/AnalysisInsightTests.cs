using System.Text.Json;
using NOOSE_Website.Models.Analysis;
using NOOSE_Website.Models.Dashboard;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Models.Statistics;
using NOOSE_Website.Models.Threat;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Statistics;
using NOOSE_Website.Services.Usage;

namespace NOOSE_Website.Tests.Models;

/// <summary>Sentences, lines and drawings of the statistics from given figures.</summary>
public class AnalysisInsightTests
{
    private static readonly DateTime Now = new(2026, 12, 27, 12, 0, 0, DateTimeKind.Utc);
    private static readonly PeriodWords Year = new(new StatisticsScope(default, StatisticsRange.Months12), Now);

    private static ChartGrid Grid(IReadOnlyList<string> labels, params (string Name, double[] Values)[] series)
        => new(labels, series.Select(s => new ChartSeriesData(s.Name, s.Values)).ToList());

    private static double[] Months(params (int Month, double Value)[] set)
    {
        var values = new double[12];
        foreach (var (month, value) in set)
        {
            values[month - 1] = value;
        }
        return values;
    }

    private static int Current(Scene scene)
    {
        using var document = JsonDocument.Parse(scene.ToAttribute());
        return document.RootElement.GetProperty("data").GetProperty("current").GetInt32();
    }

    [Theory]
    [InlineData(0, "Keine von 40 Akten")]
    [InlineData(1, "Eine von 40 Akten")]
    [InlineData(11, "Elf von 40 Akten")]
    [InlineData(1204, "1.204 von 40 Akten")]
    public void Figures_are_words(int part, string sentence) => Assert.Equal(sentence, NumberWords.Part(part, 40, "Akten"));

    [Fact]
    public void The_first_page_speaks_about_the_dangerous_records()
    {
        var histogram = Grid(["0", "10", "20", "30", "40", "50", "60", "70", "80", "90"], ("Personen", [5, 4, 3, 2, 1, 1, 0, 0, 1, 1]), ("Fraktionen", [0, 0, 0, 0, 0, 0, 1, 0, 0, 0]));
        var view = RecordInsights.Overview(new DashboardMetrics(1204, 40, 12, 3, 0, 0, 7), new ThreatHeadline(40, 11, 2, 31.4, 62), histogram,
            Grid(Year.Labels, ("Personen", Months((3, 4), (10, 9)))), [new ChartRatio("Personen", 80, 120, "/personen")], Year);

        Assert.Equal("Elf von 40 bewerteten Akten liegen bei 50 Punkten oder mehr.", view.Topics[0].Sentence);
        Assert.Equal(["2", "1", "2", "5", "9"], view.Topics[0].Rows.Select(r => r.Figure));
        Assert.Equal("1.204 Personen, 40 Organisationen und zwölf Operationen stehen in den Akten.", view.Topic("akten").Sentence);
        Assert.Equal("In den letzten zwölf Monaten kamen 13 Akten dazu, am meisten im Oktober.", view.Topic("zuwachs").Sentence);
        Assert.Equal("40 von 120 Akten wurden zu lange nicht angefasst.", view.Topic("aktualitaet").Sentence);
        Assert.Equal("gefahr", view.Topic("unbekannt").Key);
    }

    [Fact]
    public void Nothing_is_a_sentence_and_no_empty_drawing()
    {
        var empty = ChartGrid.Empty;
        InsightView[] views =
        [
            RecordInsights.Overview(new DashboardMetrics(0, 0, 0, 0, 0, 0, 0), new ThreatHeadline(0, 0, 0, 0, 0), empty, empty, [], Year),
            RecordInsights.Inventory(empty, empty, [], empty, empty, [], Year),
            ActivityInsights.Build(new ActivityFigures(empty, empty, [], [], ChartMatrix.Empty, [], ChartMatrix.Empty), Year),
            ThreatInsights.Build(new ThreatFigures(ChartMatrix.Empty, empty, [], [], empty, empty, []), Year),
            NetworkInsights.Build(new NetworkFigures(ChartMatrix.Empty, empty, empty, [], []), Year),
            FieldInsights.Abducted(AbductionStatistics.Empty, Year), FieldInsights.Roads(DrugRouteComparison.Empty, Year),
            MoneyInsights.Cash(KasseStatistics.Empty, Year), MoneyInsights.Grants(FinancingStatistics.Empty, Year), MoneyInsights.Meals(FoodStatistics.Empty, Year),
            OfficeInsights.Office(new OfficeFigures(empty, empty, ChartMatrix.Empty, ChartMatrix.Empty, [], empty), Year),
            OfficeInsights.Usage(UsageStatistics.Empty), OfficeInsights.LoadTimes(LoadTimeStatistics.Empty), OfficeInsights.Reports([]),
        ];

        Assert.All(views.SelectMany(v => v.Topics), topic =>
        {
            Assert.EndsWith(".", topic.Sentence);
            Assert.Empty(topic.Rows);
            Assert.Equal(AnalysisScenes.Quiet, topic.SceneOf(0));
        });
    }

    [Fact]
    public void Each_line_carries_its_own_drawing_and_a_second_page_its_place()
    {
        var topic = RecordInsights.Counted("k", "K", "Satz.", Enumerable.Range(0, 9).Select(i => $"Art {i}").ToList(), Enumerable.Range(1, 9).ToList());

        Assert.Equal(2, topic.Pages);
        Assert.Equal([7, 8], topic.RowsOf(1).Select(r => r.Index));
        Assert.Equal(1, Current(topic.Rows[8].Scene!));
        Assert.Equal(-1, Current(topic.SceneOf(1)));
        Assert.Contains("\"von\":7", topic.Rows[8].Scene!.ToAttribute());
        Assert.DoesNotContain("Art 0", topic.SceneOf(1).ToAttribute());
    }

    [Fact]
    public void The_backlog_says_whether_it_grows()
    {
        InsightTopic Backlog(double opened, double closed) => ActivityInsights.Build(new ActivityFigures(ChartGrid.Empty,
            Grid(Year.Labels, ("Eröffnet", Months((5, opened))), ("Abgeschlossen", Months((6, closed)))), [], []), Year).Topic("rueckstand");

        Assert.StartsWith("Der Rückstand wächst", Backlog(9, 4).Sentence);
        Assert.StartsWith("Der Rückstand schrumpft", Backlog(4, 9).Sentence);
        Assert.Equal("Es wird genauso viel abgeschlossen, wie dazukommt.", Backlog(4, 4).Sentence);
    }

    [Fact]
    public void Without_the_log_the_page_asks_another_question()
    {
        var plain = ActivityInsights.Build(new ActivityFigures(ChartGrid.Empty, ChartGrid.Empty, [], []), Year);

        Assert.Equal("Wie schnell kommen wir voran?", plain.Question);
        Assert.DoesNotContain(plain.Topics, t => t.Key is "woche" or "tage" or "arten");
    }

    [Fact]
    public void Calendar_sheets_keep_empty_months_and_find_the_strongest_day()
    {
        var topic = ActivityInsights.Days("tage", "Tage", [new ChartDay(new DateOnly(2026, 10, 30), 4), new ChartDay(new DateOnly(2026, 12, 2), 9)], "Bearbeitungen", "Nichts.",
            day => $"Am {day}.");

        Assert.Equal("Am 2. Dezember.", topic.Sentence);
        using var document = JsonDocument.Parse(topic.Rows[0].Scene!.ToAttribute());
        var data = document.RootElement.GetProperty("data");
        Assert.Equal([2, 30, 2], data.GetProperty("monate").EnumerateArray().Select(m => m[2].GetArrayLength()));
        // third sheet, second day
        Assert.Equal("[2,1]", data.GetProperty("stark")[0].GetRawText());
    }

    private static AbductionStatistics Abductions(params (AbductionOutcome Outcome, int Month)[] cases)
        => AbductionStatistics.Empty with
        {
            Total = cases.Length,
            Outcomes = Grid(AbductionOutcomeDisplay.All.Select(AbductionOutcomeDisplay.Name).ToList(),
                ("Entführungen", AbductionOutcomeDisplay.All.Select(o => (double)cases.Count(c => c.Outcome == o)).ToArray())),
            OutcomesOverTime = Grid(Year.Labels, AbductionOutcomeDisplay.All
                .Select(o => (AbductionOutcomeDisplay.Name(o), Months(cases.Where(c => c.Outcome == o).GroupBy(c => c.Month).Select(g => (g.Key, (double)g.Count())).ToArray()))).ToArray()),
        };

    [Fact]
    public void Every_abduction_stands_in_its_month_and_tells_how_it_ended()
    {
        var topic = FieldInsights.Abducted(Abductions((AbductionOutcome.Rescued, 5), (AbductionOutcome.Rescued, 5), (AbductionOutcome.StillHeld, 12), (AbductionOutcome.Killed, 7)), Year).Topic("ausgang");

        Assert.Equal("Vier Entführungen in den letzten zwölf Monaten: zwei kamen zurück, eine Person ist noch gefangen, eine Person wurde getötet.", topic.Sentence);
        using var document = JsonDocument.Parse(topic.SceneOf(0).ToAttribute());
        var data = document.RootElement.GetProperty("data");
        Assert.Equal("entfuehrt", data.GetProperty("bild").GetString());
        var kinds = data.GetProperty("arten").EnumerateArray().ToList();
        Assert.Equal(topic.Rows.Select(r => r.Name), kinds.Select(k => k[0].GetString()));
        Assert.Equal((int)SceneFate.Held, kinds.Single(k => k[0].GetString() == "In Gefangenschaft")[1].GetInt32());
        // twelve months, the figures of a month in the order of the lines
        var counts = data.GetProperty("werte").EnumerateArray().Select(m => m.EnumerateArray().Select(n => n.GetInt32()).ToList()).ToList();
        Assert.Equal(12, counts.Count);
        Assert.Equal(2, counts[4][topic.Rows.ToList().FindIndex(r => r.Name == "Befreit")]);
        Assert.Equal(4, counts.Sum(m => m.Sum()));
        Assert.Contains(": 2.", topic.Rows[0].Preview!.Summary);
    }

    [Fact]
    public void One_abduction_and_only_good_ends_are_said_plainly()
    {
        Assert.EndsWith(": eine Person kam zurück.", FieldInsights.Abducted(Abductions((AbductionOutcome.Escaped, 3)), Year).Topics[0].Sentence);
        Assert.EndsWith(": alle kamen zurück.", FieldInsights.Abducted(Abductions((AbductionOutcome.Escaped, 3), (AbductionOutcome.Released, 4)), Year).Topics[0].Sentence);
    }

    private static ChartMatrix Hours(params (int Day, int Hour, int Count)[] set)
    {
        var cells = Enumerable.Range(0, 7).Select(_ => new int[24]).ToList();
        foreach (var (day, hour, count) in set)
        {
            cells[day][hour] = count;
        }
        return new(["Mo", "Di", "Mi", "Do", "Fr", "Sa", "So"], Enumerable.Range(0, 24).Select(h => $"{h:00}").ToList(), cells.Select(c => (IReadOnlyList<int>)c).ToList(), cells.Max(c => c.Max()));
    }

    [Fact]
    public void The_week_names_its_strongest_hour_its_quietest_day_and_the_dead_time()
    {
        // busy everywhere from 8 to 23 o'clock, Monday the least
        var hours = Hours([.. Enumerable.Range(0, 7).SelectMany(d => Enumerable.Range(8, 16).Select(h => (d, h, d == 0 ? 5 : 9))), (4, 20, 31)]);

        var topic = ActivityInsights.Build(new ActivityFigures(ChartGrid.Empty, ChartGrid.Empty, [], [], hours, [], ChartMatrix.Empty), Year).Topics[0];

        Assert.Equal("Am meisten los ist freitags gegen 20 Uhr, am wenigsten montags.", topic.Sentence);
        Assert.Equal("Zwischen 0 und 8 Uhr ist fast nichts los.", topic.Note);
        var drawn = topic.SceneOf(0).Data!;
        Assert.Equal("am meisten: 31, Freitag 20 Uhr", drawn["hoch"]);
        Assert.Equal("am wenigsten: 80, Montag", drawn["tief"]);
    }

    [Fact]
    public void Dead_time_may_run_over_midnight_or_be_missing()
    {
        Assert.Equal((22, 6), ActivityInsights.Idle(Hours([.. Enumerable.Range(6, 16).Select(h => (2, h, 10))])));
        Assert.Equal((0, 0), ActivityInsights.Idle(Hours([.. Enumerable.Range(0, 24).Select(h => (2, h, 10))])));
    }

    [Fact]
    public void The_days_end_with_the_quietest_one()
    {
        var first = new DateOnly(2026, 11, 2);
        var days = Enumerable.Range(0, 12).Select(i => new ChartDay(first.AddDays(i), i == 5 ? 1 : 10 + i)).ToList();

        var topic = ActivityInsights.Days("tage", "Tage", days, "Bearbeitungen", "Nichts.", day => $"Am {day}.");

        Assert.Equal(7, topic.Rows.Count);
        Assert.Equal(("1", "am ruhigsten"), (topic.Rows[^1].Figure, topic.Rows[^1].End));
        Assert.Equal("am meisten: 21 am 13. November", topic.SceneOf(0).Data!["hoch"]);
        Assert.Equal("am wenigsten: 1 am 7. November", topic.SceneOf(0).Data!["tief"]);
        // days nobody worked weigh more than the weakest one
        var gaps = ActivityInsights.Days("tage", "Tage", [days[0], days[^1]], "Bearbeitungen", "Nichts.", day => day);
        Assert.Equal("nichts: an zehn Tagen", gaps.SceneOf(0).Data!["tief"]);
    }

    [Fact]
    public void Scores_on_thin_knowledge_come_first()
    {
        IReadOnlyList<(string, IReadOnlyList<ChartPoint>)> clouds =
            [("Personen", [new ChartPoint(90, 80, "Sicher", "/personen/a"), new ChartPoint(20, 70, "Vage", "/personen/b")]), ("Fraktionen", [new ChartPoint(60, 30, "Mitte", "/fraktionen/c")])];
        var topic = ThreatInsights.Build(new ThreatFigures(ChartMatrix.Empty, ChartGrid.Empty, [], [], ChartGrid.Empty, ChartGrid.Empty, clouds), Year).Topic("datenlage");

        Assert.Equal("Ein hoher Wert steht auf dünner Datenlage.", topic.Sentence);
        Assert.Equal(["Vage", "Sicher", "Mitte"], topic.Rows.Select(r => r.Name));
        Assert.StartsWith("[[20,70,\"Vage\"]", topic.Stock);
    }

    [Fact]
    public void Movers_keep_their_direction_and_their_lock()
    {
        var topic = ThreatInsights.Build(new ThreatFigures(ChartMatrix.Empty, ChartGrid.Empty,
            [new ThreatMover("Faction", "f", "Muster", 40, 62, 22, true, "/fraktionen/f"), new ThreatMover("Person", "p", "Beispiel", 50, 44, -6, false, "/personen/p")],
            [], ChartGrid.Empty, ChartGrid.Empty, []), Year).Topic("bewegung");

        Assert.Equal("Muster stieg in 30 Tagen um 22 Punkte, so stark wie sonst niemand.", topic.Sentence);
        Assert.Equal([("+22", "Verschlusssache"), ("\u22126", "Person")], topic.Rows.Select(r => (r.Figure, r.End!)));
    }

    [Fact]
    public void Ties_count_once_and_moves_lose_the_mark_of_the_old_chart()
    {
        var kinds = new ChartMatrix(["Person", "Fraktion"], ["Person", "Fraktion"], [[2, 5], [5, 0]], 5);
        var moves = new ChartFlow(ClassificationDisplay.Name(Classification.ReviewCase), $"{ClassificationDisplay.Name(Classification.SuspicionCase)} ›", 3);
        var view = NetworkInsights.Build(new NetworkFigures(kinds, ChartGrid.Empty, ChartGrid.Empty, [], [moves]), Year);

        Assert.StartsWith("Sieben Verknüpfungen halten die Akten zusammen", view.Topics[0].Sentence);
        Assert.Equal(["7", "5"], view.Topics[0].Rows.Select(r => r.Figure));
        Assert.Equal($"{ClassificationDisplay.Name(Classification.ReviewCase)} zu {ClassificationDisplay.Name(Classification.SuspicionCase)}", view.Topic("wechsel").Rows[0].Name);
    }

    [Fact]
    public void Money_says_which_way_it_flows()
    {
        var cash = KasseStatistics.Empty with { TotalDeposits = 240_000, TotalWithdrawals = 180_000, SchwarzgeldBalance = -500 };
        var topic = MoneyInsights.Cash(cash, Year).Topics[0];

        Assert.Equal("In den letzten zwölf Monaten kamen 60.000\u00a0$ mehr rein, als rausgingen.", topic.Sentence);
        Assert.True(topic.Wide);
        // a debt is no level in the glass
        Assert.Contains("[\"Schwarzgeld\",0]", topic.SceneOf(0).ToAttribute());
    }

    [Fact]
    public void Hidden_figures_of_the_usage_stay_out_of_every_line_and_drawing()
    {
        var data = new UsageStatistics(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 27), new DateOnly(2026, 11, 1), false,
        [
            new UsageRow("a", "Oft", "Seiten", 4321, 60, 9), new UsageRow("b", "Selten", "Seiten", 777, 55, UsageRules.MinShownAgents - 1), new UsageRow("c", "Nie", "Suche", 0, 0, 0),
        ]);
        var view = OfficeInsights.Usage(data);
        var all = view.Topics.SelectMany(t => t.Scenes.Concat(t.Rows.Select(r => r.Scene!)).Select(s => (string?)s.ToAttribute()))
            .Concat(view.Topics.SelectMany(t => t.Rows.SelectMany(r => new[] { r.Figure, r.End, r.Preview!.ToAttribute() })))
            .Concat(view.Topics[0].All!.Rows.SelectMany(r => new[] { r.Status, r.Place, r.Scene.ToAttribute(), r.Preview.ToAttribute() }))
            .OfType<string>().ToList();

        Assert.DoesNotContain(all, text => text.Contains("777", StringComparison.Ordinal) || text.Contains("55", StringComparison.Ordinal));
        Assert.Equal(["Oft"], view.Topic("oft").Rows.Select(r => r.Name));
        // never used first
        Assert.Equal(["Nie", "Selten"], view.Topic("kaum").Rows.Select(r => r.Name));
    }

    [Theory]
    [InlineData(null, 100, null)]
    [InlineData(80, 100, "\u221220\u00a0%")]
    [InlineData(150, 100, "+50\u00a0%")]
    [InlineData(100, 0, null)]
    public void A_faster_build_is_a_minus(int? now, int? before, string? change) => Assert.Equal(change, OfficeInsights.Change(now, before));

    [Fact]
    public void An_unknown_time_is_left_out()
    {
        var row = new LoadTimeRow(LoadTimeKind.Page, "/personen", new LoadTimeFigures(4, 240, null, 90, 5.5, 60), null);
        var data = LoadTimeStatistics.Empty with { Rows = [row], Totals = new Dictionary<LoadTimeKind, (LoadTimeFigures, LoadTimeFigures?)> { [LoadTimeKind.Page] = (row.Figures, null) } };
        var topic = OfficeInsights.LoadTimes(data).Topics[0];

        Assert.Equal("Ein Seitenwechsel dauert meist 240\u00a0ms.", topic.Sentence);
        Assert.DoesNotContain(topic.Rows[0].Preview!.Facts, f => f.Label == "90 % unter");
        Assert.DoesNotContain("\u2013", topic.Rows[0].Preview!.ToAttribute());
    }
}
