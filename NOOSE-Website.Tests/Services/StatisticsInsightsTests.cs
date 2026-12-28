using System.Security.Claims;
using NOOSE_Website.Models.Analysis;
using NOOSE_Website.Models.Dashboard;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Statistics;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Statistics;
using NSubstitute;

namespace NOOSE_Website.Tests.Services;

/// <summary>Each page of the statistics asks its own services only, and no log or money without the right.</summary>
public class StatisticsInsightsTests
{
    private readonly IDashboardService _dashboard = Substitute.For<IDashboardService>();
    private readonly IInventoryStatisticsService _inventory = Substitute.For<IInventoryStatisticsService>();
    private readonly IThreatStatisticsService _threat = Substitute.For<IThreatStatisticsService>();
    private readonly IThreatTrendService _trend = Substitute.For<IThreatTrendService>();
    private readonly IActivityStatisticsService _activity = Substitute.For<IActivityStatisticsService>();
    private readonly IThroughputStatisticsService _throughput = Substitute.For<IThroughputStatisticsService>();
    private readonly IKasseStatisticsService _cash = Substitute.For<IKasseStatisticsService>();
    private readonly IFinancingStatisticsService _financing = Substitute.For<IFinancingStatisticsService>();
    private readonly IFoodStatisticsService _food = Substitute.For<IFoodStatisticsService>();
    private readonly ISituationReportService _reports = Substitute.For<ISituationReportService>();

    public StatisticsInsightsTests()
    {
        _throughput.GetCaptureVersusMeasuresAsync(default!).ReturnsForAnyArgs(ChartGrid.Empty);
        _throughput.GetOpenedVersusClosedAsync(default!).ReturnsForAnyArgs(ChartGrid.Empty);
        _throughput.GetCaseCycleTimeAsync(default!).ReturnsForAnyArgs(new List<ChartBucket>());
        _throughput.GetFollowupPunctualityAsync(default!).ReturnsForAnyArgs(new List<ChartRatio>());
        _activity.GetWeekdayHourAsync(default!, default!).ReturnsForAnyArgs(ChartMatrix.Empty);
        _activity.GetDailyDensityAsync(default!, default!).ReturnsForAnyArgs(new List<ChartDay>());
        _activity.GetCaptureGapsAsync(default!, default!).ReturnsForAnyArgs(ChartMatrix.Empty);
        _cash.GetAsync(default!).ReturnsForAnyArgs(KasseStatistics.Empty);
        _financing.GetAsync(default!).ReturnsForAnyArgs(FinancingStatistics.Empty);
        _food.GetAsync(default!).ReturnsForAnyArgs(FoodStatistics.Empty);
        _reports.GetArchiveAsync().ReturnsForAnyArgs(new List<SituationReportHead>());
        _dashboard.GetMetricsAsync(default).ReturnsForAnyArgs(new DashboardMetrics(0, 0, 0, 0, 0, 0, 0));
        _threat.GetHeadlineAsync(default!).ReturnsForAnyArgs(new ThreatHeadline(0, 0, 0, 0, 0));
        _threat.GetScoreHistogramAsync(default!).ReturnsForAnyArgs(ChartGrid.Empty);
        _inventory.GetGrowthAsync(default!).ReturnsForAnyArgs(ChartGrid.Empty);
        _inventory.GetRecencyAsync(default!).ReturnsForAnyArgs(new List<ChartRatio>());
    }

    private Task<StatisticsInsight> ReadAsync(string tab, ClaimsPrincipal user, StatisticsScope? scope = null)
        => new StatisticsInsights(_dashboard, _inventory, _threat, _trend, _activity, _throughput, Substitute.For<INetworkStatisticsService>(),
                Substitute.For<IAbductionStatisticsService>(), Substitute.For<IDrugRouteStatisticsService>(), _cash, _financing, _food, Substitute.For<IWorkforceStatisticsService>(),
                Substitute.For<IUsageStatisticsService>(), Substitute.For<ILoadTimeStatisticsService>(), _reports)
            .GetAsync(tab, user, scope ?? StatisticsScope.For(ViewerScope.From(user), StatisticsRange.Months12), new BuildChoice());

    private static ClaimsPrincipal Agent() => ClaimsPrincipalBuilder.Agent("agent").WithRank(Rank.SpecialAgent).Build();

    private static ClaimsPrincipal Leader() => ClaimsPrincipalBuilder.Agent("lead").WithRank(Rank.Director).Build();

    [Fact]
    public async Task The_log_is_never_asked_for_an_agent_without_leadership()
    {
        var page = await ReadAsync(AnalysisPages.Activity, Agent());

        Assert.Empty(_activity.ReceivedCalls());
        Assert.DoesNotContain(page.View.Topics, t => t.Key is "woche" or "tage" or "arten");
    }

    [Fact]
    public async Task The_leadership_gets_the_parts_from_the_log()
    {
        var page = await ReadAsync(AnalysisPages.Activity, Leader());

        // the figures per kind are part of the gaps
        Assert.Equal(3, _activity.ReceivedCalls().Count());
        Assert.Equal("woche", page.View.Topics[0].Key);
    }

    [Theory]
    [InlineData(AnalysisPages.Cash)]
    [InlineData(AnalysisPages.Financing)]
    [InlineData(AnalysisPages.Food)]
    [InlineData(AnalysisPages.Reports)]
    public async Task Services_without_a_guard_are_not_even_asked(string tab)
    {
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => ReadAsync(tab, Agent()));

        Assert.Empty(_cash.ReceivedCalls().Concat(_financing.ReceivedCalls()).Concat(_food.ReceivedCalls()).Concat(_reports.ReceivedCalls()));
        await ReadAsync(tab, Leader());
        Assert.Single(_cash.ReceivedCalls().Concat(_financing.ReceivedCalls()).Concat(_food.ReceivedCalls()).Concat(_reports.ReceivedCalls()));
    }

    [Fact]
    public async Task The_overview_hands_on_the_scope_it_was_given()
    {
        var user = Leader();
        // the switch is off
        var scope = StatisticsScope.For(ViewerScope.From(user), StatisticsRange.Days90, includeRestricted: false);

        await ReadAsync(AnalysisPages.Overview, user, scope);

        await _dashboard.Received(1).GetMetricsAsync(scope.Viewer, Arg.Any<Task<PersonalRequestCounts>?>(), Arg.Any<CancellationToken>());
        await _inventory.Received(1).GetGrowthAsync(scope, Arg.Any<CancellationToken>());
        await _threat.Received(1).GetHeadlineAsync(scope, Arg.Any<CancellationToken>());
        Assert.False(scope.Clearance.SeesRestricted);
    }
}
