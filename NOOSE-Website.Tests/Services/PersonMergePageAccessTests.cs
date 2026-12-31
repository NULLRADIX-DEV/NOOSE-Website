using System.Security.Claims;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Services;

/// <summary>The merge page opens for exactly those the merge service serves.</summary>
public sealed class PersonMergePageAccessTests
{
    private static readonly IRouteAccessService Access = RouteAccessTestHost.Create();

    private static async Task<bool> MayOpenAsync(ClaimsPrincipal user)
        => (await Access.OpenableAsync(user, ["/personen/zusammenfuehren"])).Count == 1;

    [Fact]
    public async Task Leadership_with_write_access_opens_it()
        => Assert.True(await MayOpenAsync(ClaimsPrincipalBuilder.Agent("lead").WithRank(Rank.Director).Build()));

    [Fact]
    public async Task Everybody_else_is_refused()
    {
        ClaimsPrincipal[] refused =
        [
            ClaimsPrincipalBuilder.Agent("junior").WithRank(Rank.Trainee).Build(),
            ClaimsPrincipalBuilder.Agent("aufsicht").WithRank(Rank.Director).AsTeamLead().Build(),
            ClaimsPrincipalBuilder.Agent("demo").WithRank(Rank.Director).AsDemo().Build(),
            ClaimsPrincipalBuilder.Agent("partner").AsPartner(PartnerAgency.LSPD, PartnerRank.Member).Build(),
        ];

        foreach (var user in refused)
        {
            Assert.False(await MayOpenAsync(user));
        }
    }
}
