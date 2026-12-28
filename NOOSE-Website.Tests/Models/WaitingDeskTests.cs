using System.Security.Claims;
using NOOSE_Website.Data.Entities;
using NOOSE_Website.Data.Entities.Personnel;
using NOOSE_Website.Data.Entities.Requests;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.LeadDesk;
using NOOSE_Website.Models.Public;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Models;

/// <summary>The approvals as a queue: order, words and who gets no answer buttons.</summary>
public sealed class WaitingDeskTests
{
    private static readonly DateTime Now = new(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc);

    private static ClaimsPrincipal Director => ClaimsPrincipalBuilder.Agent("chef").WithRank(Rank.Director).AsDivision(Division.Id).Build();
    private static ClaimsPrincipal DeputyChief => ClaimsPrincipalBuilder.Agent("dsc").WithRank(Rank.DeputySectionChief).AsDivision(Division.Id).Build();
    private static ClaimsPrincipal Supervision => ClaimsPrincipalBuilder.Agent("aufsicht").WithRank(Rank.Director).AsTeamLead().Build();
    private static ClaimsPrincipal Demo => ClaimsPrincipalBuilder.Agent("demo").WithRank(Rank.Director).AsHrb().AsDemo().Build();

    private static Agent Pending(string id, int hoursAgo) => new()
    {
        Id = id, DiscordId = id, DiscordUsername = id, Status = AgentStatus.Pending, RegisteredAt = Now.AddHours(-hoursAgo),
    };

    private static Request Upgrade(string name, int daysAgo) => new()
    {
        Id = $"r-{name}", TargetType = "Person", TargetId = "p1", TargetDesignation = name, TargetClassification = Classification.SecuredStateThreatening,
        RequesterName = "Luchs", CreatedAt = Now.AddDays(-daysAgo),
    };

    [Fact]
    public void The_kind_that_waits_longest_comes_first_and_inside_it_the_oldest()
    {
        var items = WaitingDesk.Build(new WaitingStock { Accounts = [Pending("otter", 5), Pending("marlin", 30)], Upgrades = [Upgrade("Neu", 1), Upgrade("Alt", 9)] },
            Director, Now);

        Assert.Equal(new[] { "Alt", "Neu", "marlin", "otter" }, items.Select(i => i.Name));
        Assert.Equal(new[] { "Hochstufungen", "Neue Konten" }, WaitingDesk.Groups(items).Select(g => g.Title));
        Assert.StartsWith("Vier warten, am längsten Alt", WaitingDesk.Sentence(items, Now), StringComparison.Ordinal);
        Assert.Equal("Alles entschieden, niemand wartet.", WaitingDesk.Sentence([], Now));
    }

    [Fact]
    public void After_a_decision_the_next_one_moves_up()
    {
        var stock = new WaitingStock { Accounts = [Pending("a", 9), Pending("b", 8), Pending("c", 7)] };
        var items = WaitingDesk.Build(stock, Director, Now);

        Assert.Equal(1, WaitingDesk.Place(items, "konto-b"));
        var left = WaitingDesk.Build(stock with { Accounts = [stock.Accounts[0], stock.Accounts[2]] }, Director, Now);
        Assert.Equal("c", left[WaitingDesk.Place(left, "konto-b", 1)].Name);
        // the last one was decided
        Assert.Equal(1, WaitingDesk.Place(left, "konto-weg", 5));
        Assert.Equal(0, WaitingDesk.Place([], "konto-weg", 5));
        Assert.Equal(0, WaitingDesk.Place(left, "unsinn"));
    }

    [Fact]
    public void Who_only_reads_gets_no_answers()
    {
        var stock = new WaitingStock { Accounts = [Pending("otter", 5)], Upgrades = [Upgrade("Alt", 9)] };

        Assert.All(WaitingDesk.Build(stock, Director, Now), i => Assert.Null(i.Closed));
        Assert.All(WaitingDesk.Build(stock, Supervision, Now), i => Assert.NotNull(i.Closed));
        Assert.All(WaitingDesk.Build(stock, Demo, Now), i => Assert.NotNull(i.Closed));
    }

    [Fact]
    public void A_promotion_beyond_the_viewer_says_who_decides_it()
    {
        var agent = new Agent { Id = "a1", Codename = "Habicht", Rank = Rank.SpecialAgentInCharge, Division = Division.Hrt, IsTRU = true, Status = AgentStatus.Active };
        var stock = new WaitingStock
        {
            Agents = new Dictionary<string, Agent> { ["a1"] = agent },
            Promotions = [new AgentPromotionRequest { Id = "b1", AgentId = "a1", TargetRank = Rank.SectionChief, RequesterName = "Luchs", CreatedAt = Now.AddDays(-2) }],
            Locks = new Dictionary<string, string> { ["a1"] = "Beurteilung fehlt" },
        };

        var forDirector = Assert.Single(WaitingDesk.Build(stock, Director, Now));
        var forDeputy = Assert.Single(WaitingDesk.Build(stock, DeputyChief, Now));

        Assert.Null(forDirector.Closed);
        Assert.Contains("Beurteilung fehlt", forDirector.Hurdle, StringComparison.Ordinal);
        Assert.NotNull(forDeputy.Closed);
    }

    [Fact]
    public void A_real_name_stays_covered_for_who_may_not_read_it()
    {
        var agent = new Agent
        {
            Id = "a1", Codename = "Wolf", PendingCodename = "Steppenwolf", RealName = "Elias Moreno", PendingRealName = "Elias Morena", BadgeNumber = "5", PendingBadgeNumber = "5",
        };

        var open = WaitingDesk.Changes(agent, RealNameScope.For(Director));
        var covered = WaitingDesk.Changes(agent, RealNameScope.For(Supervision));

        Assert.Equal(new[] { "Codename", "Klarname" }, open.Select(c => c.Label));
        Assert.Contains(open, c => c.After == "Elias Morena");
        Assert.DoesNotContain(covered, c => c.Before.Contains("Elias", StringComparison.Ordinal) || c.After.Contains("Elias", StringComparison.Ordinal));
        Assert.Contains(covered, c => c.After == "Steppenwolf");
    }

    [Fact]
    public void Every_kind_has_its_own_address_and_title()
    {
        var kinds = Enum.GetValues<WaitingKind>();

        Assert.Equal(kinds.Length, kinds.Select(WaitingDesk.Slug).Distinct(StringComparer.Ordinal).Count());
        Assert.All(kinds, k => Assert.False(string.IsNullOrWhiteSpace(WaitingDesk.Title(k))));
    }

    [Fact]
    public void A_bounty_names_its_amount_and_a_partner_inquiry_its_agency()
    {
        var items = WaitingDesk.Build(new WaitingStock
        {
            Bounties = [new BountyRequestRow("k1", "s1", "Kane Williams", "Kane Williams (P-1)", 25_000m, KassenKonto.Schwarzgeld, "Luchs", "Mehr Hinweise", Now.AddDays(-1))],
            Inquiries = [new Request { Id = "i1", Type = RequestType.PartnerAnfrage, TargetDesignation = "Fahrer vom Hafen", FreigabeAgency = PartnerAgency.LSPD, CreatedAt = Now }],
        }, Director, Now);

        Assert.Contains("25.000", items.Single(i => i.Kind == WaitingKind.Bounty).Asks, StringComparison.Ordinal);
        Assert.Contains("LSPD", items.Single(i => i.Kind == WaitingKind.PartnerInquiry).Asks, StringComparison.Ordinal);
    }

    [Fact]
    public void A_release_drops_what_the_rank_may_not_hold()
    {
        var draft = new ReleaseDraft(Division.Id, Rank.SpecialAgent) { Department = Department.Giu };

        Assert.True(draft.DepartmentOpen);
        draft.Rank = Rank.Trainee;
        Assert.Null(draft.Department);
        Assert.Null(draft.Missing(mayAssignDepartment: true, anyRank: true));
        draft.Rank = Rank.SpecialAgent;
        Assert.NotNull(draft.Missing(mayAssignDepartment: true, anyRank: true));
        Assert.NotNull(draft.Missing(mayAssignDepartment: true, anyRank: false));
        // who may not assign one is not asked for it
        Assert.Null(draft.Missing(mayAssignDepartment: false, anyRank: true));
        draft.Partner = PartnerAgency.LSPD;
        Assert.NotNull(draft.Missing(mayAssignDepartment: true, anyRank: true));
        Assert.Contains("nur, was freigegeben ist", draft.Sentence("Otter", null), StringComparison.Ordinal);
    }
}
