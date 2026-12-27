using System.Security.Claims;
using NOOSE_Website.Data.Entities.Recruiting;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Recruiting;

namespace NOOSE_Website.Tests.Models;

/// <summary>Grouping, next action and rights of the rebuilt application pages.</summary>
public sealed class ApplicationRulesTests
{
    private static readonly DateTime Now = new(2026, 12, 27, 12, 0, 0, DateTimeKind.Utc);

    private static readonly ApplicationViewer Writer = new(Staff: true, Write: true, Leadership: false, Demo: false);
    private static readonly ApplicationViewer Leader = Writer with { Leadership = true };

    private static ApplicationStep Step(BewerbungStatus status, BewerbungKind kind = BewerbungKind.Schriftlich, bool? passed = null,
        bool handler = true, bool toGrade = false, bool promoted = false)
        => new(kind, status, passed, handler, handler, toGrade, promoted);

    private static Bewerbung B(string id, BewerbungStatus status, string? handler = null, int day = 1, string name = "Name")
        => new()
        {
            Id = id,
            Name = name,
            CaseNumber = $"B-{id}",
            ApplicantUserId = $"u-{id}",
            Status = status,
            AssignedAgentId = handler,
            SubmittedAt = Now.AddDays(-day),
        };

    [Theory]
    [InlineData(BewerbungStatus.Eingereicht, BewerbungKind.Schriftlich, null, false, ApplicationAction.StartCheck)]
    [InlineData(BewerbungStatus.InSicherheitspruefung, BewerbungKind.Schriftlich, null, false, ApplicationAction.SecurityPassed)]
    [InlineData(BewerbungStatus.ImTest, BewerbungKind.Schriftlich, true, false, ApplicationAction.Invite)]
    [InlineData(BewerbungStatus.ImTest, BewerbungKind.Schriftlich, true, true, ApplicationAction.Correct)]
    [InlineData(BewerbungStatus.ImVorstellungsgespraech, BewerbungKind.Schriftlich, true, false, ApplicationAction.Accept)]
    [InlineData(BewerbungStatus.InSicherheitspruefung, BewerbungKind.Muendlich, true, false, ApplicationAction.Invite)]
    [InlineData(BewerbungStatus.ImVorstellungsgespraech, BewerbungKind.Muendlich, null, false, ApplicationAction.StartCheck)]
    [InlineData(BewerbungStatus.ImVorstellungsgespraech, BewerbungKind.Muendlich, true, false, ApplicationAction.Accept)]
    [InlineData(BewerbungStatus.Abgelehnt, BewerbungKind.Schriftlich, false, false, ApplicationAction.Reopen)]
    public void Next_action_follows_the_step(BewerbungStatus status, BewerbungKind kind, bool? passed, bool toGrade,
        ApplicationAction expected)
        => Assert.Equal(expected, ApplicationSteps.Next(Step(status, kind, passed, toGrade: toGrade), Writer).Main);

    [Fact]
    public void Only_leadership_promotes_and_only_once()
    {
        Assert.Null(ApplicationSteps.Next(Step(BewerbungStatus.Angenommen), Writer).Main);
        Assert.Equal(ApplicationAction.Promote, ApplicationSteps.Next(Step(BewerbungStatus.Angenommen), Leader).Main);
        Assert.False(ApplicationSteps.Next(Step(BewerbungStatus.Angenommen, promoted: true), Leader).Offers(ApplicationAction.Promote));
        Assert.True(ApplicationSteps.Next(Step(BewerbungStatus.ImTest), Leader).Offers(ApplicationAction.Promote));
        Assert.False(ApplicationSteps.Next(Step(BewerbungStatus.ImTest), Writer).Offers(ApplicationAction.Promote));
    }

    [Fact]
    public void An_application_without_handler_offers_to_take_it_openly()
    {
        Assert.Contains(ApplicationAction.AssignSelf,
            ApplicationSteps.Next(Step(BewerbungStatus.Eingereicht, handler: false), Writer).Beside);
        Assert.Contains(ApplicationAction.AssignSelf, ApplicationSteps.Next(Step(BewerbungStatus.Eingereicht), Writer).More);
    }

    [Fact]
    public void A_reader_is_offered_nothing()
    {
        var next = ApplicationSteps.Next(Step(BewerbungStatus.Eingereicht), Writer with { Write = false });

        Assert.Null(next.Main);
        Assert.Empty(next.Beside);
        Assert.Empty(next.More);
    }

    [Theory]
    [InlineData("junior", false, false, false)]
    [InlineData("handler", true, true, false)]
    [InlineData("hr", true, true, false)]
    [InlineData("leadership", true, true, true)]
    [InlineData("demo", true, false, true)]
    [InlineData("partner", false, false, false)]
    public void Chapters_and_sections_follow_the_rights(string who, bool staff, bool write, bool leadership)
    {
        var viewer = ApplicationViewer.From(Principal(who));

        Assert.Equal(staff, viewer.Staff);
        Assert.Equal(write, viewer.Write);
        Assert.Equal(leadership, viewer.Leadership);
        Assert.Equal(staff ? 7 : 0, ApplicationChapters.For(viewer).Count);
        Assert.Equal(staff ? 2 : 0, ApplicationChapters.SectionsFor(viewer, "b1").Count);
        Assert.Equal(staff, ApplicationPicture.For(B("1", BewerbungStatus.Eingereicht), viewer) is not null);
    }

    private static ClaimsPrincipal Principal(string who) => who switch
    {
        "junior" => ClaimsPrincipalBuilder.Agent("junior").WithRank(Rank.Trainee).Build(),
        "handler" or "hr" => ClaimsPrincipalBuilder.Agent(who).AsHrb().WithRank(Rank.Trainee).Build(),
        "leadership" => ClaimsPrincipalBuilder.Agent(who).WithRank(Rank.Director).Build(),
        "demo" => ClaimsPrincipalBuilder.Agent(who).AsDemo().AsHrb().WithRank(Rank.Director).Build(),
        _ => ClaimsPrincipalBuilder.Agent(who).WithRank(Rank.Trainee).AsPartner(PartnerAgency.DoJ, PartnerRank.Member).Build(),
    };

    [Fact]
    public void Groups_stand_in_their_order()
    {
        var list = ApplicationListRules.Arrange(
        [
            B("done", BewerbungStatus.Angenommen, "me"),
            B("other", BewerbungStatus.ImTest, "them"),
            B("free", BewerbungStatus.Eingereicht),
            B("mine", BewerbungStatus.InSicherheitspruefung, "me", day: 9),
        ], ApplicationListRules.DefaultOrder, "me");

        Assert.Equal(new[] { "mine", "free", "other", "done" }, list.Select(b => b.Id));
        Assert.Equal(new[]
            {
                ApplicationListRules.Waiting, ApplicationListRules.Unassigned, ApplicationListRules.Colleagues, ApplicationListRules.Decided,
            },
            list.Select(b => ApplicationListRules.Group(b, "me")));
    }

    [Theory]
    [InlineData("neu", "a,b,c")]
    [InlineData("schritt", "c,b,a")]
    [InlineData("name", "b,c,a")]
    [InlineData("unbekannt", "a,b,c")]
    public void Orders_work_inside_a_group(string order, string expected)
    {
        var list = ApplicationListRules.Arrange(
        [
            B("a", BewerbungStatus.Eingereicht, day: 1, name: "Zed"),
            B("b", BewerbungStatus.InSicherheitspruefung, day: 2, name: "Ada"),
            B("c", BewerbungStatus.ImTest, day: 3, name: "Mia"),
        ], order, "me");

        Assert.Equal(expected.Split(','), list.Select(b => b.Id));
    }

    [Theory]
    [InlineData("alle", "open,oral,done")]
    [InlineData("offen", "open,oral")]
    [InlineData("meine", "open")]
    [InlineData("muendlich", "oral")]
    [InlineData("fertig", "done")]
    public void Presets_show_their_applications(string key, string expected)
    {
        var oral = B("oral", BewerbungStatus.Eingereicht);
        oral.Kind = BewerbungKind.Muendlich;
        Bewerbung[] all = [B("open", BewerbungStatus.ImTest, "me"), oral, B("done", BewerbungStatus.Abgelehnt, "them")];
        var filter = ApplicationListRules.Presets.Single(p => p.Key == key).Filter;

        Assert.Equal(expected.Split(','),
            all.Where(b => ApplicationListRules.Matches(b, filter, "me", null, Now)).Select(b => b.Id));
    }
}
