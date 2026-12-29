using System.Security.Claims;
using NOOSE_Website.Components.Common.Shared;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Tests.Components;

/// <summary>Level filter of the lists.</summary>
public sealed class ClearanceFilterTests
{
    private static ClaimsPrincipal Giu()
        => ClaimsPrincipalBuilder.Agent().WithRank(Rank.SpecialAgent).WithDepartment(Department.Giu);

    [Theory]
    [InlineData(DocumentClassification.DepartmentGiu, true)]
    [InlineData(DocumentClassification.Sap, true)]
    [InlineData(DocumentClassification.None, true)]
    [InlineData(DocumentClassification.DepartmentCiu, false)]
    [InlineData(DocumentClassification.Leadership, false)]
    public void A_level_from_the_address_is_dropped_when_the_viewer_cannot_read_it(DocumentClassification level, bool kept)
        => Assert.Equal(kept ? level : null, ClearanceFilter.Readable(level, Giu()));

    [Fact]
    public void Before_the_viewer_is_known_the_address_counts()
    {
        Assert.Equal(DocumentClassification.Leadership, ClearanceFilter.Readable(DocumentClassification.Leadership, null));
        Assert.Null(ClearanceFilter.Readable(null, Giu()));
    }
}
