using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;
using NOOSE_Website.Tests.Infrastructure;

namespace NOOSE_Website.Tests.Services;

/// <summary>Who gets to edit a record in place, and the shared value normalisation.</summary>
public class InlineEditingRulesTests
{
    private static readonly System.Security.Claims.ClaimsPrincipal Admin =
        ClaimsPrincipalBuilder.Agent("admin").WithRank(Rank.SpecialAgent).AsAdmin().Build();

    private static readonly System.Security.Claims.ClaimsPrincipal Director =
        ClaimsPrincipalBuilder.Agent("dir").WithRank(Rank.Director).Build();

    private static readonly System.Security.Claims.ClaimsPrincipal Agent =
        ClaimsPrincipalBuilder.Agent("sa").WithRank(Rank.SpecialAgent).Build();

    [Fact]
    public void MayInline_Off_IsFalseForAdmin()
        => Assert.False(InlineEditingRules.MayInline(InlineEditingMode.Aus, Admin, DocumentClassification.None));

    [Fact]
    public void MayInline_AdminsOnly_TrueForAdmin_FalseForDirector()
    {
        Assert.True(InlineEditingRules.MayInline(InlineEditingMode.NurAdmins, Admin, DocumentClassification.None));
        Assert.False(InlineEditingRules.MayInline(InlineEditingMode.NurAdmins, Director, DocumentClassification.None));
    }

    [Fact]
    public void MayInline_All_TrueForWritingAgent()
        => Assert.True(InlineEditingRules.MayInline(InlineEditingMode.Alle, Agent, DocumentClassification.None));

    [Fact]
    public void MayInline_All_FalseForOnlyReader_Partner_Demo()
    {
        var reader = ClaimsPrincipalBuilder.Agent("r").WithRank(Rank.Director).AsTeamLead().Build();
        var partner = ClaimsPrincipalBuilder.Agent("p").AsPartner(PartnerAgency.LSPD, PartnerRank.Member).Build();
        var demo = ClaimsPrincipalBuilder.Agent("d").WithRank(Rank.Director).AsHrb().AsDemo().Build();

        Assert.False(InlineEditingRules.MayInline(InlineEditingMode.Alle, reader, DocumentClassification.None));
        Assert.False(InlineEditingRules.MayInline(InlineEditingMode.Alle, partner, DocumentClassification.None));
        Assert.False(InlineEditingRules.MayInline(InlineEditingMode.Alle, demo, DocumentClassification.None));
    }

    [Fact]
    public void MayInline_All_FalseWhenSecrecyHiddenFromUser()
    {
        Assert.False(InlineEditingRules.MayInline(InlineEditingMode.Alle, Agent, DocumentClassification.Leadership));
        Assert.True(InlineEditingRules.MayInline(InlineEditingMode.Alle, Director, DocumentClassification.Leadership));
    }

    [Fact]
    public void MayInline_Sap_FollowsTheRecordsOwnList()
    {
        Assert.False(InlineEditingRules.MayInline(InlineEditingMode.Alle, Agent, DocumentClassification.Sap));
        Assert.True(InlineEditingRules.MayInline(InlineEditingMode.Alle, Agent, DocumentClassification.Sap, onSapList: true));
        // the list opens SAP only
        Assert.False(InlineEditingRules.MayInline(InlineEditingMode.Alle, Agent, DocumentClassification.Leadership, onSapList: true));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Unsinn")]
    public void Parse_UnknownOrEmpty_IsOff(string? stored)
        => Assert.Equal(InlineEditingMode.Aus, InlineEditingRules.Parse(stored));

    [Fact]
    public void Parse_KnownName_RoundTrips()
        => Assert.Equal(InlineEditingMode.NurAdmins, InlineEditingRules.Parse("NurAdmins"));

    [Theory]
    [InlineData(null, null)]
    [InlineData("   ", null)]
    [InlineData("  Text ", "Text")]
    public void Normalize_WhitespaceIsNull(string? input, string? expected)
        => Assert.Equal(expected, InlineEditingRules.Normalize(input));

    [Fact]
    public void SecrecyBefore_TakesTheExpectedValue_NotTheStalePage()
        => Assert.Equal(DocumentClassification.Tru,
            InlineEditingRules.SecrecyBefore("Tru", DocumentClassification.Leadership));

    [Theory]
    [InlineData(null)]
    [InlineData("Unsinn")]
    public void SecrecyBefore_UnreadableExpected_FallsBack(string? expected)
        => Assert.Equal(DocumentClassification.Leadership,
            InlineEditingRules.SecrecyBefore(expected, DocumentClassification.Leadership));
}
