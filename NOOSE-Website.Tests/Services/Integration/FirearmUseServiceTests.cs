using System.Security.Claims;
using NOOSE_Website.Data.Entities;
using NOOSE_Website.Data.Entities.Personnel;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Personnel;
using NOOSE_Website.Services;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Integration tests for <see cref="FirearmUseService"/> over in-memory SQLite.</summary>
public class FirearmUseServiceTests
{
    // The soft-delete rewrite interceptor is DI-only and absent here, so DeleteAsync HARD-deletes.

    private const string Secret = "Warnschuss auf dem Parkdeck";

    private sealed record Sent(IReadOnlyCollection<string> Recipients, NotificationType Type, string Title,
        string? Href, string? TriggerId);

    private static (FirearmUseService Svc, List<Sent> Sent) Build(SqliteTestContext ctx)
    {
        var notifications = Substitute.For<INotificationService>();
        var sent = new List<Sent>();
        notifications.NotifyManyInAppAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<NotificationType>(),
                Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                sent.Add(new Sent(call.ArgAt<IReadOnlyCollection<string>>(0), call.ArgAt<NotificationType>(1),
                    call.ArgAt<string>(2), call.ArgAt<string?>(3), call.ArgAt<string?>(4)));
                return Task.CompletedTask;
            });
        return (new FirearmUseService(ctx.Factory, notifications), sent);
    }

    private static void SeedAgent(SqliteTestContext ctx, string id, Rank rank, Division? division = null,
        Action<Agent>? configure = null)
    {
        using var db = ctx.NewContext();
        if (db.Users.Any(u => u.Id == id))
        {
            return;
        }
        db.Users.Add(Seed.Agent(id, rank, configure: a =>
        {
            a.Division = division;
            configure?.Invoke(a);
        }));
        db.SaveChanges();
    }

    private static FirearmUse SeedUse(SqliteTestContext ctx, string agentId, DateTime? timestamp = null,
        string reason = Secret, Action<FirearmUse>? configure = null)
    {
        var row = new FirearmUse
        {
            AgentId = agentId,
            Timestamp = timestamp ?? new DateTime(2026, 10, 1, 12, 0, 0, DateTimeKind.Utc),
            Reason = reason,
        };
        configure?.Invoke(row);

        using var db = ctx.NewContext();
        db.FirearmUses.Add(row);
        db.SaveChanges();
        return row;
    }

    private static int Count(SqliteTestContext ctx)
    {
        using var db = ctx.NewContext();
        return db.FirearmUses.IgnoreQueryFilters().Count();
    }

    private static ClaimsPrincipalBuilder Trainee(string id) => ClaimsPrincipalBuilder.Agent(id).WithRank(Rank.Trainee);

    private static ClaimsPrincipalBuilder Leader(string id = "lead")
        => ClaimsPrincipalBuilder.Agent(id).WithRank(Rank.SectionChief);

    private static ClaimsPrincipal OnlyReader(string id = "tl") => ClaimsPrincipalBuilder.Agent(id).AsTeamLead().Build();

    // ---------- ReportAsync ----------

    [Fact]
    public async Task ReportAsync_StampsActorAndNow_AndKeepsTheTrimmedReason()
    {
        using var ctx = new SqliteTestContext();
        SeedAgent(ctx, "a1", Rank.Trainee, Division.Id);
        var (svc, _) = Build(ctx);
        var before = DateTime.UtcNow;

        var row = await svc.ReportAsync("  " + Secret + "  ", Trainee("a1").Build());

        Assert.Equal("a1", row.AgentId);
        Assert.Equal(Secret, row.Reason);
        Assert.InRange(row.Timestamp, before, DateTime.UtcNow);
        Assert.Equal(1, Count(ctx));
    }

    [Fact]
    public async Task ReportAsync_TakesNoAgentFromTheCaller()
    {
        // actor, never input
        using var ctx = new SqliteTestContext();
        SeedAgent(ctx, "a1", Rank.Trainee);
        SeedAgent(ctx, "a2", Rank.Trainee);
        var (svc, _) = Build(ctx);

        await svc.ReportAsync(Secret, Trainee("a2").Build());

        using var db = ctx.NewContext();
        Assert.Equal("a2", Assert.Single(db.FirearmUses).AgentId);
    }

    [Fact]
    public async Task ReportAsync_RefusesEveryoneWhoMayNotWriteOrIsNotInHouse()
    {
        using var ctx = new SqliteTestContext();
        var (svc, sent) = Build(ctx);
        ClaimsPrincipal[] refused =
        [
            // read-only supervision: in house, but may not write
            OnlyReader(),
            // partner agency
            Trainee("p1").AsPartner(PartnerAgency.LSPD, PartnerRank.Member).Build(),
            // the synthetic demo visitor carries a rank and an active status
            Leader("demo").AsDemo().Build(),
            // a signed-in citizen has no rank and no agent status
            ClaimsPrincipalBuilder.Agent("c1").WithStatus(AgentStatus.Civilian).Build(),
            ClaimsPrincipalBuilder.Agent("w1").WithStatus(AgentStatus.Pending).Build(),
            ClaimsPrincipalBuilder.Anonymous(),
        ];

        foreach (var actor in refused)
        {
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.ReportAsync(Secret, actor));
        }

        Assert.Equal(0, Count(ctx));
        Assert.Empty(sent);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task ReportAsync_RefusesAnEmptyReason(string reason)
    {
        using var ctx = new SqliteTestContext();
        SeedAgent(ctx, "a1", Rank.Trainee);
        var (svc, _) = Build(ctx);

        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.ReportAsync(reason, Trainee("a1").Build()));

        Assert.Equal(0, Count(ctx));
    }

    [Fact]
    public async Task ReportAsync_RefusesAReasonLongerThanTheColumn()
    {
        using var ctx = new SqliteTestContext();
        SeedAgent(ctx, "a1", Rank.Trainee);
        var (svc, _) = Build(ctx);

        await svc.ReportAsync(new string('x', FirearmUseRules.MaxReasonLength), Trainee("a1").Build());
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => svc.ReportAsync(new string('x', FirearmUseRules.MaxReasonLength + 1), Trainee("a1").Build()));

        Assert.Equal(1, Count(ctx));
    }

    // ---------- the bell ----------

    [Fact]
    public async Task ReportAsync_NotifiesTheDivisionsLeadershipAndTheBoard_NotTheReporterNorForeignDivisionsNorDepartmentLeads()
    {
        using var ctx = new SqliteTestContext();
        SeedAgent(ctx, "rep", Rank.Trainee, Division.Id, a => a.Codename = "Falke");
        SeedAgent(ctx, "asac-id", Rank.AssistantSpecialAgentInCharge, Division.Id);
        SeedAgent(ctx, "sac-id", Rank.SpecialAgentInCharge, Division.Id);
        SeedAgent(ctx, "chief-id", Rank.SectionChief, Division.Id);
        SeedAgent(ctx, "sac-hrt", Rank.SpecialAgentInCharge, Division.Hrt);
        SeedAgent(ctx, "chief-hrt", Rank.SectionChief, Division.Hrt);
        // Board members take the report whatever their home
        SeedAgent(ctx, "ad", Rank.AssistantDirector, Division.Id);
        SeedAgent(ctx, "director", Rank.Director, Division.Hrt);
        // below lead floor
        SeedAgent(ctx, "senior-id", Rank.SeniorSpecialAgent, Division.Id);
        SeedAgent(ctx, "trainee-id", Rank.Trainee, Division.Id);
        // never selectable: read-only supervision, partner, closed account
        SeedAgent(ctx, "tl", Rank.SectionChief, Division.Id, a => a.IsTeamLead = true);
        SeedAgent(ctx, "partner", Rank.SectionChief, Division.Id, a => a.PartnerAgency = PartnerAgency.LSPD);
        SeedAgent(ctx, "blocked", Rank.SectionChief, Division.Id, a => a.Status = AgentStatus.Blocked);
        var (svc, sent) = Build(ctx);

        await svc.ReportAsync(Secret, Trainee("rep").Build());

        var notice = Assert.Single(sent);
        Assert.Equal(NotificationType.FirearmUseReported, notice.Type);
        // leadership only
        Assert.Equal(["ad", "chief-id", "director"], notice.Recipients.Order(StringComparer.Ordinal));
        Assert.Equal("/schusswaffengebrauch", notice.Href);
        Assert.Equal("rep", notice.TriggerId);
    }

    [Fact]
    public async Task ReportAsync_NotifiesTheLeadsOfTheReportersDepartmentAcrossDivisions()
    {
        using var ctx = new SqliteTestContext();
        SeedAgent(ctx, "rep", Rank.SpecialAgent, Division.Id, a => { a.Codename = "Falke"; a.Department = Department.Giu; });
        // department leads
        SeedAgent(ctx, "sac-giu-id", Rank.SpecialAgentInCharge, Division.Id, a => a.Department = Department.Giu);
        SeedAgent(ctx, "asac-giu-hrt", Rank.AssistantSpecialAgentInCharge, Division.Hrt, a => a.Department = Department.Giu);
        // other department
        SeedAgent(ctx, "sac-doa-id", Rank.SpecialAgentInCharge, Division.Id, a => a.Department = Department.Doa);
        SeedAgent(ctx, "asac-ciu-hrt", Rank.AssistantSpecialAgentInCharge, Division.Hrt, a => a.Department = Department.Ciu);
        SeedAgent(ctx, "sac-none-id", Rank.SpecialAgentInCharge, Division.Id);
        // below lead floor
        SeedAgent(ctx, "senior-giu", Rank.SeniorSpecialAgent, Division.Id, a => a.Department = Department.Giu);
        // division leadership
        SeedAgent(ctx, "dsc-id", Rank.DeputySectionChief, Division.Id, a => a.Department = Department.Doa);
        SeedAgent(ctx, "chief-id", Rank.SectionChief, Division.Id);
        // other division, Board
        SeedAgent(ctx, "chief-hrt", Rank.SectionChief, Division.Hrt, a => a.Department = Department.Giu);
        SeedAgent(ctx, "director", Rank.Director, Division.Hrt);
        var (svc, sent) = Build(ctx);

        await svc.ReportAsync(Secret, ClaimsPrincipalBuilder.Agent("rep").WithRank(Rank.SpecialAgent).Build());

        var notice = Assert.Single(sent);
        Assert.Equal(["asac-giu-hrt", "chief-id", "director", "dsc-id", "sac-giu-id"],
            notice.Recipients.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task ReportAsync_ADepartmentLeadReporterDoesNotNotifyThemself()
    {
        using var ctx = new SqliteTestContext();
        SeedAgent(ctx, "sac1", Rank.SpecialAgentInCharge, Division.Id, a => a.Department = Department.Ciu);
        SeedAgent(ctx, "sac2", Rank.SpecialAgentInCharge, Division.Hrt, a => a.Department = Department.Ciu);
        var (svc, sent) = Build(ctx);

        await svc.ReportAsync(Secret, ClaimsPrincipalBuilder.Agent("sac1").WithRank(Rank.SpecialAgentInCharge).Build());

        Assert.Equal(["sac2"], Assert.Single(sent).Recipients);
    }

    [Fact]
    public async Task ReportAsync_TheTitleNamesAgentAndTimeButNeverTheReason()
    {
        using var ctx = new SqliteTestContext();
        SeedAgent(ctx, "rep", Rank.Trainee, Division.Id, a => a.Codename = "Falke");
        SeedAgent(ctx, "chief", Rank.SectionChief, Division.Id);
        var (svc, sent) = Build(ctx);

        await svc.ReportAsync(Secret, Trainee("rep").Build());

        var title = Assert.Single(sent).Title;
        Assert.Contains("Falke", title, StringComparison.Ordinal);
        Assert.Contains("Uhr", title, StringComparison.Ordinal);
        Assert.DoesNotContain(Secret, title, StringComparison.Ordinal);
        Assert.DoesNotContain("Parkdeck", title, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ReportAsync_ALeadershipReporterDoesNotNotifyThemself()
    {
        using var ctx = new SqliteTestContext();
        SeedAgent(ctx, "chief1", Rank.SectionChief, Division.Id);
        SeedAgent(ctx, "chief2", Rank.SectionChief, Division.Id);
        var (svc, sent) = Build(ctx);

        await svc.ReportAsync(Secret, Leader("chief1").Build());

        Assert.Equal(["chief2"], Assert.Single(sent).Recipients);
    }

    [Fact]
    public async Task ReportAsync_ADerivedHomeCountsLikeAStoredOne()
    {
        // an old row with no stored division and the TRU flag is a member of the HRT
        using var ctx = new SqliteTestContext();
        SeedAgent(ctx, "rep", Rank.SpecialAgent, null, a => a.IsTRU = true);
        SeedAgent(ctx, "chief-hrt", Rank.SectionChief, null, a => a.IsTRU = true);
        SeedAgent(ctx, "chief-id", Rank.SectionChief, Division.Id);
        var (svc, sent) = Build(ctx);

        await svc.ReportAsync(Secret, ClaimsPrincipalBuilder.Agent("rep").WithRank(Rank.SpecialAgent).Build());

        Assert.Equal(["chief-hrt"], Assert.Single(sent).Recipients);
    }

    [Fact]
    public async Task ReportAsync_StaysSavedWhenTheBellFails()
    {
        using var ctx = new SqliteTestContext();
        SeedAgent(ctx, "rep", Rank.Trainee, Division.Id);
        SeedAgent(ctx, "chief", Rank.SectionChief, Division.Id);
        var notifications = Substitute.For<INotificationService>();
        notifications.NotifyManyInAppAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<NotificationType>(),
                Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new InvalidOperationException("Glocke defekt")));

        await new FirearmUseService(ctx.Factory, notifications).ReportAsync(Secret, Trainee("rep").Build());

        Assert.Equal(1, Count(ctx));
    }

    // ---------- several agents ----------

    [Fact]
    public async Task ReportAsync_WithCoAgents_WritesOneRowEach_WithTheSameStampAndReason()
    {
        using var ctx = new SqliteTestContext();
        SeedAgent(ctx, "rep", Rank.Trainee, Division.Id);
        SeedAgent(ctx, "co1", Rank.SpecialAgent, Division.Id);
        SeedAgent(ctx, "co2", Rank.SeniorSpecialAgent, Division.Hrt);
        var (svc, _) = Build(ctx);

        var own = await svc.ReportAsync(Secret, Trainee("rep").Build(), ["co1", "co2"]);

        Assert.Equal("rep", own.AgentId);
        using var db = ctx.NewContext();
        var rows = db.FirearmUses.ToList();
        Assert.Equal(["co1", "co2", "rep"], rows.Select(r => r.AgentId).Order(StringComparer.Ordinal));
        Assert.All(rows, r =>
        {
            Assert.Equal(own.Timestamp, r.Timestamp);
            Assert.Equal(Secret, r.Reason);
            Assert.Equal("rep", r.CreatedById);
        });
    }

    [Fact]
    public async Task ReportAsync_TheReporterAndDuplicatesAreNotWrittenTwice()
    {
        using var ctx = new SqliteTestContext();
        SeedAgent(ctx, "rep", Rank.Trainee, Division.Id);
        SeedAgent(ctx, "co1", Rank.SpecialAgent, Division.Id);
        var (svc, _) = Build(ctx);

        await svc.ReportAsync(Secret, Trainee("rep").Build(), ["rep", "co1", "co1", " "]);

        using var db = ctx.NewContext();
        Assert.Equal(["co1", "rep"], db.FirearmUses.Select(r => r.AgentId).ToList().Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("tl")]
    [InlineData("partner")]
    [InlineData("blocked")]
    [InlineData("left")]
    [InlineData("norank")]
    [InlineData("gibtsnicht")]
    public async Task ReportAsync_RefusesACoAgentWhoIsNotSelectableStaffWithARank(string coAgent)
    {
        using var ctx = new SqliteTestContext();
        SeedAgent(ctx, "rep", Rank.Trainee, Division.Id);
        SeedAgent(ctx, "co1", Rank.SpecialAgent, Division.Id);
        SeedAgent(ctx, "tl", Rank.SectionChief, Division.Id, a => a.IsTeamLead = true);
        SeedAgent(ctx, "partner", Rank.SpecialAgent, Division.Id, a => a.PartnerAgency = PartnerAgency.LSPD);
        SeedAgent(ctx, "blocked", Rank.SpecialAgent, Division.Id, a => a.Status = AgentStatus.Blocked);
        SeedAgent(ctx, "left", Rank.SpecialAgent, Division.Id, a => a.Status = AgentStatus.Terminated);
        SeedAgent(ctx, "norank", Rank.Trainee, Division.Id, a => a.Rank = null);
        var (svc, sent) = Build(ctx);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => svc.ReportAsync(Secret, Trainee("rep").Build(), ["co1", coAgent]));

        Assert.Equal(0, Count(ctx));
        Assert.Empty(sent);
    }

    [Fact]
    public async Task ReportAsync_RefusesMoreCoAgentsThanTheCap()
    {
        using var ctx = new SqliteTestContext();
        SeedAgent(ctx, "rep", Rank.Trainee, Division.Id);
        var ids = Enumerable.Range(1, FirearmUseRules.MaxCoAgents + 1).Select(i => $"co{i}").ToList();
        foreach (var id in ids)
        {
            SeedAgent(ctx, id, Rank.SpecialAgent, Division.Id);
        }
        var (svc, _) = Build(ctx);

        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.ReportAsync(Secret, Trainee("rep").Build(), ids));
        await svc.ReportAsync(Secret, Trainee("rep").Build(), ids.Take(FirearmUseRules.MaxCoAgents).ToList());

        Assert.Equal(FirearmUseRules.MaxCoAgents + 1, Count(ctx));
    }

    [Fact]
    public async Task ReportAsync_WithCoAgents_RingsOnceForEveryInvolvedHome_AndNeverAnInvolvedAgent()
    {
        using var ctx = new SqliteTestContext();
        SeedAgent(ctx, "rep", Rank.Trainee, Division.Id, a => a.Codename = "Falke");
        // involved leader silent
        SeedAgent(ctx, "co-chief", Rank.SectionChief, Division.Hrt, a => a.Codename = "Adler");
        SeedAgent(ctx, "co-giu", Rank.SpecialAgent, Division.Id, a => { a.Codename = "Bär"; a.Department = Department.Giu; });
        SeedAgent(ctx, "chief-id", Rank.SectionChief, Division.Id);
        SeedAgent(ctx, "chief-hrt", Rank.SectionChief, Division.Hrt);
        SeedAgent(ctx, "sac-giu", Rank.SpecialAgentInCharge, Division.Hrt, a => a.Department = Department.Giu);
        SeedAgent(ctx, "sac-doa", Rank.SpecialAgentInCharge, Division.Hrt, a => a.Department = Department.Doa);
        SeedAgent(ctx, "director", Rank.Director, Division.Hrt);
        var (svc, sent) = Build(ctx);

        await svc.ReportAsync(Secret, Trainee("rep").Build(), ["co-giu", "co-chief"]);

        var notice = Assert.Single(sent);
        Assert.Equal(["chief-hrt", "chief-id", "director", "sac-giu"], notice.Recipients.Order(StringComparer.Ordinal));
        Assert.StartsWith("Schusswaffengebrauch: Falke, Adler und Bär am ", notice.Title, StringComparison.Ordinal);
        Assert.DoesNotContain(Secret, notice.Title, StringComparison.Ordinal);
        Assert.Equal("rep", notice.TriggerId);
    }

    [Fact]
    public async Task Rows_ShowTheOtherAgentsOfTheSameReport_ByCodenameOnly()
    {
        using var ctx = new SqliteTestContext();
        SeedAgent(ctx, "rep", Rank.Trainee, Division.Id, a => a.Codename = "Falke");
        SeedAgent(ctx, "co1", Rank.SpecialAgent, Division.Id, a => a.Codename = "Adler");
        SeedAgent(ctx, "co2", Rank.SpecialAgent, Division.Hrt, a => a.Codename = "Bär");
        SeedAgent(ctx, "solo", Rank.SpecialAgent, Division.Id);
        var (svc, _) = Build(ctx);

        var own = await svc.ReportAsync(Secret, Trainee("rep").Build(), ["co1", "co2"]);
        // other author: separate
        SeedUse(ctx, "solo", own.Timestamp, configure: r => r.CreatedById = "solo");
        SeedUse(ctx, "solo", own.Timestamp);

        var list = await svc.GetListAsync(new FirearmUseFilter(), Leader().Build());
        var file = await svc.GetForAgentAsync("co1", ClaimsPrincipalBuilder.Agent("co1").WithRank(Rank.SpecialAgent).Build());

        Assert.Equal(["Adler", "Bär"], Assert.Single(list, r => r.AgentId == "rep").CoAgents);
        // the ids come from the same row as the names
        Assert.All(list, r => Assert.Equal(r.CoAgents, r.With.Select(a => a.Name)));
        Assert.Equal(["co1", "co2"], Assert.Single(list, r => r.AgentId == "rep").With.Select(a => a.Id).Order());
        Assert.Equal(["Bär", "Falke"], Assert.Single(list, r => r.AgentId == "co1").CoAgents);
        Assert.Equal(["Adler", "Falke"], Assert.Single(list, r => r.AgentId == "co2").CoAgents);
        Assert.All(list.Where(r => r.AgentId == "solo"), r => Assert.Empty(r.CoAgents));
        Assert.Equal(["Bär", "Falke"], Assert.Single(file).CoAgents);
    }

    [Fact]
    public async Task GetCoAgentOptionsAsync_OffersSelectableStaffWithARank_WithoutTheReporter()
    {
        using var ctx = new SqliteTestContext();
        SeedAgent(ctx, "rep", Rank.Trainee, Division.Id);
        SeedAgent(ctx, "co1", Rank.SpecialAgent, Division.Id);
        SeedAgent(ctx, "tl", Rank.SectionChief, Division.Id, a => a.IsTeamLead = true);
        SeedAgent(ctx, "partner", Rank.SpecialAgent, Division.Id, a => a.PartnerAgency = PartnerAgency.LSPD);
        SeedAgent(ctx, "norank", Rank.Trainee, Division.Id, a => a.Rank = null);
        var (svc, _) = Build(ctx);

        var options = await svc.GetCoAgentOptionsAsync(Trainee("rep").Build());

        Assert.Equal("co1", Assert.Single(options).Id);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.GetCoAgentOptionsAsync(OnlyReader()));
    }

    [Fact]
    public async Task GetCoAgentOptionsAsync_CarriesTheBadge_AndARealNameOnlyForWhoMayReadIt()
    {
        using var ctx = new SqliteTestContext();
        SeedAgent(ctx, "rep", Rank.Trainee, Division.Id);
        SeedAgent(ctx, "co1", Rank.SpecialAgent, Division.Id, a =>
        {
            a.BadgeNumber = "044";
            a.RealName = "Milo Varga";
        });
        var (svc, _) = Build(ctx);

        var plain = Assert.Single(await svc.GetCoAgentOptionsAsync(Trainee("rep").Build()));
        var trusted = Assert.Single(await svc.GetCoAgentOptionsAsync(
            ClaimsPrincipalBuilder.Agent("rep").WithRank(Rank.SpecialAgent).Build()));

        Assert.Equal(("044", null), (plain.BadgeNumber, plain.RealName));
        Assert.Equal(("044", "Milo Varga"), (trusted.BadgeNumber, trusted.RealName));
    }

    // ---------- reading ----------

    [Fact]
    public async Task GetListAsync_LeadershipAndSupervisionSeeEveryone_NewestFirst_AnAgentSeesNothing()
    {
        using var ctx = new SqliteTestContext();
        SeedAgent(ctx, "a1", Rank.Trainee);
        SeedAgent(ctx, "a2", Rank.SpecialAgent);
        SeedUse(ctx, "a1", new DateTime(2026, 9, 1, 8, 0, 0, DateTimeKind.Utc));
        SeedUse(ctx, "a2", new DateTime(2026, 10, 1, 8, 0, 0, DateTimeKind.Utc));
        var (svc, _) = Build(ctx);

        var asLeader = await svc.GetListAsync(new FirearmUseFilter(), Leader().Build());
        var asReader = await svc.GetListAsync(new FirearmUseFilter(), OnlyReader());

        Assert.Equal(["a2", "a1"], asLeader.Select(r => r.AgentId));
        Assert.Equal(2, asReader.Count);
        Assert.All(asLeader, r => Assert.Equal(Secret, r.Reason));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => svc.GetListAsync(new FirearmUseFilter(), Trainee("a1").Build()));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => svc.GetListAsync(new FirearmUseFilter(),
                Leader("p1").AsPartner(PartnerAgency.DoJ, PartnerRank.Chief).Build()));
    }

    [Fact]
    public async Task GetListAsync_FiltersByAgentAndByPeriod()
    {
        using var ctx = new SqliteTestContext();
        SeedAgent(ctx, "a1", Rank.Trainee);
        SeedAgent(ctx, "a2", Rank.Trainee);
        SeedUse(ctx, "a1", new DateTime(2026, 9, 1, 8, 0, 0, DateTimeKind.Utc));
        SeedUse(ctx, "a1", new DateTime(2026, 10, 1, 8, 0, 0, DateTimeKind.Utc));
        SeedUse(ctx, "a2", new DateTime(2026, 10, 2, 8, 0, 0, DateTimeKind.Utc));
        var (svc, _) = Build(ctx);

        var byAgent = await svc.GetListAsync(new FirearmUseFilter(AgentId: "a1"), Leader().Build());
        // the end is exclusive: the caller passes the day after an inclusive "Bis"
        var byPeriod = await svc.GetListAsync(
            new FirearmUseFilter(FromUtc: new DateTime(2026, 10, 1, 0, 0, 0, DateTimeKind.Utc),
                ToUtc: new DateTime(2026, 10, 2, 0, 0, 0, DateTimeKind.Utc)),
            Leader().Build());

        Assert.Equal(2, byAgent.Count);
        Assert.All(byAgent, r => Assert.Equal("a1", r.AgentId));
        Assert.Equal("a1", Assert.Single(byPeriod).AgentId);
    }

    [Fact]
    public async Task GetListAsync_FiltersByHomeDivision_DerivedHomesAndTheBoardIncluded()
    {
        using var ctx = new SqliteTestContext();
        SeedAgent(ctx, "member", Rank.Trainee, Division.Id);
        SeedAgent(ctx, "hrt", Rank.SpecialAgent, Division.Hrt);
        SeedAgent(ctx, "hrt-old", Rank.SpecialAgent, null, a => a.IsTRU = true);
        SeedAgent(ctx, "board", Rank.AssistantDirector, Division.Hrt);
        foreach (var id in new[] { "member", "hrt", "hrt-old", "board" })
        {
            SeedUse(ctx, id);
        }
        var (svc, _) = Build(ctx);

        var inHrt = await svc.GetListAsync(new FirearmUseFilter(Division: Division.Hrt), Leader().Build());
        var inId = await svc.GetListAsync(new FirearmUseFilter(Division: Division.Id), Leader().Build());

        Assert.Equal(["board", "hrt", "hrt-old"], inHrt.Select(r => r.AgentId).Order(StringComparer.Ordinal));
        // a Board member keeps the home division they return to
        var board = Assert.Single(inHrt, r => r.AgentId == "board");
        Assert.True(board.IsBoard);
        Assert.Equal(Division.Hrt, board.Home);
        Assert.Equal("member", Assert.Single(inId).AgentId);
    }


    [Fact]
    public async Task GetListAsync_DivisionFilterLeavesOutHiddenTeamLeadsAndPartners()
    {
        using var ctx = new SqliteTestContext();
        SeedAgent(ctx, "member", Rank.Trainee, Division.Id);
        SeedAgent(ctx, "tl", Rank.SpecialAgent, Division.Id, a => { a.IsTeamLead = true; a.IsAdmin = true; });
        SeedAgent(ctx, "partner", Rank.SpecialAgent, Division.Id, a => a.PartnerAgency = PartnerAgency.LSPD);
        foreach (var id in new[] { "member", "tl", "partner" })
        {
            SeedUse(ctx, id);
        }
        var (svc, _) = Build(ctx);

        var listed = await svc.GetListAsync(new FirearmUseFilter(Division: Division.Id), Leader().Build());

        Assert.Equal("member", Assert.Single(listed).AgentId);
    }
    [Fact]
    public async Task GetForAgentAsync_OwnFileForTheAgent_AnyFileForTheLeadershipRead_NobodyElse()
    {
        using var ctx = new SqliteTestContext();
        SeedAgent(ctx, "a1", Rank.Trainee);
        SeedAgent(ctx, "a2", Rank.Trainee);
        SeedUse(ctx, "a1");
        var (svc, _) = Build(ctx);

        var own = await svc.GetForAgentAsync("a1", Trainee("a1").Build());
        var byLeader = await svc.GetForAgentAsync("a1", Leader().Build());
        var bySupervision = await svc.GetForAgentAsync("a1", OnlyReader());

        Assert.Equal(Secret, Assert.Single(own).Reason);
        Assert.Single(byLeader);
        Assert.Single(bySupervision);
        // a colleague below the leadership, a partner and a citizen read neither the file nor its absence
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.GetForAgentAsync("a1", Trainee("a2").Build()));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => svc.GetForAgentAsync("a1", Trainee("a1").AsPartner(PartnerAgency.LSMD, PartnerRank.Member).Build()));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => svc.GetForAgentAsync("a1", ClaimsPrincipalBuilder.Agent("a1").WithStatus(AgentStatus.Civilian).Build()));
    }

    [Fact]
    public async Task GetForAgentAsync_ADeletedReportIsNotListed()
    {
        using var ctx = new SqliteTestContext();
        SeedAgent(ctx, "a1", Rank.Trainee);
        SeedUse(ctx, "a1");
        SeedUse(ctx, "a1", configure: r => { r.IsDeleted = true; r.DeletedAt = DateTime.UtcNow; });
        var (svc, _) = Build(ctx);

        Assert.Single(await svc.GetForAgentAsync("a1", Trainee("a1").Build()));
    }

    [Fact]
    public async Task GetAgentOptionsAsync_ListsOnlyAgentsWithAReport_ForTheLeadershipRead()
    {
        using var ctx = new SqliteTestContext();
        SeedAgent(ctx, "a1", Rank.Trainee);
        SeedAgent(ctx, "a2", Rank.Trainee);
        SeedUse(ctx, "a1");
        var (svc, _) = Build(ctx);

        var options = await svc.GetAgentOptionsAsync(Leader().Build());

        Assert.Equal("a1", Assert.Single(options).Id);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.GetAgentOptionsAsync(Trainee("a1").Build()));
    }

    // ---------- deleting ----------

    [Fact]
    public async Task DeleteAsync_LeadershipRemovesAnotherAgentsReport_AndTheRowSaysSo()
    {
        using var ctx = new SqliteTestContext();
        SeedAgent(ctx, "a1", Rank.Trainee);
        SeedAgent(ctx, "lead", Rank.SectionChief);
        var row = SeedUse(ctx, "a1");
        var (svc, _) = Build(ctx);

        Assert.True(Assert.Single(await svc.GetListAsync(new FirearmUseFilter(), Leader().Build())).MayDelete);
        await svc.DeleteAsync(row.Id, Leader().Build());

        Assert.Equal(0, Count(ctx));
    }

    [Fact]
    public async Task DeleteAsync_NeverReachesTheLeadersOwnReport()
    {
        using var ctx = new SqliteTestContext();
        SeedAgent(ctx, "lead", Rank.SectionChief);
        SeedAgent(ctx, "other", Rank.SectionChief);
        var own = SeedUse(ctx, "lead");
        var (svc, _) = Build(ctx);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.DeleteAsync(own.Id, Leader("lead").Build()));
        // the button is gone for the owner and there for a colleague of the leadership
        Assert.False(Assert.Single(await svc.GetListAsync(new FirearmUseFilter(), Leader("lead").Build())).MayDelete);
        Assert.True(Assert.Single(await svc.GetListAsync(new FirearmUseFilter(), Leader("other").Build())).MayDelete);
        Assert.Equal(1, Count(ctx));

        // an admin is no exception to the rule for their own report
        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => svc.DeleteAsync(own.Id, Leader("lead").AsAdmin().Build()));
        await svc.DeleteAsync(own.Id, Leader("other").Build());
        Assert.Equal(0, Count(ctx));
    }

    [Fact]
    public async Task DeleteAsync_RefusesWhoIsNotLeadershipWithWriteAccess()
    {
        using var ctx = new SqliteTestContext();
        SeedAgent(ctx, "a1", Rank.Trainee);
        SeedAgent(ctx, "a2", Rank.Trainee);
        var row = SeedUse(ctx, "a1");
        var (svc, _) = Build(ctx);
        ClaimsPrincipal[] refused =
        [
            Trainee("a2").Build(),
            // the report's own author is no leadership either
            Trainee("a1").Build(),
            // read-only supervision reads the list but never deletes
            OnlyReader(),
            Leader("demo").AsDemo().Build(),
            Leader("p1").AsPartner(PartnerAgency.DoJ, PartnerRank.Chief).Build(),
        ];

        foreach (var actor in refused)
        {
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.DeleteAsync(row.Id, actor));
        }

        Assert.Equal(1, Count(ctx));
        Assert.False(Assert.Single(await svc.GetListAsync(new FirearmUseFilter(), OnlyReader())).MayDelete);
    }

    [Fact]
    public async Task DeleteAsync_AnUnknownReportIsNotFound()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _) = Build(ctx);

        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.DeleteAsync("gibtsnicht", Leader().Build()));
    }

    // ---------- trash ----------

    [Fact]
    public async Task GetTrashAsync_ReturnsOnlyDeletedReports_WithTheirAgent()
    {
        using var ctx = new SqliteTestContext();
        SeedAgent(ctx, "a1", Rank.Trainee);
        SeedUse(ctx, "a1");
        var gone = SeedUse(ctx, "a1", configure: r => { r.IsDeleted = true; r.DeletedAt = DateTime.UtcNow; });
        var (svc, _) = Build(ctx);

        var trash = await svc.GetTrashAsync();

        var item = Assert.Single(trash);
        Assert.Equal(gone.Id, item.Id);
        Assert.Equal("Codename-a1", item.Agent?.Codename);
    }

    [Fact]
    public async Task RestoreAsync_LeadershipBringsTheReportBack_NobodyElseDoes()
    {
        using var ctx = new SqliteTestContext();
        SeedAgent(ctx, "a1", Rank.Trainee);
        var gone = SeedUse(ctx, "a1", configure: r =>
        {
            r.IsDeleted = true;
            r.DeletedAt = DateTime.UtcNow;
            r.DeletedById = "lead";
        });
        var (svc, _) = Build(ctx);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.RestoreAsync(gone.Id, Trainee("a1").Build()));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.RestoreAsync(gone.Id, OnlyReader()));
        Assert.Single(await svc.GetTrashAsync());

        await svc.RestoreAsync(gone.Id, Leader().Build());

        Assert.Empty(await svc.GetTrashAsync());
        using var db = ctx.NewContext();
        var restored = Assert.Single(db.FirearmUses);
        Assert.False(restored.IsDeleted);
        Assert.Null(restored.DeletedAt);
        Assert.Null(restored.DeletedById);
    }

    [Fact]
    public async Task RestoreAsync_AnUnknownReportIsNotFound()
    {
        using var ctx = new SqliteTestContext();
        var (svc, _) = Build(ctx);

        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.RestoreAsync("gibtsnicht", Leader().Build()));
    }
}
