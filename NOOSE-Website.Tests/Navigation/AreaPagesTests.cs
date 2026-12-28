using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using NOOSE_Website.Authorization;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Navigation;

namespace NOOSE_Website.Tests.Navigation;

/// <summary>Who gets which page of cash, funding, food, absences, accounts and tickets, held against the real policies.</summary>
public sealed class AreaPagesTests
{
    private static readonly IAuthorizationService Authorization = new ServiceCollection()
        .AddLogging().AddNooseAuthorization().BuildServiceProvider().GetRequiredService<IAuthorizationService>();

    private static ClaimsPrincipal Trainee => ClaimsPrincipalBuilder.Agent("neu").WithRank(Rank.Trainee).AsDivision(Division.Id).Build();
    private static ClaimsPrincipal Approver => ClaimsPrincipalBuilder.Agent("ssa").WithRank(Rank.SeniorSpecialAgent).AsDivision(Division.Id).Build();
    private static ClaimsPrincipal Leader => ClaimsPrincipalBuilder.Agent("chef").WithRank(Rank.Director).AsDivision(Division.Id).Build();
    private static ClaimsPrincipal Supervision => ClaimsPrincipalBuilder.Agent("aufsicht").WithRank(Rank.SpecialAgent).AsTeamLead().Build();
    private static ClaimsPrincipal Partner => ClaimsPrincipalBuilder.Agent("lspd").AsPartner(PartnerAgency.LSPD, PartnerRank.Chief).Build();

    private static ClaimsPrincipal Viewer(string name) => name switch
    {
        nameof(Trainee) => Trainee,
        nameof(Approver) => Approver,
        nameof(Leader) => Leader,
        nameof(Supervision) => Supervision,
        _ => Partner,
    };

    private static AreaPages Area(string address) => address switch
    {
        "/kasse" => AreaPages.Cash,
        "/finanzierungen" => AreaPages.Financing,
        "/verpflegung" => AreaPages.Food,
        "/admin/agenten" => AreaPages.Accounts,
        "/tickets" => AreaPages.Tickets,
        _ => AreaPages.Absences,
    };

    [Theory]
    [InlineData("/kasse")]
    [InlineData("/finanzierungen")]
    [InlineData("/verpflegung")]
    [InlineData("/abmeldungen")]
    [InlineData("/admin/agenten")]
    [InlineData("/tickets")]
    public async Task The_side_list_and_the_policy_map_give_the_same_answer(string address)
    {
        var area = Area(address);
        Assert.Equal(area.Tabs.Order(StringComparer.Ordinal), MergedPageSections.BySiblings[address].Order(StringComparer.Ordinal));

        foreach (var viewer in new[] { Trainee, Approver, Leader, Supervision })
        {
            foreach (var tab in area.Tabs)
            {
                var policy = SectionPolicies.For(address, tab);
                var open = policy is null || (await Authorization.AuthorizeAsync(viewer, policy)).Succeeded;
                // supervision has neither budget nor limit
                if (tab == AreaPages.Mine && address != "/abmeldungen")
                {
                    open = open && !viewer.IsTeamLead();
                }
                Assert.True(open == area.Offered(tab, viewer), $"{address}?tab={tab} for {viewer.GetAgentId()}");
            }
        }
    }

    [Theory]
    [InlineData("/kasse", nameof(Trainee), "schwarzgeld,gruengeld,kopfgeld")]
    [InlineData("/kasse", nameof(Approver), "schwarzgeld,gruengeld,kopfgeld")]
    [InlineData("/kasse", nameof(Leader), "schwarzgeld,gruengeld,kopfgeld,vorlagen,statistik,papierkorb")]
    [InlineData("/kasse", nameof(Supervision), "schwarzgeld,gruengeld,kopfgeld,vorlagen,statistik,papierkorb")]
    [InlineData("/finanzierungen", nameof(Trainee), "meine,katalog")]
    [InlineData("/finanzierungen", nameof(Leader), "meine,alle,katalog,budgets,statistik,papierkorb")]
    [InlineData("/finanzierungen", nameof(Supervision), "alle,katalog,budgets,statistik,papierkorb")]
    [InlineData("/verpflegung", nameof(Trainee), "meine,katalog")]
    [InlineData("/verpflegung", nameof(Supervision), "alle,katalog,limits,statistik,papierkorb")]
    [InlineData("/abmeldungen", nameof(Trainee), "team,meine")]
    [InlineData("/abmeldungen", nameof(Leader), "team,meine,uebersicht,anwesenheit,papierkorb")]
    [InlineData("/tickets", nameof(Trainee), "beteiligt")]
    [InlineData("/tickets", nameof(Approver), "beteiligt")]
    [InlineData("/tickets", nameof(Leader), "antwort,offen,bearbeitung,wartet,geschlossen,beteiligt")]
    [InlineData("/tickets", nameof(Supervision), "antwort,offen,bearbeitung,wartet,geschlossen,beteiligt")]
    [InlineData("/admin/agenten", nameof(Leader), "aktiv,gesperrt,teamleitung,partner,gekuendigt")]
    [InlineData("/admin/agenten", nameof(Supervision), "aktiv,gesperrt,teamleitung,partner,gekuendigt")]
    public void The_side_list_holds_what_the_viewer_may_open(string address, string viewer, string tabs)
        => Assert.Equal(tabs.Split(','), Area(address).Links(string.Empty, Viewer(viewer)).Select(l => l.Slug));

    [Theory]
    [InlineData("/kasse")]
    [InlineData("/finanzierungen")]
    [InlineData("/verpflegung")]
    [InlineData("/abmeldungen")]
    [InlineData("/admin/agenten")]
    [InlineData("/tickets")]
    public void A_partner_gets_no_page_at_all(string address)
    {
        var area = Area(address);

        Assert.Empty(area.Links(string.Empty, Partner));
        Assert.All(area.Tabs, tab => Assert.False(area.Offered(tab, Partner)));
        Assert.All(area.Tabs, tab => Assert.Null(area.Elsewhere(tab, Partner)));
    }

    [Fact]
    public void A_page_without_right_is_not_reachable_by_address()
    {
        Assert.Equal(AreaPages.GreenCash, AreaPages.Cash.Known(AreaPages.Templates, Trainee));
        Assert.Equal(AreaPages.Mine, AreaPages.Financing.Known(AreaPages.Everyone, Approver));
        Assert.Equal(AreaPages.Mine, AreaPages.Food.Known(AreaPages.Limits, Trainee));
        Assert.Equal(AreaPages.Team, AreaPages.Absences.Known(AreaPages.Filed, Trainee));
        Assert.Equal(AreaPages.Team, AreaPages.Absences.Known(AreaPages.Attendance, Trainee));
        // without the desk only the own tickets
        Assert.Equal("beteiligt", AreaPages.Tickets.Known("offen", Trainee));
        Assert.Equal("beteiligt", AreaPages.Tickets.Known(null, Approver));
        // the pages of other areas neither
        Assert.Null(AreaPages.Cash.Elsewhere(AreaPages.Trash, Trainee));
        Assert.Equal(AreaPages.GreenCash, AreaPages.Cash.Known(AreaPages.Trash, Leader));
        Assert.Equal("/papierkorb?tab=kasse-buchungen", AreaPages.Cash.Elsewhere(AreaPages.Trash, Leader));
        Assert.Equal("/statistik?tab=finanzierung", AreaPages.Financing.Elsewhere(AreaPages.Statistics, Leader));
    }

    [Fact]
    public void The_first_page_needs_no_value_and_supervision_starts_at_all_requests()
    {
        Assert.Equal("/kasse", AreaPages.Cash.Of(AreaPages.GreenCash));
        Assert.Equal("/kasse?tab=schwarzgeld", AreaPages.Cash.Of(AreaPages.BlackCash));
        Assert.Equal(AreaPages.Mine, AreaPages.Financing.Known(null, Leader));
        Assert.Equal(AreaPages.Everyone, AreaPages.Financing.Known(null, Supervision));
        Assert.Equal(AreaPages.Everyone, AreaPages.Food.Known("meine", Supervision));
        Assert.Equal(AreaPages.Team, AreaPages.Absences.Known("gibt-es-nicht", Leader));
    }
}
