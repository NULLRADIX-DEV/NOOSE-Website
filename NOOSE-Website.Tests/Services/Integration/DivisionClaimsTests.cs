using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NOOSE_Website.Authorization;
using NOOSE_Website.Components.Account;
using NOOSE_Website.Data.Entities;
using NOOSE_Website.Data.Entities.Agents;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Tests.Infrastructure;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>What the login claims factory writes for a row and what the principal reads back.</summary>
public class DivisionClaimsTests
{
    /// <summary>The production factory over the account row, like every sign-in and every watcher run.</summary>
    private static async Task<ClaimsPrincipal> BuildAsync(Agent agent, params AgentClearanceGrant[] grants)
    {
        using var ctx = new SqliteTestContext();
        await using var db = ctx.NewContext();
        db.Users.Add(agent);
        db.AgentClearanceGrants.AddRange(grants);
        await db.SaveChangesAsync();

        var users = new UserManager<Agent>(new UserStore<Agent>(db), Options.Create(new IdentityOptions()),
            new PasswordHasher<Agent>(), [], [], new UpperInvariantLookupNormalizer(),
            new IdentityErrorDescriber(), null!, NullLogger<UserManager<Agent>>.Instance);
        var roles = new RoleManager<IdentityRole>(new RoleStore<IdentityRole>(db), [],
            new UpperInvariantLookupNormalizer(), new IdentityErrorDescriber(),
            NullLogger<RoleManager<IdentityRole>>.Instance);
        var factory = new AgentClaimsPrincipalFactory(users, roles, Options.Create(new IdentityOptions()),
            new ConfigurationBuilder().Build(), ctx.Factory);
        return await factory.CreateAsync(agent);
    }

    private static Agent Row(Rank? rank, Division? division, bool isTru, Action<Agent>? cfg = null)
        => Seed.Agent("a", rank ?? Rank.Trainee, configure: a =>
        {
            a.Rank = rank;
            a.Division = division;
            a.IsTRU = isTru;
            a.SecurityStamp = Guid.NewGuid().ToString();
            cfg?.Invoke(a);
        });

    [Fact]
    public async Task HrtMember_RoundTripsDivisionAndTru()
    {
        var user = await BuildAsync(Row(Rank.SpecialAgent, Division.Hrt, isTru: true));

        Assert.Equal(Division.Hrt, user.GetDivision());
        Assert.True(user.IsTRU());
        Assert.False(user.IsBoard());
        Assert.Equal(Rank.SpecialAgent, user.GetRank());
    }

    [Fact]
    public async Task Id_RoundTripsWithoutTru()
    {
        var user = await BuildAsync(Row(Rank.SpecialAgent, Division.Id, isTru: false));

        Assert.Equal(Division.Id, user.GetDivision());
        Assert.False(user.IsTRU());
    }

    /// <summary>An unmigrated CTD row reads as the ID.</summary>
    [Fact]
    public async Task DissolvedCtd_ReadsAsId()
    {
        var user = await BuildAsync(Row(Rank.SpecialAgent, Division.Ctd, isTru: false));

        Assert.Equal(Division.Id, user.GetDivision());
        Assert.False(user.IsTRU());
    }

    /// <summary>The Board keeps its home division but is never TRU, even when the column still says so.</summary>
    [Fact]
    public async Task BoardMember_KeepsTheHomeAndIsNeverTru()
    {
        var user = await BuildAsync(Row(Rank.Director, Division.Hrt, isTru: true));

        Assert.Equal(Division.Hrt, user.GetDivision());
        Assert.False(user.IsTRU());
        Assert.True(user.IsBoard());
    }

    /// <summary>A row from before the division column: the legacy TRU flag still says where the agent belongs.</summary>
    [Fact]
    public async Task LegacyRow_DerivesTheHomeFromTheTruFlag()
    {
        var tru = await BuildAsync(Row(Rank.SeniorSpecialAgent, null, isTru: true));
        var plain = await BuildAsync(Row(Rank.SpecialAgent, null, isTru: false));

        Assert.Equal(Division.Hrt, tru.GetDivision());
        Assert.True(tru.IsTRU());
        Assert.Equal(Division.Id, plain.GetDivision());
        Assert.False(plain.IsTRU());
    }

    [Fact]
    public async Task HrtBelowSpecialAgent_ReadsAsId()
    {
        var user = await BuildAsync(Row(Rank.Trainee, Division.Hrt, isTru: true));

        Assert.Equal(Division.Id, user.GetDivision());
        Assert.False(user.IsTRU());
    }

    [Fact]
    public async Task Partner_CarriesNoDivision()
    {
        var user = await BuildAsync(Row(null, Division.Hrt, isTru: true, a =>
        {
            a.PartnerAgency = PartnerAgency.LSPD;
            a.PartnerRank = PartnerRank.Member;
        }));

        Assert.Null(user.GetDivision());
        Assert.False(user.IsTRU());
        Assert.Null(user.FindFirst(AgentClaimTypes.Division));
    }

    [Fact]
    public async Task AccountWithoutRank_CarriesNoDivision()
    {
        var user = await BuildAsync(Row(null, null, isTru: false, a => a.Status = AgentStatus.Civilian));

        Assert.Null(user.FindFirst(AgentClaimTypes.Division));
        Assert.False(user.IsBoard());
    }

    // ---- clearance grants ----

    private static AgentClearanceGrant Grant(string agentId, ClearanceProgram program, DateTime? until, bool deleted = false)
        => new()
        {
            AgentId = agentId,
            Program = program,
            GrantedAt = DateTime.UtcNow,
            ValidUntil = until,
            IsDeleted = deleted,
        };

    /// <summary>A day ahead at whole seconds, so the claim text can be compared exactly after the database round trip.</summary>
    private static DateTime Tomorrow()
    {
        var at = DateTime.UtcNow.AddDays(1);
        return new DateTime(at.Year, at.Month, at.Day, at.Hour, at.Minute, at.Second, DateTimeKind.Utc);
    }

    [Fact]
    public async Task ActiveGrants_BecomeOneClaimEach()
    {
        var until = Tomorrow();

        var user = await BuildAsync(Row(Rank.SpecialAgent, Division.Id, isTru: false),
            Grant("a", ClearanceProgram.Aap, null), Grant("a", ClearanceProgram.Rap, until));

        string[] expected = ["1|", AgentPrincipalExtensions.ClearanceClaimValue(ClearanceProgram.Rap, until)];
        Assert.Equal(expected,
            user.FindAll(AgentClaimTypes.Clearance).Select(c => c.Value).Order(StringComparer.Ordinal).ToArray());
        Assert.True(user.HoldsProgram(ClearanceProgram.Aap, DateTime.UtcNow));
        Assert.True(user.HoldsProgram(ClearanceProgram.Rap, DateTime.UtcNow));
        Assert.True(ClearanceScope.From(user).CanSee(DocumentClassification.Tru));
    }

    [Fact]
    public async Task EndedGrant_CarriesNoClaim()
    {
        var user = await BuildAsync(Row(Rank.SpecialAgent, Division.Id, isTru: false),
            Grant("a", ClearanceProgram.Rap, DateTime.UtcNow.AddMinutes(-1)));

        Assert.Null(user.FindFirst(AgentClaimTypes.Clearance));
        Assert.False(ClearanceScope.From(user).CanSee(DocumentClassification.Tru));
    }

    [Fact]
    public async Task RevokedGrant_CarriesNoClaim()
    {
        var user = await BuildAsync(Row(Rank.SpecialAgent, Division.Id, isTru: false),
            Grant("a", ClearanceProgram.Aap, null, deleted: true));

        Assert.Null(user.FindFirst(AgentClaimTypes.Clearance));
    }

    [Fact]
    public async Task GrantOfAnotherAgent_IsNotCarried()
    {
        var user = await BuildAsync(Row(Rank.SpecialAgent, Division.Id, isTru: false),
            Grant("b", ClearanceProgram.Rap, null));

        Assert.Null(user.FindFirst(AgentClaimTypes.Clearance));
    }

    [Fact]
    public async Task NoGrant_CarriesNoClaim()
    {
        var user = await BuildAsync(Row(Rank.SpecialAgent, Division.Id, isTru: false));

        Assert.Null(user.FindFirst(AgentClaimTypes.Clearance));
    }

    // ---- departments ----

    [Theory]
    [InlineData(Department.Doa, "1")]
    [InlineData(Department.Giu, "2")]
    [InlineData(Department.Ciu, "3")]
    public async Task Department_RoundTripsThroughTheClaim(Department department, string raw)
    {
        var user = await BuildAsync(Row(Rank.SpecialAgent, Division.Id, isTru: false, a => a.Department = department));

        Assert.Equal(raw, user.FindFirst(AgentClaimTypes.Department)?.Value);
        Assert.Equal("noose:department", AgentClaimTypes.Department);
        Assert.Equal(department, user.GetDepartment());
    }

    /// <summary>The department never follows the division.</summary>
    [Fact]
    public async Task Department_IsIndependentOfTheDivision()
    {
        var hrt = await BuildAsync(Row(Rank.SpecialAgent, Division.Hrt, isTru: true, a => a.Department = Department.Giu));
        var id = await BuildAsync(Row(Rank.SpecialAgent, Division.Id, isTru: false, a => a.Department = Department.Giu));

        Assert.Equal(Department.Giu, hrt.GetDepartment());
        Assert.Equal(Department.Giu, id.GetDepartment());
        Assert.Equal(Division.Hrt, hrt.GetDivision());
        Assert.Equal(Division.Id, id.GetDivision());
    }

    /// <summary>The Board keeps its stored department.</summary>
    [Fact]
    public async Task BoardMember_KeepsTheStoredDepartment()
    {
        var user = await BuildAsync(Row(Rank.Director, Division.Hrt, isTru: false, a => a.Department = Department.Ciu));

        Assert.True(user.IsBoard());
        Assert.Equal(Department.Ciu, user.GetDepartment());
    }

    /// <summary>A legacy agent without a department carries no claim.</summary>
    [Fact]
    public async Task NoDepartment_CarriesNoClaimAndReadsAsNull()
    {
        var user = await BuildAsync(Row(Rank.SpecialAgent, Division.Id, isTru: false));

        Assert.Null(user.FindFirst(AgentClaimTypes.Department));
        Assert.Null(user.GetDepartment());
    }

    [Fact]
    public async Task Trainee_CarriesNoDepartment()
    {
        var user = await BuildAsync(Row(Rank.Trainee, null, isTru: false));

        Assert.Null(user.FindFirst(AgentClaimTypes.Department));
        Assert.Null(user.GetDepartment());
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("0")]
    [InlineData("4")]
    [InlineData("-1")]
    public void GetDepartment_MalformedOrUnknownValueReadsAsNull(string raw)
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(AgentClaimTypes.Department, raw)], "test"));

        Assert.Null(principal.GetDepartment());
    }

    [Fact]
    public void GetDepartment_NoClaimReadsAsNull()
        => Assert.Null(new ClaimsPrincipal(new ClaimsIdentity("test")).GetDepartment());

    /// <summary>The demo visitor is a Director, and leadership holds no department.</summary>
    [Fact]
    public void DemoPrincipal_HoldsNoDepartment()
        => Assert.Null(DemoIdentity.BuildPrincipal().GetDepartment());
}
