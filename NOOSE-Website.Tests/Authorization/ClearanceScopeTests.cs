using System.Security.Claims;
using NOOSE_Website.Authorization;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Authorization;

public class ClearanceScopeTests
{
    private static readonly string[] Internal =
        ["Trainee", "SA GIU", "HRT", "Administration", "DSC", "SC", "AD", "Admin", "Supervision"];

    private static readonly string[] Everyone = [.. Internal, "Partner", "Inactive", "Rankless"];

    private static readonly string[] SeesAll = ["AD", "Admin", "Supervision"];

    private static ClaimsPrincipalBuilder Member(Rank rank) => ClaimsPrincipalBuilder.Agent().WithRank(rank);

    private static ClaimsPrincipal Viewer(string name) => name switch
    {
        "Trainee" => Member(Rank.Trainee),
        "SA GIU" => Member(Rank.SpecialAgent).WithDepartment(Department.Giu),
        "HRT" => Member(Rank.SpecialAgent).AsTru().AsDivision(Division.Hrt),
        "Administration" => Member(Rank.SpecialAgent).AsHrb(),
        "DSC" => Member(Rank.DeputySectionChief),
        "SC" => Member(Rank.SectionChief),
        "AD" => Member(Rank.AssistantDirector),
        "Admin" => Member(Rank.SpecialAgent).AsAdmin(),
        "Supervision" => Member(Rank.SpecialAgent).AsTeamLead(),
        "Partner" => ClaimsPrincipalBuilder.Agent().AsPartner(PartnerAgency.LSPD, PartnerRank.Member),
        "Inactive" => Member(Rank.SpecialAgent).WithStatus(AgentStatus.Blocked)
            .AsTru().AsHrb().WithDepartment(Department.Giu),
        "Rankless" => ClaimsPrincipalBuilder.Agent().AsTru().AsHrb().WithDepartment(Department.Giu),
        _ => throw new ArgumentOutOfRangeException(nameof(name), name, "Unknown viewer."),
    };

    private static ClearanceScope Scope(string name) => ClearanceScope.From(Viewer(name));

    /// <summary>One row per viewer, expected true for the viewers named in <paramref name="seeing"/>.</summary>
    private static void AddRows(TheoryData<string, DocumentClassification, bool, bool> data,
        DocumentClassification level, bool onSap, string[] seeing, string[]? viewers = null)
    {
        foreach (var viewer in viewers ?? Everyone)
        {
            data.Add(viewer, level, onSap, seeing.Contains(viewer));
        }
    }

    public static TheoryData<string, DocumentClassification, bool, bool> MatrixRows()
    {
        var data = new TheoryData<string, DocumentClassification, bool, bool>();
        AddRows(data, DocumentClassification.None, false, Everyone);
        AddRows(data, DocumentClassification.Fap, false, Internal);
        AddRows(data, DocumentClassification.Leadership, false, SeesAll);
        AddRows(data, DocumentClassification.Tru, false, [.. SeesAll, "HRT"]);
        AddRows(data, DocumentClassification.Hrb, false, [.. SeesAll, "Administration"]);
        AddRows(data, DocumentClassification.Sap, false, SeesAll);
        AddRows(data, DocumentClassification.Sap, true, Internal);
        AddRows(data, DocumentClassification.DepartmentDoa, false, SeesAll);
        AddRows(data, DocumentClassification.DepartmentGiu, false, [.. SeesAll, "SA GIU"]);
        AddRows(data, DocumentClassification.DepartmentCiu, false, SeesAll);
        return data;
    }

    [Fact]
    public void Default_scope_sees_only_open()
    {
        foreach (var level in Enum.GetValues<DocumentClassification>())
        {
            Assert.Equal(level == DocumentClassification.None, default(ClearanceScope).CanSee(level));
            Assert.Equal(level == DocumentClassification.None, default(ClearanceScope).CanSee(level, onSapList: true));
        }
    }

    [Theory]
    [InlineData("Trainee", "None,Fap,Sap")]
    [InlineData("SA GIU", "None,Fap,Sap,DepartmentGiu")]
    [InlineData("HRT", "None,Fap,Tru,Sap")]
    [InlineData("Administration", "None,Fap,Hrb,Sap")]
    [InlineData("SC", "None,Fap,Sap")]
    [InlineData("AD", "None,Fap,Leadership,Tru,Hrb,Sap,DepartmentDoa,DepartmentGiu,DepartmentCiu")]
    [InlineData("Supervision", "None,Fap,Leadership,Tru,Hrb,Sap,DepartmentDoa,DepartmentGiu,DepartmentCiu")]
    [InlineData("Partner", "None")]
    [InlineData("Inactive", "None")]
    public void A_list_filter_offers_only_levels_the_viewer_can_see(string viewer, string expected)
        => Assert.Equal(expected, string.Join(",", Scope(viewer).ReadableOptions()));

    [Fact]
    public void The_stored_level_joins_the_options_in_picker_order_once()
    {
        var own = Scope("Trainee").AssignableOptions();

        Assert.Equal([DocumentClassification.None, DocumentClassification.Fap, DocumentClassification.Sap],
            ClearanceScope.WithStored(own, DocumentClassification.Sap));
        Assert.Equal(own, ClearanceScope.WithStored(own, DocumentClassification.Fap));
    }

    [Fact]
    public void An_undefined_level_is_hidden_even_from_a_viewer_who_sees_all()
        => Assert.False(Scope("Admin").CanSee((DocumentClassification)99));

    [Theory]
    [MemberData(nameof(MatrixRows))]
    public void Matrix(string viewer, DocumentClassification level, bool onSap, bool expected)
        => Assert.Equal(expected, Scope(viewer).CanSee(level, onSap));

    [Fact]
    public void A_partner_who_is_also_flagged_admin_still_reads_only_open()
    {
        var scope = ClearanceScope.From(ClaimsPrincipalBuilder.Agent()
            .AsPartner(PartnerAgency.DoJ, PartnerRank.Chief).AsAdmin());

        foreach (var level in Enum.GetValues<DocumentClassification>())
        {
            Assert.Equal(level == DocumentClassification.None, scope.CanSee(level));
            Assert.Equal(level == DocumentClassification.None, scope.CanSee(level, onSapList: true));
        }
    }

    [Theory]
    [InlineData("Trainee", "None,Fap")]
    [InlineData("SA GIU", "None,Fap,DepartmentGiu")]
    [InlineData("HRT", "None,Fap,Tru")]
    [InlineData("Administration", "None,Fap,Hrb")]
    [InlineData("DSC", "None,Fap,Sap")]
    [InlineData("SC", "None,Fap,Sap")]
    [InlineData("Supervision", "None")]
    [InlineData("Partner", "None")]
    [InlineData("Inactive", "None")]
    [InlineData("Rankless", "None")]
    public void Assignable_options(string viewer, string expected)
        => Assert.Equal(expected, string.Join(",", Scope(viewer).AssignableOptions()));

    [Theory]
    [InlineData("AD")]
    [InlineData("Admin")]
    public void Assignable_options_cover_all_nine_levels_for_the_board_and_admin(string viewer)
        => Assert.Equal(
            string.Join(",", Enum.GetValues<DocumentClassification>().OrderBy(level => level)),
            string.Join(",", Scope(viewer).AssignableOptions().OrderBy(level => level)));

    [Fact]
    public void Read_only_supervision_with_a_board_rank_still_gets_only_open()
    {
        var scope = ClearanceScope.From(Member(Rank.Director).AsTeamLead());

        Assert.True(scope.SeesAll);
        Assert.Equal("None", string.Join(",", scope.AssignableOptions()));
    }

    [Fact]
    public void Default_scope_offers_only_open()
        => Assert.Equal("None", string.Join(",", default(ClearanceScope).AssignableOptions()));

    [Fact]
    public void An_inactive_leadership_account_may_assign_only_open()
    {
        var scope = ClearanceScope.From(Member(Rank.DeputySectionChief).WithStatus(AgentStatus.Blocked));

        Assert.Equal("None", string.Join(",", scope.AssignableOptions()));
        foreach (var level in Enum.GetValues<DocumentClassification>())
        {
            Assert.Equal(level == DocumentClassification.None, scope.MayAssign(level));
        }
    }

    [Fact]
    public void A_default_scope_may_assign_only_open()
    {
        foreach (var level in Enum.GetValues<DocumentClassification>())
        {
            Assert.Equal(level == DocumentClassification.None, default(ClearanceScope).MayAssign(level));
        }
    }

    /// <summary>A rank-less admin sees every level already, so it keeps the full set instead of falling to Open.</summary>
    [Fact]
    public void An_admin_without_a_rank_keeps_every_level()
    {
        var scope = ClearanceScope.From(ClaimsPrincipalBuilder.Agent().AsAdmin());

        Assert.False(scope.IsInternal);
        Assert.True(scope.SeesAll);
        Assert.Equal(
            string.Join(",", Enum.GetValues<DocumentClassification>().OrderBy(level => level)),
            string.Join(",", scope.AssignableOptions().OrderBy(level => level)));
    }

    [Theory]
    [InlineData("DSC", DocumentClassification.Leadership, false)]
    [InlineData("AD", DocumentClassification.Leadership, true)]
    [InlineData("Admin", DocumentClassification.Leadership, true)]
    [InlineData("SA GIU", DocumentClassification.Sap, false)]
    [InlineData("DSC", DocumentClassification.Sap, true)]
    [InlineData("SA GIU", DocumentClassification.DepartmentCiu, false)]
    [InlineData("HRT", DocumentClassification.Hrb, false)]
    [InlineData("Inactive", DocumentClassification.Tru, false)]
    [InlineData("Rankless", DocumentClassification.DepartmentGiu, false)]
    [InlineData("Inactive", DocumentClassification.Fap, false)]
    [InlineData("Rankless", DocumentClassification.Fap, false)]
    [InlineData("Inactive", DocumentClassification.None, true)]
    [InlineData("Rankless", DocumentClassification.None, true)]
    public void May_assign(string viewer, DocumentClassification level, bool expected)
        => Assert.Equal(expected, Scope(viewer).MayAssign(level));

    [Theory]
    [InlineData(DocumentClassification.Leadership, DocumentClassification.Sap, true)]
    [InlineData(DocumentClassification.Sap, DocumentClassification.Leadership, false)]
    [InlineData(DocumentClassification.Fap, DocumentClassification.None, true)]
    [InlineData(DocumentClassification.Fap, DocumentClassification.Tru, false)]
    [InlineData(DocumentClassification.Fap, DocumentClassification.Sap, false)]
    [InlineData(DocumentClassification.Fap, DocumentClassification.DepartmentGiu, false)]
    [InlineData(DocumentClassification.Tru, DocumentClassification.Fap, true)]
    [InlineData(DocumentClassification.None, DocumentClassification.Fap, false)]
    public void Loosening(DocumentClassification old, DocumentClassification @new, bool expected)
        => Assert.Equal(expected, CriticalChange.LoosensSecrecy(old, @new));

    [Fact]
    public void Department_levels_map_both_ways()
    {
        foreach (var department in DepartmentDisplay.All)
        {
            var level = DocumentClassificationRules.ForDepartment(department);

            Assert.Equal(department, DocumentClassificationRules.DepartmentOf(level));
        }
        Assert.Null(DocumentClassificationRules.DepartmentOf(DocumentClassification.Sap));
    }

    [Fact]
    public void Stricter_orders_open_below_fap_below_the_restricted_siblings()
    {
        var levels = Enum.GetValues<DocumentClassification>();
        foreach (var a in levels)
        {
            foreach (var b in levels)
            {
                var restricted = new[] { a, b }.Where(DocumentClassificationRules.IsRestricted).Distinct().ToList();
                var expected = restricted.Count switch
                {
                    2 => DocumentClassification.Leadership,
                    1 => restricted[0],
                    _ => a == b ? a : DocumentClassification.Fap,
                };

                Assert.Equal(expected, DocumentClassificationRules.Stricter(a, b));
            }
        }
    }

    [Fact]
    public void Stricter_lets_nobody_read_more_than_both_sources()
    {
        var viewers = new[]
        {
            ClaimsPrincipalBuilder.Agent().WithRank(Rank.Trainee),
            ClaimsPrincipalBuilder.Agent().WithRank(Rank.SpecialAgent).AsTru(),
            ClaimsPrincipalBuilder.Agent().WithRank(Rank.SpecialAgent).AsHrb(),
            ClaimsPrincipalBuilder.Agent().WithRank(Rank.SpecialAgent).AsTru().AsHrb(),
            ClaimsPrincipalBuilder.Agent().WithRank(Rank.SpecialAgent).WithDepartment(Department.Doa),
            ClaimsPrincipalBuilder.Agent().WithRank(Rank.SectionChief).WithDepartment(Department.Giu).AsTru(),
            ClaimsPrincipalBuilder.Agent().WithRank(Rank.AssistantDirector),
            ClaimsPrincipalBuilder.Agent().AsTeamLead(),
            ClaimsPrincipalBuilder.Agent().AsPartner(PartnerAgency.LSPD, PartnerRank.Chief),
        }.Select(b => ClearanceScope.From(b)).ToList();
        var levels = Enum.GetValues<DocumentClassification>();

        foreach (var a in levels)
        {
            foreach (var b in levels)
            {
                var merged = DocumentClassificationRules.Stricter(a, b);
                foreach (var viewer in viewers)
                {
                    foreach (var listed in new[] { false, true })
                    {
                        Assert.True(!viewer.CanSee(merged, listed) || (viewer.CanSee(a, listed) && viewer.CanSee(b, listed)),
                            $"{a} + {b} = {merged}");
                    }
                }
            }
        }
    }

    [Theory]
    [InlineData(DocumentClassification.None, false, true)]
    [InlineData(DocumentClassification.Leadership, true, false)]
    [InlineData(DocumentClassification.Tru, true, false)]
    [InlineData(DocumentClassification.Hrb, true, false)]
    [InlineData(DocumentClassification.Fap, false, true)]
    [InlineData(DocumentClassification.Sap, true, false)]
    [InlineData(DocumentClassification.DepartmentDoa, true, false)]
    [InlineData(DocumentClassification.DepartmentGiu, true, false)]
    [InlineData(DocumentClassification.DepartmentCiu, true, false)]
    public void Restricted_and_channel_safe_levels(DocumentClassification level, bool restricted, bool channelSafe)
    {
        Assert.Equal(restricted, DocumentClassificationRules.IsRestricted(level));
        Assert.Equal(channelSafe, DocumentClassificationRules.IsChannelSafe(level));
    }

    [Fact]
    public void Chip_label_is_empty_only_for_an_open_record()
    {
        foreach (var level in Enum.GetValues<DocumentClassification>())
        {
            Assert.Equal(level == DocumentClassification.None, DocumentClassificationDisplay.ChipLabel(level).Length == 0);
        }
    }
}
