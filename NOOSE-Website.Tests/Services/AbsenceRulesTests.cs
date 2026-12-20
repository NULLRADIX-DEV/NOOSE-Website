using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Services;

public class AbsenceRulesTests
{
    private static readonly DateTime Now = new(2026, 12, 20, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateOnly Today = new(2026, 12, 20);

    [Fact]
    public void Leadership_and_the_Administration_manage_absences()
    {
        Assert.True(AbsenceRules.MayManage(ClaimsPrincipalBuilder.Agent("l").WithRank(Rank.DeputySectionChief).Build()));
        Assert.True(AbsenceRules.MayManage(ClaimsPrincipalBuilder.Agent("h").WithRank(Rank.Trainee).AsHrb().Build()));
        Assert.True(AbsenceRules.MayManage(ClaimsPrincipalBuilder.Agent("a").AsAdmin().Build()));
        Assert.False(AbsenceRules.MayManage(ClaimsPrincipalBuilder.Agent("s").WithRank(Rank.SpecialAgentInCharge).Build()));
    }

    [Fact]
    public void An_owner_changes_running_entries_and_fresh_ones()
    {
        // running, old entry
        Assert.True(AbsenceRules.OwnerMayChange(Today, Now.AddDays(-30), Today, Now));
        // lapsed but fresh
        Assert.True(AbsenceRules.OwnerMayChange(Today.AddDays(-5), Now.AddHours(-23), Today, Now));
        // lapsed and old
        Assert.False(AbsenceRules.OwnerMayChange(Today.AddDays(-1), Now.AddHours(-25), Today, Now));
    }
}
