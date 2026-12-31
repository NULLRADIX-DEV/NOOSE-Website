using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using NOOSE_Website.Authorization;
using NOOSE_Website.Models.Analysis;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Statistics;
using NOOSE_Website.Navigation;

namespace NOOSE_Website.Tests.Navigation;

/// <summary>Which pages of statistics and evidence log a viewer gets, on the real policies.</summary>
public class AnalysisPagesTests
{
    private static readonly IAuthorizationService Authorization = new ServiceCollection()
        .AddLogging().AddNooseAuthorization().BuildServiceProvider().GetRequiredService<IAuthorizationService>();

    private static Task<IReadOnlySet<string>> OpenAsync(string route, ClaimsPrincipal user)
        => AnalysisPages.OpenAsync(route, async policy => (await Authorization.AuthorizeAsync(user, policy)).Succeeded);

    private static readonly ClaimsPrincipal Agent = ClaimsPrincipalBuilder.Agent("agent").WithRank(Rank.SpecialAgent).Build();
    private static readonly ClaimsPrincipal Leader = ClaimsPrincipalBuilder.Agent("lead").WithRank(Rank.Director).Build();
    private static readonly ClaimsPrincipal Supervision = ClaimsPrincipalBuilder.Agent("aufsicht").WithRank(Rank.Director).AsTeamLead().Build();
    private static readonly ClaimsPrincipal Admin = ClaimsPrincipalBuilder.Agent("admin").WithRank(Rank.Director).AsAdmin().Build();

    [Theory]
    [InlineData(AnalysisPages.Statistics)]
    [InlineData(AnalysisPages.Evidence)]
    public void The_pages_are_the_known_sections_in_their_order(string route)
    {
        Assert.Equal(MergedPageSections.Known[route], AnalysisPages.Tabs(route));
        Assert.DoesNotContain(route, MergedPageSections.ByRoute.Keys);
        // one name everywhere
        Assert.Equal(FeedbackPageTabs.TabsFor(route).Select(t => (t.Slug, t.Label)), AnalysisPages.Tabs(route).Select(t => (t, AnalysisPages.Label(route, t))));
    }

    [Fact]
    public async Task An_agent_without_leadership_gets_the_open_pages_only()
    {
        Assert.Equal(["aktivitaet", "bedrohung", "bestand", "entfuehrungen", "netzwerk", "routen", "ueberblick"], (await OpenAsync(AnalysisPages.Statistics, Agent)).Order());
        Assert.Equal(["chronik"], await OpenAsync(AnalysisPages.Evidence, Agent));
    }

    [Fact]
    public async Task The_supervision_reads_the_logs_but_not_the_counter_intelligence()
        => Assert.Equal(["aenderungen", "chronik", "zugriffe"], (await OpenAsync(AnalysisPages.Evidence, Supervision)).Order());

    [Fact]
    public async Task The_leadership_gets_the_counter_intelligence_and_only_admins_the_counters()
    {
        Assert.Equal(AnalysisPages.Tabs(AnalysisPages.Evidence).Order(), (await OpenAsync(AnalysisPages.Evidence, Leader)).Order());

        var leader = await OpenAsync(AnalysisPages.Statistics, Leader);
        Assert.Contains(AnalysisPages.Office, leader);
        Assert.DoesNotContain(AnalysisPages.Usage, leader);
        Assert.DoesNotContain(AnalysisPages.LoadTimes, leader);
        Assert.Equal(AnalysisPages.Tabs(AnalysisPages.Statistics).Order(), (await OpenAsync(AnalysisPages.Statistics, Admin)).Order());
    }

    [Fact]
    public async Task A_closed_page_falls_back_and_has_no_link()
    {
        var open = await OpenAsync(AnalysisPages.Evidence, Agent);

        Assert.Equal(AnalysisPages.Chronicle, AnalysisPages.Known(AnalysisPages.Evidence, AnalysisPages.Rules, open));
        Assert.Equal(AnalysisPages.Chronicle, AnalysisPages.Known(AnalysisPages.Evidence, "gibtsnicht", open));
        var link = Assert.Single(Assert.Single(AnalysisPages.Blocks(AnalysisPages.Evidence, AnalysisPages.Chronicle, open)).Links);
        Assert.Equal(("/nachweis", true), (link.Href, link.Current));
    }

    [Fact]
    public async Task The_links_carry_the_period_and_the_switch()
    {
        var blocks = AnalysisPages.Blocks(AnalysisPages.Statistics, AnalysisPages.Overview, await OpenAsync(AnalysisPages.Statistics, Agent),
            AnalysisPages.Slice(StatisticsRange.Days90, includeRestricted: false));

        Assert.Equal(["/statistik?range=90d&vs=0", "/statistik?tab=bestand&range=90d&vs=0"], blocks.SelectMany(b => b.Links).Take(2).Select(l => l.Href));
        Assert.Equal("/statistik", AnalysisPages.Address(AnalysisPages.Statistics, AnalysisPages.Overview, AnalysisPages.Slice(StatisticsRange.Months12, true)));
    }

    [Fact]
    public async Task The_evidence_log_keeps_its_groups()
        => Assert.Equal(new string?[] { null, "Protokoll", "Gegenaufklärung" },
            AnalysisPages.Blocks(AnalysisPages.Evidence, AnalysisPages.Chronicle, await OpenAsync(AnalysisPages.Evidence, Leader)).Select(b => b.Title));

    [Theory]
    [InlineData("statistik")]
    [InlineData("nachweis")]
    [InlineData("ermittlungshinweise")]
    public void A_partner_never_gets_in(string path)
        => Assert.True(PartnerRoutes.IsBlocked(path, PartnerFeature.None, null));
}
