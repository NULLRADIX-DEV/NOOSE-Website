using System.Security.Claims;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Informants;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Timeline;

namespace NOOSE_Website.Tests.Models;

/// <summary>Names of agents lead to the personnel files, only for who may open them.</summary>
public sealed class AgentLinksTests
{
    private static readonly NamedAgent Falke = new("a1", "Falke");

    private static readonly ClaimsPrincipal Agent = ClaimsPrincipalBuilder.Agent("me").WithRank(Rank.SpecialAgent).Build();
    private static readonly ClaimsPrincipal Partner = ClaimsPrincipalBuilder.Agent("me").AsPartner(PartnerAgency.LSPD, PartnerRank.Chief).Build();

    private static ClaimsPrincipal? Viewer(string who) => who switch
    {
        "agent" => Agent,
        "leadership" => ClaimsPrincipalBuilder.Agent("me").WithRank(Rank.Director).Build(),
        "supervision" => ClaimsPrincipalBuilder.Agent("me").WithRank(Rank.Director).AsTeamLead().Build(),
        "demo" => ClaimsPrincipalBuilder.Agent("me").WithRank(Rank.Director).AsDemo().Build(),
        "partner" => Partner,
        "waiting" => ClaimsPrincipalBuilder.Agent("me").WithStatus(AgentStatus.Pending).Build(),
        "citizen" => ClaimsPrincipalBuilder.Anonymous(),
        _ => null,
    };

    [Theory]
    [InlineData("agent", true)]
    [InlineData("leadership", true)]
    [InlineData("supervision", true)]
    [InlineData("demo", true)]
    [InlineData("partner", false)]
    [InlineData("waiting", false)]
    [InlineData("citizen", false)]
    [InlineData("nobody", false)]
    public void Only_who_may_open_a_file_gets_its_address(string who, bool open)
    {
        var viewer = Viewer(who);
        Assert.Equal(open ? "/personal/a1" : null, AgentLinks.Href("a1", viewer));
        Assert.Null(AgentLinks.Href(null, viewer));

        var preview = (new PreviewView("Lage ruhig", null, [("Leitung", "Falke")]) { Agents = [Falke] }).ToAttribute(viewer)!;
        Assert.Contains("Falke", preview, StringComparison.Ordinal);
        // not even as an attribute
        Assert.Equal(open, preview.Contains("a1", StringComparison.Ordinal));
    }

    [Fact]
    public void A_sentence_links_whole_names_once_and_keeps_its_words()
    {
        NamedAgent[] agents = [new("b", "B\u00e4r"), new("bn", "B\u00e4r Nord"), Falke];
        const string text = "F\u00fcr B\u00e4r Nord von Falke, Falken fliegen, B\u00e4r.";

        var parts = AgentLinks.Parts(text, agents, Agent);

        Assert.Equal(text, string.Concat(parts.Select(p => p.Text)));
        Assert.Equal([("B\u00e4r Nord", "/personal/bn"), ("Falke", "/personal/a1"), ("B\u00e4r", "/personal/b")],
            parts.Where(p => p.Href is not null).Select(p => (p.Text, p.Href!)));
        Assert.Equal((text, (string?)null), Assert.Single(AgentLinks.Parts(text, agents, Partner)));
        Assert.Empty(AgentLinks.Parts(null, agents, Agent));
    }

    [Theory]
    [InlineData(null, "Falke")]
    [InlineData("", "Falke")]
    [InlineData("a1", null)]
    [InlineData("a1", " ")]
    [InlineData("a1", "?")]
    [InlineData("a1", "\u2014")]
    public void A_frozen_name_and_a_missing_one_stay_text(string? id, string? name) => Assert.Empty(NamedAgent.Of(id, name));

    [Fact]
    public void A_hidden_actor_leaves_no_id_behind()
    {
        // the timeline leaves both out where the viewer may not know who it was
        var hidden = new TimelineEntry(DateTime.UtcNow, TimelineCategory.Comment, "Notiz", "Lage ruhig", null, null);
        var known = hidden with { ActorName = "Falke", ActorId = "a1" };

        Assert.Empty(Assert.Single(RecordEntries.Timeline([hidden])).Agents);
        Assert.Empty(Assert.Single(RecordEntries.Recent([hidden])).Agents);
        Assert.Equal(Falke, Assert.Single(Assert.Single(RecordEntries.Recent([known])).Agents));
    }

    [Fact]
    public void A_source_without_a_named_handler_gives_no_id_away()
    {
        var row = new InformantDisplay("i", "FIB-V-1", "Quelle", null, InformantReliability.B, InformantStatus.Active, "a1", null,
            null, null, null, null, null, null, null, false);

        Assert.All(InformantRules.Overview(row, null, null).Facts, f => Assert.Empty(f.Agents));
        Assert.Empty(InformantRules.View(row, null, null).Preview.Agents);
        Assert.DoesNotContain("a1", InformantRules.View(row, null, null).Preview.ToAttribute(Agent) ?? string.Empty, StringComparison.Ordinal);
        Assert.Equal(Falke, Assert.Single(InformantRules.Overview(row with { HandlerName = "Falke" }, null, null).Facts.SelectMany(f => f.Agents)));
    }

    [Fact]
    public void Facts_and_rows_carry_their_agents_into_the_preview()
    {
        var fact = FactView.Of("Leitung", [Falke, new(null, "Wolf")]);
        Assert.Equal("Falke, Wolf", fact.Value);
        Assert.Equal("niemand", FactView.Agent("F\u00fchrung", null, null, "niemand").Value);

        var row = OverviewTopics.Row(OverviewTopics.Lines([fact]).Single());
        Assert.Equal(2, row.Preview.Agents.Count);

        var followup = new FollowupItem("f", DateTime.UtcNow, "Nachfragen", "a1", "Falke", false, null, false, false);
        Assert.Equal(Falke, Assert.Single(Assert.Single(RecordEntries.Followups([followup])).Agents));
    }
}
