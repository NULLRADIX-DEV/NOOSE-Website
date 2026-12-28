using System.Security.Claims;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities;
using NOOSE_Website.Data.Entities.Administration;
using NOOSE_Website.Data.Entities.Agents;
using NOOSE_Website.Infrastructure.Audit;
using NOOSE_Website.Infrastructure.CurrentUser;
using NOOSE_Website.Infrastructure.Notifications;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Personnel;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Services;

/// <summary>Who grants AAP and RAP to a single agent, what a grant leaves behind, and who learns of it.</summary>
public sealed class ClearanceGrantServiceTests : IDisposable
{
    private const string Secret = "Einsatzlage am Containerhafen";

    private readonly SqliteTestContext _ctx = new();

    public ClearanceGrantServiceTests()
    {
        static Agent Row(string id, Rank rank, Division division = Division.Id, Action<Agent>? configure = null)
            => Seed.Agent(id, rank, configure: a =>
            {
                a.Codename = id;
                DivisionRules.Apply(a, division);
                configure?.Invoke(a);
            });

        using var db = _ctx.NewContext();
        db.Users.AddRange(
            Row("ad", Rank.AssistantDirector),
            Row("admin", Rank.SpecialAgent, configure: a => a.IsAdmin = true),
            Row("supervision", Rank.Director, configure: a => a.IsTeamLead = true),
            Row("hrt-sc", Rank.SectionChief, Division.Hrt),
            Row("hrt-dsc", Rank.DeputySectionChief, Division.Hrt),
            Row("hrt-sac", Rank.SpecialAgentInCharge, Division.Hrt),
            Row("id-dsc", Rank.DeputySectionChief),
            Row("adm-dsc", Rank.DeputySectionChief, configure: a => a.IsHRB = true),
            Row("adm-sac", Rank.SpecialAgentInCharge, configure: a => a.IsHRB = true),
            Row("operator", Rank.SpecialAgent, Division.Hrt, a => a.Department = Department.Giu),
            Row("agent", Rank.SpecialAgent),
            Row("blocked", Rank.SpecialAgent, configure: a => a.Status = AgentStatus.Blocked),
            Row("left", Rank.SpecialAgent, configure: a => a.Status = AgentStatus.Terminated),
            Row("rankless", Rank.SpecialAgent, configure: a => a.Rank = null),
            Row("partner", Rank.SpecialAgent, configure: a => { a.Rank = null; a.PartnerAgency = PartnerAgency.LSPD; }));
        db.SaveChanges();
    }

    public void Dispose() => _ctx.Dispose();

    /// <summary>The principal a login of this account gets, without its grants.</summary>
    private ClaimsPrincipal Login(string id)
    {
        using var db = _ctx.NewContext();
        var row = db.Users.AsNoTracking().Single(u => u.Id == id);
        return new ClaimsPrincipal(new ClaimsIdentity(AgentAccessClaims.Of(row, [])
            .Append(new Claim(ClaimTypes.NameIdentifier, id)).Append(new Claim(AgentClaimTypes.Codename, id)), "Test"));
    }

    // production interceptors
    private ClearanceGrantService Service() => new(new TestDbContextFactory(
        AuditChain.Options(_ctx, new AuditChain.FixedUser(new CurrentUserInfo("ad", "ad", false, false, false)))));

    private static DateTime InDays(int days) => DateTime.UtcNow.AddDays(days);

    private Task GrantAsync(string actor, ClearanceProgram program, string target = "agent", DateTime? until = null, string? reason = null)
        => Service().GrantAsync(target, program, until, reason, Login(actor));

    private string Stored(string agentId, ClearanceProgram program, DateTime? until = null, string? grantedBy = "ad")
    {
        using var db = _ctx.NewContext();
        var grant = new AgentClearanceGrant
        {
            AgentId = agentId, Program = program, GrantedById = grantedBy, GrantedAt = InDays(-3), ValidUntil = until, Reason = Secret,
        };
        db.AgentClearanceGrants.Add(grant);
        db.SaveChanges();
        return grant.Id;
    }

    private List<AgentClearanceGrant> Rows()
    {
        using var db = _ctx.NewContext();
        return db.AgentClearanceGrants.IgnoreQueryFilters().AsNoTracking().ToList();
    }

    private List<AuditLog> Log()
    {
        using var db = _ctx.NewContext();
        return db.AuditLogs.AsNoTracking().OrderBy(l => l.Id).ToList();
    }

    private (string? Security, string? Concurrency) Stamps(string id)
    {
        using var db = _ctx.NewContext();
        var row = db.Users.AsNoTracking().Single(u => u.Id == id);
        return (row.SecurityStamp, row.ConcurrencyStamp);
    }

    private static string[] Lines(IEnumerable<ClearanceHoldingView> holdings)
        => holdings.Select(h => $"{h.Program}: {h.Source}").ToArray();

    // ---- who may ----

    [Theory]
    [InlineData("hrt-sc")]
    [InlineData("hrt-dsc")]
    public async Task Hrt_lead_may_grant_rap_not_aap(string lead)
    {
        await GrantAsync(lead, ClearanceProgram.Rap);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => GrantAsync(lead, ClearanceProgram.Aap));

        var row = Assert.Single(Rows());
        Assert.Equal((ClearanceProgram.Rap, "agent", lead), (row.Program, row.AgentId, row.GrantedById));
    }

    [Fact]
    public async Task Admin_member_below_dsc_may_not_grant()
    {
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => GrantAsync("adm-sac", ClearanceProgram.Aap));
        await GrantAsync("adm-dsc", ClearanceProgram.Aap);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => GrantAsync("adm-dsc", ClearanceProgram.Rap));

        Assert.Equal(ClearanceProgram.Aap, Assert.Single(Rows()).Program);
    }

    [Theory]
    [InlineData("ad", true)]
    [InlineData("admin", true)]
    [InlineData("supervision", false)]
    [InlineData("id-dsc", false)]
    [InlineData("hrt-sac", false)]
    [InlineData("operator", false)]
    [InlineData("agent", false)]
    [InlineData("partner", false)]
    public async Task Both_programs_belong_to_the_board_and_admins(string actor, bool allowed)
    {
        foreach (var program in ClearanceGrantRules.Programs)
        {
            // button mirrors guard
            Assert.Equal(allowed, Login(actor).MayClearanceGrant(program));
            if (allowed)
            {
                await GrantAsync(actor, program, "hrt-sac");
            }
            else
            {
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() => GrantAsync(actor, program, "hrt-sac"));
            }
        }
        Assert.Equal(allowed ? 2 : 0, Rows().Count);
    }

    [Theory]
    [InlineData("hrt-sc", ClearanceProgram.Rap)]
    [InlineData("adm-dsc", ClearanceProgram.Aap)]
    [InlineData("ad", ClearanceProgram.Rap)]
    [InlineData("admin", ClearanceProgram.Aap)]
    public async Task The_row_decides_and_not_an_older_login(string actor, ClearanceProgram program)
    {
        var id = Stored("agent", program);
        var older = Login(actor);
        await using (var db = _ctx.NewContext())
        {
            var row = await db.Users.SingleAsync(u => u.Id == actor);
            row.Rank = Rank.SpecialAgentInCharge;
            row.IsAdmin = false;
            await db.SaveChangesAsync();
        }

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Service().GrantAsync("agent", program, null, null, older));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Service().RevokeAsync(id, older));
    }

    [Fact]
    public async Task An_account_that_is_gone_or_blocked_grants_nothing()
    {
        var older = Login("ad");
        await using (var db = _ctx.NewContext())
        {
            (await db.Users.SingleAsync(u => u.Id == "ad")).Status = AgentStatus.Blocked;
            await db.SaveChangesAsync();
        }

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Service().GrantAsync("agent", ClearanceProgram.Rap, null, null, older));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Service().GrantAsync("agent", ClearanceProgram.Rap, null, null,
            ClaimsPrincipalBuilder.Agent("ghost").AsAdmin().WithRank(Rank.Director)));
    }

    [Theory]
    [InlineData("ad")]
    [InlineData("admin")]
    [InlineData("hrt-sc")]
    public async Task Nobody_grants_to_themselves(string actor)
        => Assert.Equal(ClearanceGrantRules.SelfDenied, (await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => GrantAsync(actor, ClearanceProgram.Rap, actor))).Message);

    [Fact]
    public async Task A_reported_relationship_stops_grant_and_revoke()
    {
        var id = Stored("agent", ClearanceProgram.Rap);
        await using (var db = _ctx.NewContext())
        {
            db.AgentRelationships.Add(new AgentRelationship { AgentAId = "agent", AgentBId = "hrt-sc" });
            await db.SaveChangesAsync();
        }

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => GrantAsync("hrt-sc", ClearanceProgram.Rap));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Service().RevokeAsync(id, Login("hrt-sc")));
        await Service().RevokeAsync(id, Login("hrt-dsc"));
    }

    // ---- the grant ----

    [Theory]
    [InlineData("blocked")]
    [InlineData("left")]
    [InlineData("rankless")]
    [InlineData("partner")]
    [InlineData("supervision")]
    [InlineData("nobody")]
    public async Task Only_active_agents_with_a_rank_receive_one(string target)
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => GrantAsync("ad", ClearanceProgram.Rap, target));
        Assert.Empty(Rows());
    }

    [Fact]
    public async Task Grant_rotates_security_stamp()
    {
        var before = Stamps("agent");
        var other = Stamps("operator");

        await GrantAsync("ad", ClearanceProgram.Rap);

        Assert.NotEqual(before.Security, Stamps("agent").Security);
        Assert.NotEqual(before.Concurrency, Stamps("agent").Concurrency);
        Assert.Equal(other, Stamps("operator"));
    }

    [Fact]
    public async Task Past_valid_until_is_refused()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => GrantAsync("ad", ClearanceProgram.Rap, until: InDays(-1)));
        // now is past
        await Assert.ThrowsAsync<InvalidOperationException>(() => GrantAsync("ad", ClearanceProgram.Rap, until: DateTime.UtcNow));
        Assert.Empty(Rows());
    }

    [Fact]
    public async Task An_oversized_reason_is_refused_and_an_empty_one_is_none()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => GrantAsync("ad", ClearanceProgram.Rap, reason: new string('x', ClearanceGrantRules.MaxReasonLength + 1)));
        await GrantAsync("ad", ClearanceProgram.Rap, reason: "   ");

        Assert.Null(Assert.Single(Rows()).Reason);
    }

    [Fact]
    public async Task A_second_grant_changes_the_running_one()
    {
        var end = new DateTime(DateTime.UtcNow.Year + 1, 12, 24, 19, 0, 0, DateTimeKind.Utc);
        await GrantAsync("ad", ClearanceProgram.Rap, reason: Secret);
        var id = Assert.Single(Rows()).Id;

        await GrantAsync("hrt-sc", ClearanceProgram.Rap, until: end, reason: "Verlängert");

        var row = Assert.Single(Rows());
        Assert.Equal((id, end, "Verlängert", "hrt-sc"), (row.Id, row.ValidUntil, row.Reason, row.GrantedById));
        Assert.Equal([AuditAction.Created, AuditAction.Modified], Log().Select(l => l.Action));
        var change = Assert.Single(AuditDisplay.Parse(Log()[1].ChangesJson), c => c.Field == ClearanceGrantService.EndField);
        // winter time
        Assert.Equal((ClearanceGrantService.NoEnd, $"24.12.{end.Year} 20:00"), (change.Alt, change.New));
    }

    [Fact]
    public async Task An_ended_grant_stays_as_history_beside_the_new_one()
    {
        var old = Stored("agent", ClearanceProgram.Rap, InDays(-1));

        await GrantAsync("ad", ClearanceProgram.Rap, until: InDays(2));

        Assert.Equal(2, Rows().Count);
        var holdings = await Service().GetForAgentAsync("agent", Login("ad"));
        Assert.Equal(["Grundfreigabe", "running", "ended"],
            holdings.Select(h => h.GrantId is null ? h.Source : h.Ended ? "ended" : "running"));
        Assert.Equal(old, holdings[^1].GrantId);
        Assert.StartsWith("Einzelvergabe, abgelaufen am ", holdings[^1].Source, StringComparison.Ordinal);
    }

    /// <summary>Someone else saves the agent between the read and the save.</summary>
    private sealed class OtherWriter(string agentId) : SaveChangesInterceptor
    {
        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            await eventData.Context!.Database.ExecuteSqlAsync(
                $"UPDATE AspNetUsers SET ConcurrencyStamp = 'other' WHERE Id = {agentId}", cancellationToken);
            return result;
        }
    }

    [Fact]
    public async Task Two_writes_at_once_leave_one_behind()
    {
        var security = Stamps("agent").Security;
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_ctx.Connection)
            .AddInterceptors(new OtherWriter("agent")).Options;

        await Assert.ThrowsAsync<InvalidOperationException>(() => new ClearanceGrantService(new TestDbContextFactory(options))
            .GrantAsync("agent", ClearanceProgram.Rap, null, null, Login("ad")));

        Assert.Empty(Rows());
        Assert.Empty(Log());
        Assert.Equal(security, Stamps("agent").Security);
    }

    /// <summary>Notes which followed records each save would report.</summary>
    private sealed class FollowerProbe : SaveChangesInterceptor
    {
        private readonly WatchlistChangeInterceptor _watch = new(
            new AuditChain.FixedUser(CurrentUserInfo.System),
            new WatchlistDispatcher(Substitute.For<IServiceScopeFactory>(), NullLogger<WatchlistDispatcher>.Instance),
            NullLogger<WatchlistChangeInterceptor>.Instance);

        public List<(string Type, string Id)> Reported { get; } = [];

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            Reported.AddRange(_watch.Collect(eventData.Context!));
            return ValueTask.FromResult(result);
        }
    }

    [Fact]
    public async Task Followers_of_the_file_hear_of_changes_but_not_of_a_grant()
    {
        var probe = new FollowerProbe();
        var factory = new TestDbContextFactory(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_ctx.Connection)
            .AddInterceptors(probe).Options);
        var service = new ClearanceGrantService(factory);

        await service.GrantAsync("agent", ClearanceProgram.Rap, null, null, Login("ad"));
        await service.RevokeAsync(Assert.Single(Rows()).Id, Login("ad"));
        Assert.Empty(probe.Reported);

        // same stamps
        await using var db = factory.CreateDbContext();
        var row = await db.Users.SingleAsync(u => u.Id == "agent");
        row.SecurityStamp = "new";
        row.Codename = "Falke";
        await db.SaveChangesAsync();
        Assert.Equal([(nameof(Agent), "agent")], probe.Reported);
    }

    // ---- the revocation ----

    [Fact]
    public async Task Revoke_soft_deletes_and_audits()
    {
        await GrantAsync("ad", ClearanceProgram.Rap, reason: Secret);
        var id = Assert.Single(Rows()).Id;
        var before = Stamps("agent").Security;

        await Service().RevokeAsync(id, Login("hrt-sc"));

        var row = Assert.Single(Rows());
        Assert.True(row.IsDeleted);
        Assert.NotNull(row.DeletedAt);
        Assert.NotEqual(before, Stamps("agent").Security);
        // one per action
        var log = Log();
        Assert.Equal([AuditAction.Created, AuditAction.Deleted], log.Select(l => l.Action));
        Assert.All(log, l => Assert.Equal((nameof(AgentClearanceGrant), id), (l.EntityType, l.EntityId)));
        Assert.Equal("hrt-sc", log[1].AgentId);
        var fields = AuditDisplay.Parse(log[1].ChangesJson).ToDictionary(c => c.Field, c => c.Alt);
        Assert.Equal(("agent", "RAP", ClearanceGrantService.NoEnd), (fields[ClearanceGrantService.AgentField],
            fields[ClearanceGrantService.ProgramField], fields[ClearanceGrantService.EndField]));
        Assert.All(log, l => Assert.DoesNotContain("Containerhafen", l.ChangesJson!, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Revoking_follows_the_program_and_works_once()
    {
        var aap = Stored("agent", ClearanceProgram.Aap);
        var ended = Stored("agent", ClearanceProgram.Rap, InDays(-1));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Service().RevokeAsync(aap, Login("hrt-sc")));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Service().RevokeAsync(aap, Login("agent")));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Service().RevokeAsync(ended, Login("hrt-sc")));
        await Service().RevokeAsync(aap, Login("adm-dsc"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Service().RevokeAsync(aap, Login("adm-dsc")));

        Assert.False(Rows().Single(r => r.Id == ended).IsDeleted);
    }

    [Fact]
    public async Task A_blocked_agent_can_still_lose_a_grant()
    {
        var id = Stored("blocked", ClearanceProgram.Rap);

        await Service().RevokeAsync(id, Login("ad"));

        Assert.True(Assert.Single(Rows()).IsDeleted);
    }

    // ---- the holdings ----

    [Fact]
    public async Task Holdings_list_sources()
    {
        Stored("operator", ClearanceProgram.Aap, new DateTime(2999, 12, 24, 19, 0, 0, DateTimeKind.Utc));

        var holdings = await Service().GetForAgentAsync("operator", Login("ad"));

        Assert.Equal(["FAP: Grundfreigabe", "RAP: Division HRT", "GIU intern: Department GIU", "AAP: Einzelvergabe bis 24.12.2999 20:00"],
            Lines(holdings));
        var grant = holdings[^1];
        Assert.Equal((DocumentClassification.Hrb, ClearanceProgram.Aap, Secret, "ad"),
            (grant.Level, grant.Granted, grant.Reason, grant.GrantedBy));
        Assert.Equal("ad", grant.GrantedById);
    }

    [Fact]
    public async Task Office_and_membership_are_named()
    {
        var service = Service();

        Assert.Equal(["FAP: Grundfreigabe", "EAP: Amt (Board)"], Lines(await service.GetForAgentAsync("ad", Login("ad"))));
        Assert.Equal(["FAP: Grundfreigabe", "AAP: Administration Division"], Lines(await service.GetForAgentAsync("adm-sac", Login("ad"))));
        Assert.Empty(await service.GetForAgentAsync("left", Login("ad")));
        Assert.Empty(await service.GetForAgentAsync("partner", Login("ad")));
        Assert.Empty(await service.GetForAgentAsync("nobody", Login("ad")));
    }

    [Fact]
    public async Task The_supervision_is_never_named_as_granter()
    {
        Stored("agent", ClearanceProgram.Rap, grantedBy: "supervision");
        Stored("agent", ClearanceProgram.Aap, grantedBy: null);

        var holdings = await Service().GetForAgentAsync("agent", Login("ad"));

        Assert.All(holdings.Where(h => h.GrantId is not null), h => Assert.Equal((null, null), (h.GrantedBy, h.GrantedById)));
        Assert.Equal(3, holdings.Count);
    }

    [Fact]
    public async Task The_roster_costs_two_queries_and_leaves_ended_grants_out()
    {
        Stored("agent", ClearanceProgram.Rap, InDays(-1));
        Stored("agent", ClearanceProgram.Aap);
        Stored("operator", ClearanceProgram.Aap, InDays(1));
        var counter = new QueryCounter();
        var service = new ClearanceGrantService(counter.FactoryFor(_ctx));
        var viewer = Login("ad");
        counter.Reset();

        var all = await service.GetForAgentsAsync(["agent", "operator", "ad", "hrt-sc", "blocked", "partner"], viewer);

        Assert.Equal(2, counter.Commands);
        Assert.Equal(["FAP: Grundfreigabe", "AAP: Einzelvergabe"], Lines(all["agent"]));
        Assert.Equal(4, all["operator"].Count);
        Assert.Empty(all["blocked"]);
    }

    // ---- the readers ----

    [Theory]
    [InlineData("agent", "AAP,RAP")]
    [InlineData("ad", "AAP,RAP")]
    [InlineData("admin", "AAP,RAP")]
    [InlineData("supervision", "AAP,RAP")]
    [InlineData("adm-sac", "AAP,RAP")]
    [InlineData("hrt-sc", "RAP")]
    [InlineData("hrt-dsc", "RAP")]
    [InlineData("hrt-sac", "")]
    [InlineData("id-dsc", "")]
    [InlineData("operator", "")]
    [InlineData("partner", "")]
    public async Task Only_these_read_the_grants_of_an_agent(string reader, string expected)
    {
        var grants = new Dictionary<string, string>
        {
            ["AAP"] = Stored("agent", ClearanceProgram.Aap),
            ["RAP"] = Stored("agent", ClearanceProgram.Rap),
        };
        var viewer = Login(reader);
        var readable = expected.Split(',', StringSplitOptions.RemoveEmptyEntries);

        var holdings = await Service().GetForAgentAsync("agent", viewer);

        Assert.Equal(readable, holdings.Where(h => h.GrantId is not null).Select(h => h.Program).Order());
        Assert.Equal(expected.Length > 0, holdings.Count > 0);
        Assert.Equal(expected.Length > 0, ClearanceGrantAudience.Of(viewer).MayOpen("agent"));
        await using var db = _ctx.NewContext();
        foreach (var (program, id) in grants)
        {
            Assert.Equal(readable.Contains(program),
                await Visibility.IsRecordVisibleAsync(db, nameof(AgentClearanceGrant), id, ViewerScope.From(viewer)));
        }
    }

    [Theory]
    [InlineData("ad", 3)]
    [InlineData("supervision", 3)]
    [InlineData("adm-dsc", 3)]
    [InlineData("hrt-sc", 1)]
    [InlineData("id-dsc", 1)]
    [InlineData("hrt-dsc", 1)]
    public async Task The_change_log_shows_a_grant_to_the_same_readers(string reader, int rows)
    {
        await GrantAsync("ad", ClearanceProgram.Aap);
        await GrantAsync("ad", ClearanceProgram.Rap);
        await GrantAsync("ad", ClearanceProgram.Aap, "id-dsc");
        var log = new AuditLogQueryService(_ctx.Factory);

        var page = await log.QueryChangesAsync(new AuditLogFilter(), Login(reader));

        Assert.Equal((rows, rows), (page.Rows.Count, page.TotalCount));
        if (reader == "id-dsc")
        {
            Assert.Contains("id-dsc", page.Rows[0].ChangesJson!, StringComparison.Ordinal);
        }
        // no hidden kinds
        Assert.Equal(reader != "id-dsc", (await log.GetFilterOptionsAsync(Login(reader))).EntityTypes.Contains(nameof(AgentClearanceGrant)));
    }

    [Fact]
    public async Task A_revoked_grant_stays_in_the_log_of_its_readers_only()
    {
        await GrantAsync("ad", ClearanceProgram.Aap);
        await Service().RevokeAsync(Assert.Single(Rows()).Id, Login("ad"));
        var log = new AuditLogQueryService(_ctx.Factory);

        Assert.Equal(2, (await log.QueryChangesAsync(new AuditLogFilter(), Login("adm-dsc"))).TotalCount);
        Assert.Equal(0, (await log.QueryChangesAsync(new AuditLogFilter(), Login("hrt-sc"))).TotalCount);
    }

    [Fact]
    public async Task A_channel_never_learns_of_a_grant()
    {
        var id = Stored("agent", ClearanceProgram.Rap);
        var channel = Login("ad").ForChannel();

        Assert.Equal(default, ClearanceGrantAudience.Of(channel));
        Assert.Empty(await Service().GetForAgentAsync("agent", channel));
        await using var db = _ctx.NewContext();
        Assert.False(await Visibility.IsRecordVisibleAsync(db, nameof(AgentClearanceGrant), id, ViewerScope.From(channel)));
    }
}
