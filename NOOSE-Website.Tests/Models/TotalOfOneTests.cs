using System.Runtime.CompilerServices;
using NOOSE_Website.Data.Entities.Personnel;
using NOOSE_Website.Models.Administration;
using NOOSE_Website.Models.Analysis;
using NOOSE_Website.Models.CounterIntel;
using NOOSE_Website.Models.Dashboard;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Feedback;
using NOOSE_Website.Models.Own;
using NOOSE_Website.Models.Personnel;
using NOOSE_Website.Models.Statistics;
using NOOSE_Website.Models.Workspace;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Statistics;

namespace NOOSE_Website.Tests.Models;

/// <summary>A total of one is said in words of its own.</summary>
public sealed class TotalOfOneTests
{
    private static readonly DateTime Now = new(2026, 12, 27, 12, 0, 0, DateTimeKind.Utc);
    private static readonly PeriodWords Year = new(new StatisticsScope(default, StatisticsRange.Months12), Now);

    private static ChartGrid Grid(IReadOnlyList<string> labels, params (string Name, double[] Values)[] series)
        => new(labels, series.Select(s => new ChartSeriesData(s.Name, s.Values)).ToList());

    [Theory]
    [InlineData(DisciplinaryStatus.Decided, "Das einzige Verfahren endete mit einer Verfügung.")]
    [InlineData(DisciplinaryStatus.Discontinued, "Das einzige Verfahren wurde eingestellt.")]
    public void One_closed_proceeding(DisciplinaryStatus status, string sentence)
        => Assert.Equal(sentence, WorkspaceRows.ProceedingSentence(
            [new DisciplinaryRow("d1", "DV-1", "a1", "Marder", status, false, false, Now, Now, null)], closed: true));

    [Theory]
    [InlineData(FeedbackStatus.Done, "Die einzige Meldung ist umgesetzt.")]
    [InlineData(FeedbackStatus.New, "Die einzige Meldung ist noch neu.")]
    public void One_report(FeedbackStatus status, string sentence)
        => Assert.Equal(sentence, ReportRows.Sentence(
            [new FeedbackRow("f1", default, status, null, null, "Text", "a1", "Marder", Now, null, null, null)], own: false));

    [Theory]
    [InlineData(1, "Der einzige aktive Agent fällt auf.")]
    [InlineData(0, "Der einzige aktive Agent fällt nicht auf.")]
    public void One_active_agent(int flagged, string sentence)
    {
        IReadOnlyList<InsiderFlag> flags = flagged == 0 ? [] : [new InsiderFlag("a1", "Marder", "Regel", "Zu viel.", 1, null)];
        var view = CounterIntelInsights.Situation(new CounterIntelOverview(3, 1, 2, 0, 30), new CounterIntelHeatmap([], 0), flags);

        Assert.Equal(sentence, view.Topic("lage").Sentence);
    }

    [Fact]
    public void One_open_request_for_money()
    {
        var view = MoneyInsights.Grants(FinancingStatistics.Empty with { RequestCount = 1, OpenCount = 1 }, Year);

        Assert.StartsWith("Der einzige Antrag wartet noch.", view.Topic("antraege").Sentence);
    }

    [Fact]
    public void One_open_request_for_a_meal()
    {
        var view = MoneyInsights.Meals(FoodStatistics.Empty with { RequestCount = 1, OpenCount = 1, ByStatus = [new("Offen", 1)] }, Year);

        Assert.StartsWith("Die einzige Anforderung wartet noch.", view.Topic("anforderungen").Sentence);
    }

    [Theory]
    [InlineData(1, "Der einzige Antrag wurde angenommen.")]
    [InlineData(0, "Der einzige Antrag wurde nicht angenommen.")]
    public void One_person_and_one_request_in_a_report(int approved, string requests)
    {
        var report = new StatisticsReport(new DashboardMetrics(1, 0, 0, 0, 0, 0, 0), [new("Prüffall", 1)], [], [], [], [], [], [], [], []);
        var money = new FinancingReport(0m, 0m, 1, approved, 1 - approved, [], []);
        var chapters = ReportInsights.Chapters(new SituationReportDisplay("r1", "Lagebericht November 2026", Now, null, report, money), partner: false);

        Assert.Equal("Die einzige Person stand auf „Prüffall“.", chapters[1].View.Topic("einstufung").Sentence);
        Assert.Equal(requests, chapters[4].View.Topic("antraege").Sentence);
    }

    [Theory]
    [InlineData(1, "Die einzige bewertete Akte liegt bei 50 Punkten oder mehr.", "Die einzige Akte wurde zu lange nicht angefasst.", 0)]
    [InlineData(0, "Die einzige bewertete Akte liegt unter 50 Punkten.", "Die einzige Akte ist aktuell.", 1)]
    public void One_rated_record(int high, string danger, string age, int fresh)
    {
        var view = RecordInsights.Overview(new DashboardMetrics(1, 0, 0, 0, 0, 0, 0), new ThreatHeadline(1, high, 0, 10, 50),
            Grid(["0", "10", "20", "30", "40", "50", "60", "70", "80", "90"], ("Personen", [0, 0, 0, 0, 0, 1, 0, 0, 0, 0])), ChartGrid.Empty, [new ChartRatio("Personen", fresh, 1, null)], Year);

        Assert.Equal(danger, view.Topic("gefahr").Sentence);
        Assert.Equal(age, view.Topic("aktualitaet").Sentence);
    }

    [Fact]
    public void One_person_one_hazard_and_one_case()
    {
        var view = RecordInsights.Inventory(Grid(["Prüffall"], ("Personen", [1])), Grid(["Hoch"], ("Personen", [1]), ("Fraktionen", [0])), [],
            Grid(["Offen", "In Bearbeitung", "Ruht", "Abgeschlossen", "Archiviert"], ("Vorgänge", [1, 0, 0, 0, 0])), ChartGrid.Empty, [], Year);

        Assert.Equal("Die einzige Person steht auf „Prüffall“.", view.Topic("einstufung").Sentence);
        Assert.Equal("Die einzige Akte ist hoch oder kritisch bewertet.", view.Topic("gefaehrdung").Sentence);
        Assert.Equal("Der einzige Vorgang ist noch nicht abgeschlossen.", view.Topic("vorgaenge").Sentence);
    }

    [Fact]
    public void One_finished_case_and_one_reminder()
    {
        var view = ActivityInsights.Build(new ActivityFigures(ChartGrid.Empty, ChartGrid.Empty, [new ChartBucket("0-1", 0, 1, 1)],
            [new ChartRatio("Pünktlich", 0, 0, null), new ChartRatio("Erledigt", 0, 1, null), new ChartRatio("Überfällig", 0, 1, null)]), Year);

        Assert.Equal("Der einzige Vorgang war nach einer Woche fertig.", view.Topic("dauer").Sentence);
        Assert.Equal("Der einzige Reminder ist nicht offen und überfällig.", view.Topic("wiedervorlagen").Sentence);
    }

    [Fact]
    public void One_rated_faction()
    {
        var bands = new ChartMatrix(["Keine", "Niedrig", "Mittel", "Hoch", "Kritisch"], Year.Labels,
            Enumerable.Range(0, 5).Select(level => (IReadOnlyList<int>)Year.Labels.Select((_, i) => level == 3 && i == 10 ? 1 : 0).ToList()).ToList(), 1);
        var view = ThreatInsights.Build(new ThreatFigures(bands, ChartGrid.Empty, [], [], ChartGrid.Empty, ChartGrid.Empty, []), Year);

        Assert.Equal("Die einzige Fraktion steht auf Hoch oder Kritisch.", view.Topic("verlauf").Sentence);
    }

    [Theory]
    [InlineData(null, "Das einzige Modul ist noch nicht geschafft.")]
    [InlineData("c1", "Das einzige Modul ist geschafft.")]
    public void One_training_module(string? completion, string sentence)
        => Assert.Equal(sentence, StaffEntries.Training([new AgentModuleStatus(new TrainingModule { Id = "m1", Name = "Funk" }, completion, null, null, null)], null));

    [Fact]
    public void One_function_hardly_used()
    {
        var view = OfficeInsights.Usage(UsageStatistics.Empty with { Rows = [new UsageRow("a", "Suche", "Seiten", 0, 0, 0)] });

        Assert.Equal("Die einzige Funktion findet kaum jemand oder niemand.", view.Topic("kaum").Sentence);
    }

    [Fact]
    public void One_agent_to_evaluate()
        => Assert.Contains("rows.Count == 1 ? \"Der einzige Agent\"", File.ReadAllText(Path.Combine(Web(), "Components/Workspace/Nr/EvaluationList.razor")));

    private static string Web([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website"));
}
