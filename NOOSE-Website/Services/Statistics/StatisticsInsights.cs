using System.Security.Claims;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Models.Analysis;
using NOOSE_Website.Models.Statistics;

namespace NOOSE_Website.Services.Statistics;

/// <summary>The build whose load times show and the one they are compared with; null for all and for none.</summary>
public sealed record BuildChoice(string? Build = null, string? Compare = null);

/// <summary>A page of the statistics with what only its actions need.</summary>
public sealed record StatisticsInsight(InsightView View, IReadOnlyList<LoadTimeBuild> Builds, IReadOnlyList<SituationReportHead> Reports);

/// <summary>Reads the figures of one page of the statistics and puts them into words and drawings.</summary>
/// <remarks>Counts nothing itself: every figure comes from the service that guards it.</remarks>
public interface IStatisticsInsights
{
    /// <param name="tab">A page the viewer was let through to, see <see cref="AnalysisPages.OpenAsync"/>.</param>
    Task<StatisticsInsight> GetAsync(string tab, ClaimsPrincipal actor, StatisticsScope scope, BuildChoice builds, CancellationToken cancellationToken = default);
}

/// <inheritdoc cref="IStatisticsInsights" />
public sealed class StatisticsInsights(
    IDashboardService dashboard,
    IInventoryStatisticsService inventory,
    IThreatStatisticsService threat,
    IThreatTrendService trend,
    IActivityStatisticsService activity,
    IThroughputStatisticsService throughput,
    INetworkStatisticsService network,
    IAbductionStatisticsService abductions,
    IDrugRouteStatisticsService routes,
    IKasseStatisticsService cash,
    IFinancingStatisticsService financing,
    IFoodStatisticsService food,
    IWorkforceStatisticsService workforce,
    IUsageStatisticsService usage,
    ILoadTimeStatisticsService loadTimes,
    ISituationReportService reports) : IStatisticsInsights
{
    public async Task<StatisticsInsight> GetAsync(string tab, ClaimsPrincipal actor, StatisticsScope scope, BuildChoice builds,
        CancellationToken cancellationToken = default)
    {
        var period = new PeriodWords(scope, DateTime.UtcNow);
        switch (tab)
        {
            case AnalysisPages.LoadTimes:
                var times = await loadTimes.GetAsync(actor, scope, builds.Build, builds.Compare, cancellationToken);
                return new(OfficeInsights.LoadTimes(times), times.Builds, []);
            case AnalysisPages.Reports:
                // these reports are whole figures, so the archive asks for the right itself
                Permission.RequireClassifiedRead(actor);
                var archive = await reports.GetArchiveAsync(cancellationToken);
                return new(OfficeInsights.Reports(archive), [], archive);
            default:
                return new(await ViewAsync(tab, actor, scope, period, cancellationToken), [], []);
        }
    }

    private async Task<InsightView> ViewAsync(string tab, ClaimsPrincipal actor, StatisticsScope scope, PeriodWords period, CancellationToken token)
        => tab switch
        {
            AnalysisPages.Inventory => RecordInsights.Inventory(
                await inventory.GetClassificationAsync(scope, token), await inventory.GetHazardComparisonAsync(scope, token),
                await inventory.GetLifeStatusAsync(scope, token), await inventory.GetCaseFunnelAsync(scope, token),
                await inventory.GetMeasureOutcomeTrendAsync(scope, token), await inventory.GetRecencyAsync(scope, token), period),
            AnalysisPages.Activity => ActivityInsights.Build(await ActivityAsync(actor, scope, token), period),
            AnalysisPages.Threat => ThreatInsights.Build(new ThreatFigures(
                await threat.GetBandOverTimeAsync(scope, nameof(Faction), token), await threat.GetScoreHistogramAsync(scope, token),
                await trend.GetTopMoversAsync(actor, cancellationToken: token), await trend.GetFactionRaceAsync(actor, cancellationToken: token),
                await threat.GetComponentProfilesAsync(scope, nameof(Faction), cancellationToken: token),
                await threat.GetComponentProfilesAsync(scope, nameof(Person), cancellationToken: token),
                await threat.GetScoreVsConfidenceAsync(scope, token)), period),
            AnalysisPages.Abductions => FieldInsights.Abducted(await abductions.GetAsync(scope, token), period),
            AnalysisPages.Network => NetworkInsights.Build(new NetworkFigures(
                await network.GetTypeCrossTabAsync(scope, token), await network.GetRelationTypesAsync(scope, token),
                await network.GetLinkKindTrendAsync(scope, token), await network.GetFactionTilesAsync(scope, token),
                await network.GetClassificationFlowsAsync(scope, token)), period),
            AnalysisPages.Routes => FieldInsights.Roads(await routes.GetAsync(scope, token), period),
            AnalysisPages.Cash => MoneyInsights.Cash(await LeadershipAsync(actor, () => cash.GetAsync(scope, token)), period),
            AnalysisPages.Financing => MoneyInsights.Grants(await LeadershipAsync(actor, () => financing.GetAsync(scope, token)), period),
            AnalysisPages.Food => MoneyInsights.Meals(await LeadershipAsync(actor, () => food.GetAsync(scope, token)), period),
            AnalysisPages.Office => OfficeInsights.Office(new OfficeFigures(
                await workforce.GetRankPyramidAsync(actor, scope, token), await workforce.GetPromotionTrendAsync(actor, scope, token),
                await workforce.GetWorkloadAsync(actor, scope, token), await workforce.GetMissedMeetingsAsync(actor, scope, token),
                await workforce.GetAbsenceCalendarAsync(actor, scope, token), await workforce.GetRecruitingFunnelAsync(actor, scope, token)), period),
            AnalysisPages.Usage => OfficeInsights.Usage(await usage.GetAsync(actor, scope, token)),
            _ => RecordInsights.Overview(
                await dashboard.GetMetricsAsync(scope.Viewer, cancellationToken: token), await threat.GetHeadlineAsync(scope, token),
                await threat.GetScoreHistogramAsync(scope, token), await inventory.GetGrowthAsync(scope, token),
                await inventory.GetRecencyAsync(scope, token), period),
        };

    // the log parts are the leadership's; nobody else even asks for them
    private async Task<ActivityFigures> ActivityAsync(ClaimsPrincipal actor, StatisticsScope scope, CancellationToken token)
    {
        var figures = new ActivityFigures(await throughput.GetCaptureVersusMeasuresAsync(scope, token), await throughput.GetOpenedVersusClosedAsync(scope, token),
            await throughput.GetCaseCycleTimeAsync(scope, token), await throughput.GetFollowupPunctualityAsync(scope, token));
        return actor.IsLeadership()
            ? figures with
            {
                WeekHours = await activity.GetWeekdayHourAsync(actor, scope, token),
                Days = await activity.GetDailyDensityAsync(actor, scope, token),
                // holds the figures per kind as well, with the kinds nobody touched
                Kinds = await activity.GetCaptureGapsAsync(actor, scope, token),
            }
            : figures;
    }

    // these services carry no guard of their own
    private static Task<T> LeadershipAsync<T>(ClaimsPrincipal actor, Func<Task<T>> read)
    {
        Permission.RequireClassifiedRead(actor);
        return read();
    }
}
