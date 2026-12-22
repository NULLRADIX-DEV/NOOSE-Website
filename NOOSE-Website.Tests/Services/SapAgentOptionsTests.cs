using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Services;

/// <summary>Who the agent picker of a SAP list offers and how members who left are named.</summary>
public sealed class SapAgentOptionsTests
{
    private static SapMemberView Member(string id, bool selectable = true) => new(id, $"Codename-{id}", DateTime.UnixEpoch, selectable);

    [Fact]
    public void Only_selectable_agents_are_offered()
    {
        var options = SapAgentOptions.Build(
        [
            Seed.Agent("a1", Rank.SpecialAgent),
            Seed.Agent("blocked", Rank.SpecialAgent, AgentStatus.Blocked),
            Seed.Agent("tl", Rank.Director, configure: a => a.IsTeamLead = true),
            Seed.Agent("pa", Rank.Trainee, configure: a => a.PartnerAgency = PartnerAgency.LSPD),
        ], []);

        Assert.Equal(["a1"], options.Select(o => o.Id));
    }

    [Fact]
    public void A_member_who_left_stays_in_the_picker_marked()
    {
        var options = SapAgentOptions.Build([Seed.Agent("a1", Rank.SpecialAgent)], [Member("a1"), Member("gone", selectable: false)]);

        Assert.Equal(["a1", "gone"], options.Select(o => o.Id));
        Assert.Equal("Codename-gone (nicht mehr aktiv)", options[1].Label);
        Assert.Equal("Codename-a1, Codename-gone (nicht mehr aktiv)", SapAgentOptions.Names(options, ["gone", "a1"]));
    }

    [Fact]
    public void The_agent_who_joins_anyway_is_not_offered()
    {
        var options = SapAgentOptions.Build([Seed.Agent("a1"), Seed.Agent("me")], [], hiddenId: "me");

        Assert.Equal(["a1"], options.Select(o => o.Id));
    }
}
