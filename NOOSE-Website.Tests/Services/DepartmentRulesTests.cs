using NOOSE_Website.Data.Entities;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;
using NOOSE_Website.Tests.Infrastructure;

namespace NOOSE_Website.Tests.Services;

/// <summary>Unit tests for the department rules.</summary>
public class DepartmentRulesTests
{
    private static Agent Row(Rank? rank, AgentStatus status = AgentStatus.Active, Department? department = null,
        Action<Agent>? cfg = null)
        => Seed.Agent("a", rank ?? Rank.Trainee, status, a =>
        {
            a.Rank = rank;
            a.Department = department;
            cfg?.Invoke(a);
        });

    [Fact]
    public void MinimumRank_IsSpecialAgent()
        => Assert.Equal(Rank.SpecialAgent, DepartmentRules.MinimumRank);

    [Fact]
    public void CeilingRank_IsTheLeadershipFloor()
    {
        Assert.Equal(Rank.DeputySectionChief, DepartmentRules.CeilingRank);
        Assert.Equal(RankRules.LeadershipFloor, DepartmentRules.CeilingRank);
    }

    [Theory]
    [InlineData(Rank.SpecialAgent)]
    [InlineData(Rank.SeniorSpecialAgent)]
    [InlineData(Rank.AssistantSpecialAgentInCharge)]
    [InlineData(Rank.SpecialAgentInCharge)]
    public void MayHold_FromSpecialAgentUpToSpecialAgentInCharge(Rank rank)
        => Assert.True(DepartmentRules.MayHold(rank));

    [Theory]
    [InlineData(Rank.DeputySectionChief)]
    [InlineData(Rank.SectionChief)]
    [InlineData(Rank.AssistantDirector)]
    [InlineData(Rank.DeputyDirector)]
    [InlineData(Rank.Director)]
    public void MayHold_NotForTheLeadership(Rank rank)
        => Assert.False(DepartmentRules.MayHold(rank));

    [Fact]
    public void MayHold_NotATraineeNorAnAccountWithoutRank()
    {
        Assert.False(DepartmentRules.MayHold(Rank.Trainee));
        Assert.False(DepartmentRules.MayHold(null));
    }

    [Theory]
    [InlineData(Rank.SpecialAgent)]
    [InlineData(Rank.SeniorSpecialAgent)]
    [InlineData(Rank.AssistantSpecialAgentInCharge)]
    [InlineData(Rank.SpecialAgentInCharge)]
    public void IsRequired_FromSpecialAgentUpToSpecialAgentInCharge(Rank rank)
        => Assert.True(DepartmentRules.IsRequired(rank));

    [Theory]
    [InlineData(Rank.DeputySectionChief)]
    [InlineData(Rank.SectionChief)]
    [InlineData(Rank.AssistantDirector)]
    [InlineData(Rank.DeputyDirector)]
    [InlineData(Rank.Director)]
    public void IsRequired_NotForTheLeadership(Rank rank)
        => Assert.False(DepartmentRules.IsRequired(rank));

    [Fact]
    public void IsRequired_NotForATraineeNorAnAccountWithoutRank()
    {
        Assert.False(DepartmentRules.IsRequired(Rank.Trainee));
        Assert.False(DepartmentRules.IsRequired(null));
    }

    [Theory]
    [InlineData(Rank.SpecialAgent, Department.Doa)]
    [InlineData(Rank.SeniorSpecialAgent, Department.Giu)]
    [InlineData(Rank.SpecialAgentInCharge, Department.Ciu)]
    public void Normalize_KeepsTheRequestFromSpecialAgentToSpecialAgentInCharge(Rank rank, Department requested)
        => Assert.Equal(requested, DepartmentRules.Normalize(rank, requested));

    [Theory]
    [InlineData(Rank.DeputySectionChief)]
    [InlineData(Rank.SectionChief)]
    [InlineData(Rank.AssistantDirector)]
    [InlineData(Rank.Director)]
    public void Normalize_NoneForTheLeadershipWhateverIsRequested(Rank rank)
        => Assert.Null(DepartmentRules.Normalize(rank, Department.Giu));

    [Fact]
    public void Normalize_NoneBelowSpecialAgentWhateverIsRequested()
        => Assert.Null(DepartmentRules.Normalize(Rank.Trainee, Department.Ciu));

    [Fact]
    public void Normalize_NoneWithoutRank()
        => Assert.Null(DepartmentRules.Normalize(null, Department.Doa));

    [Fact]
    public void Normalize_StaysEmptyWhenNothingIsRequested()
        => Assert.Null(DepartmentRules.Normalize(Rank.SpecialAgent, null));

    // ---- IsPending ----

    [Fact]
    public void IsPending_ActiveInternalSpecialAgentWithoutDepartment()
        => Assert.True(DepartmentRules.IsPending(Row(Rank.SpecialAgent)));

    [Theory]
    [InlineData(Rank.DeputySectionChief)]
    [InlineData(Rank.SectionChief)]
    [InlineData(Rank.AssistantDirector)]
    [InlineData(Rank.Director)]
    public void IsPending_NotTheLeadershipWithoutDepartment(Rank rank)
        => Assert.False(DepartmentRules.IsPending(Row(rank)));

    [Fact]
    public void IsPending_SpecialAgentInChargeWithoutDepartment()
        => Assert.True(DepartmentRules.IsPending(Row(Rank.SpecialAgentInCharge)));

    [Fact]
    public void IsPending_NotOnceTheDepartmentIsSet()
        => Assert.False(DepartmentRules.IsPending(Row(Rank.SpecialAgent, department: Department.Giu)));

    [Fact]
    public void IsPending_NotATrainee()
        => Assert.False(DepartmentRules.IsPending(Row(Rank.Trainee)));

    [Fact]
    public void IsPending_NotAnAccountWithoutRank()
        => Assert.False(DepartmentRules.IsPending(Row(null)));

    [Theory]
    [InlineData(AgentStatus.Pending)]
    [InlineData(AgentStatus.Blocked)]
    [InlineData(AgentStatus.Terminated)]
    [InlineData(AgentStatus.Applicant)]
    public void IsPending_OnlyForActiveAccounts(AgentStatus status)
        => Assert.False(DepartmentRules.IsPending(Row(Rank.SpecialAgent, status)));

    [Fact]
    public void IsPending_NotAPartner()
        => Assert.False(DepartmentRules.IsPending(Row(Rank.SpecialAgent, cfg: a => a.PartnerAgency = PartnerAgency.LSPD)));

    // ---- IsEntry ----

    [Theory]
    [InlineData(Rank.Trainee, Rank.SpecialAgent, true)]
    [InlineData(Rank.Trainee, Rank.Director, false)]
    [InlineData(Rank.SpecialAgent, Rank.SeniorSpecialAgent, false)]
    [InlineData(Rank.Director, Rank.SpecialAgent, true)]
    [InlineData(Rank.DeputySectionChief, Rank.SpecialAgentInCharge, true)]
    [InlineData(Rank.SectionChief, Rank.SeniorSpecialAgent, true)]
    [InlineData(Rank.AssistantDirector, Rank.SectionChief, false)]
    [InlineData(Rank.SectionChief, Rank.AssistantDirector, false)]
    [InlineData(Rank.SpecialAgentInCharge, Rank.DeputySectionChief, false)]
    [InlineData(Rank.SpecialAgent, Rank.Trainee, false)]
    [InlineData(Rank.Trainee, Rank.Trainee, false)]
    public void IsEntry_OnlyFromBelowSpecialAgentUpToIt(Rank before, Rank after, bool expected)
        => Assert.Equal(expected, DepartmentRules.IsEntry(before, after));

    [Fact]
    public void IsEntry_AnAccountWithoutRankEntersWithItsFirstDepartmentRank()
    {
        Assert.True(DepartmentRules.IsEntry(null, Rank.SpecialAgent));
        Assert.False(DepartmentRules.IsEntry(null, Rank.Trainee));
    }

    [Fact]
    public void RequireForRank_ThrowsFromSpecialAgentUpWithoutAnyDepartment()
    {
        var ex = Assert.Throws<InvalidOperationException>(
            () => DepartmentRules.RequireForRank(Rank.SpecialAgent, null, null));

        Assert.Equal(
            "Ab Special Agent bis Special Agent in Charge muss ein Department gewählt werden, die Führung hat keins.",
            ex.Message);
        Assert.Equal(DepartmentRules.RequiredMessage, ex.Message);
    }

    [Fact]
    public void RequireForRank_PassesWithTheRequestedDepartment()
        => DepartmentRules.RequireForRank(Rank.SpecialAgent, null, Department.Doa);

    [Fact]
    public void RequireForRank_PassesWithAStoredDepartment()
        => DepartmentRules.RequireForRank(Rank.SeniorSpecialAgent, Department.Ciu, null);

    [Fact]
    public void RequireForRank_PassesBelowSpecialAgentAndWithoutRank()
    {
        DepartmentRules.RequireForRank(Rank.Trainee, null, null);
        DepartmentRules.RequireForRank(null, null, null);
    }

    [Theory]
    [InlineData(Rank.DeputySectionChief)]
    [InlineData(Rank.SectionChief)]
    [InlineData(Rank.AssistantDirector)]
    [InlineData(Rank.DeputyDirector)]
    [InlineData(Rank.Director)]
    public void RequireForRank_PassesForTheLeadershipWithoutAnyDepartment(Rank rank)
        => DepartmentRules.RequireForRank(rank, null, null);

    [Fact]
    public void Normalize_TheLeadershipStaysWithoutDepartment()
        => Assert.Null(DepartmentRules.Normalize(Rank.DeputySectionChief, null));

    /// <summary>A legacy agent is not blocked on unrelated rank writes.</summary>
    [Fact]
    public void LegacyAgent_IsNoEntryAndStaysPending()
    {
        var legacy = Row(Rank.SpecialAgent);

        Assert.False(DepartmentRules.IsEntry(legacy.Rank, Rank.SeniorSpecialAgent));
        Assert.Null(DepartmentRules.Normalize(Rank.SeniorSpecialAgent, legacy.Department));
        Assert.True(DepartmentRules.IsPending(legacy));
    }

    // ---- labels ----

    [Fact]
    public void Label_ShortNameOrDash()
    {
        Assert.Equal("DOA", DepartmentRules.Label(Department.Doa));
        Assert.Equal("GIU", DepartmentRules.Label(Department.Giu));
        Assert.Equal("CIU", DepartmentRules.Label(Department.Ciu));
        Assert.Equal("—", DepartmentRules.Label(null));
    }

    [Fact]
    public void PendingLabel_IsTheChipText()
        => Assert.Equal("Department offen", DepartmentRules.PendingLabel);

    [Fact]
    public void Hint_NamesTheRangeAndTheLeadership()
        => Assert.Equal(
            "Von Special Agent bis Special Agent in Charge gehört jeder Agent zu einem Department, die Führung ab Deputy Section Chief hat keins.",
            DepartmentRules.Hint);

    [Fact]
    public void AssignDenied_NamesTheAdministrationDivision()
        => Assert.Equal("Departments ordnet die Administration Division zu.", DepartmentRules.AssignDenied);

    // ---- display ----

    [Fact]
    public void Display_NamesTheThreeDepartments()
    {
        Assert.Equal("Drug Observation Administration (DOA)", DepartmentDisplay.Name(Department.Doa));
        Assert.Equal("Gang Investigation Unit (GIU)", DepartmentDisplay.Name(Department.Giu));
        Assert.Equal("Criminal Investigation Unit (CIU)", DepartmentDisplay.Name(Department.Ciu));
        Assert.Equal("die Gang Investigation Unit (GIU)", DepartmentDisplay.WithArticle(Department.Giu));
        Assert.Equal(new[] { Department.Doa, Department.Giu, Department.Ciu }, DepartmentDisplay.All.ToArray());
    }

    [Fact]
    public void Display_ValuesNeverMove()
    {
        Assert.Equal(1, (int)Department.Doa);
        Assert.Equal(2, (int)Department.Giu);
        Assert.Equal(3, (int)Department.Ciu);
    }
}
