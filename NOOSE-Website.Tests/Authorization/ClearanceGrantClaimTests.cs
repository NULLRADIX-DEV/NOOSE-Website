using System.Security.Claims;
using NOOSE_Website.Authorization;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Tests.Authorization;

public class ClearanceGrantClaimTests
{
    private static readonly DateTime Now = new(2026, 12, 20, 12, 0, 0, DateTimeKind.Utc);

    private static ClaimsPrincipalBuilder Member() => ClaimsPrincipalBuilder.Agent().WithRank(Rank.SpecialAgent);

    private static ClearanceScope Scope(ClaimsPrincipal user) => ClearanceScope.From(user, Now);

    [Fact]
    public void Valid_rap_grant_counts()
    {
        var scope = Scope(Member().WithGrant(ClearanceProgram.Rap, Now.AddMinutes(1)));

        Assert.True(scope.HasRap);
        Assert.True(scope.CanSee(DocumentClassification.Tru));
        Assert.False(scope.CanSee(DocumentClassification.Hrb));
    }

    [Fact]
    public void Expired_rap_grant_in_claim_grants_nothing()
    {
        var scope = Scope(Member().WithGrant(ClearanceProgram.Rap, Now.AddMinutes(-1)));

        Assert.False(scope.HasRap);
        Assert.False(scope.CanSee(DocumentClassification.Tru));
    }

    [Fact]
    public void Open_ended_aap_grant_counts()
    {
        var scope = Scope(Member().WithGrant(ClearanceProgram.Aap, null));

        Assert.True(scope.HasAap);
        Assert.True(scope.CanSee(DocumentClassification.Hrb));
        Assert.False(scope.CanSee(DocumentClassification.Tru));
    }

    [Fact]
    public void Malformed_grant_claim_is_ignored()
    {
        var scope = Scope(Member().Raw(AgentClaimTypes.Clearance, "x|y"));

        Assert.False(scope.HasRap);
        Assert.False(scope.HasAap);
    }

    [Theory]
    [InlineData("")]
    [InlineData("2")]
    [InlineData("|")]
    [InlineData("0|")]
    [InlineData("3|")]
    [InlineData("-1|")]
    [InlineData("2|tomorrow")]
    [InlineData("2||")]
    [InlineData("2|2099-01-01T00:00:00Z|x")]
    public void Other_malformed_grant_values_grant_nothing(string value)
    {
        var user = Member().Raw(AgentClaimTypes.Clearance, value).Build();

        Assert.False(user.HoldsProgram(ClearanceProgram.Rap, Now));
        Assert.False(user.HoldsProgram(ClearanceProgram.Aap, Now));
    }

    [Fact]
    public void A_grant_ends_at_its_instant()
    {
        var user = Member().WithGrant(ClearanceProgram.Rap, Now).Build();

        Assert.False(user.HoldsProgram(ClearanceProgram.Rap, Now));
        Assert.True(user.HoldsProgram(ClearanceProgram.Rap, Now.AddTicks(-1)));
    }

    [Fact]
    public void Each_program_needs_its_own_grant()
    {
        var user = Member()
            .WithGrant(ClearanceProgram.Rap, Now.AddDays(1))
            .WithGrant(ClearanceProgram.Aap, Now.AddDays(-1))
            .Build();

        Assert.True(user.HoldsProgram(ClearanceProgram.Rap, Now));
        Assert.False(user.HoldsProgram(ClearanceProgram.Aap, Now));
    }

    [Fact]
    public void A_stamp_without_zone_reads_as_utc()
    {
        var user = Member().Raw(AgentClaimTypes.Clearance, "2|2026-12-20T12:00:01").Build();

        Assert.True(user.HoldsProgram(ClearanceProgram.Rap, Now));
        Assert.False(user.HoldsProgram(ClearanceProgram.Rap, Now.AddSeconds(1)));
    }

    [Fact]
    public void The_claim_value_is_the_program_number_and_the_end()
    {
        Assert.Equal("1|", AgentPrincipalExtensions.ClearanceClaimValue(ClearanceProgram.Aap, null));
        Assert.Equal("2|2026-12-21T09:30:00.0000000Z",
            AgentPrincipalExtensions.ClearanceClaimValue(ClearanceProgram.Rap, new DateTime(2026, 12, 21, 9, 30, 0, DateTimeKind.Utc)));
        // a column read back from the database carries no kind
        Assert.Equal("2|2026-12-21T09:30:00.0000000Z",
            AgentPrincipalExtensions.ClearanceClaimValue(ClearanceProgram.Rap, new DateTime(2026, 12, 21, 9, 30, 0, DateTimeKind.Unspecified)));
        Assert.Equal("noose:freigabe", AgentClaimTypes.Clearance);
    }

    [Fact]
    public void A_local_end_is_stamped_as_the_same_instant()
    {
        var local = new DateTime(2026, 12, 21, 9, 30, 0, DateTimeKind.Utc).ToLocalTime();

        Assert.Equal("2|2026-12-21T09:30:00.0000000Z",
            AgentPrincipalExtensions.ClearanceClaimValue(ClearanceProgram.Rap, local));
    }

    [Fact]
    public void A_stamp_with_offset_reads_as_its_instant()
    {
        var user = Member().Raw(AgentClaimTypes.Clearance, "2|2026-12-20T13:00:01.0000000+01:00").Build();

        Assert.True(user.HoldsProgram(ClearanceProgram.Rap, Now));
        Assert.False(user.HoldsProgram(ClearanceProgram.Rap, Now.AddSeconds(1)));
    }

    [Fact]
    public void A_grant_does_not_reach_an_account_that_is_not_internal()
    {
        var blocked = Scope(Member().WithStatus(AgentStatus.Blocked).WithGrant(ClearanceProgram.Rap, null));
        var rankless = Scope(ClaimsPrincipalBuilder.Agent().WithGrant(ClearanceProgram.Aap, null));
        var partner = Scope(ClaimsPrincipalBuilder.Agent().AsPartner(PartnerAgency.LSPD, PartnerRank.Member)
            .WithGrant(ClearanceProgram.Rap, null).WithGrant(ClearanceProgram.Aap, null));

        Assert.False(blocked.CanSee(DocumentClassification.Tru));
        Assert.False(rankless.CanSee(DocumentClassification.Hrb));
        Assert.False(partner.HasRap);
        Assert.False(partner.HasAap);
    }

    [Fact]
    public void The_flag_and_the_grant_are_two_ways_to_the_same_program()
    {
        var flagged = Scope(Member().AsTru());
        var granted = Scope(Member().WithGrant(ClearanceProgram.Rap, Now.AddDays(1)));
        var neither = Scope(Member());

        Assert.True(flagged.CanSee(DocumentClassification.Tru));
        Assert.True(granted.CanSee(DocumentClassification.Tru));
        Assert.False(neither.CanSee(DocumentClassification.Tru));
    }
}
