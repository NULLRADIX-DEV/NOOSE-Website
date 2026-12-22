using System.Security.Claims;
using NOOSE_Website.Data.Entities;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;
using NOOSE_Website.Tests.Infrastructure;

namespace NOOSE_Website.Tests.Services;

/// <summary>Columns of the personnel board and who may move a card where.</summary>
public class PersonnelBoardTests
{
    private static Agent Row(Rank? rank, Division? division = Division.Id, Department? department = null,
        AgentStatus status = AgentStatus.Active)
        => Seed.Agent("ziel", configure: a =>
        {
            a.Rank = rank;
            a.Division = division;
            a.IsTRU = DivisionRules.IsTru(rank, division);
            a.Department = department;
            a.Status = status;
        });

    private static ClaimsPrincipal User(Rank rank, Division division = Division.Id, bool hrb = false)
        => ClaimsPrincipalBuilder.Agent().WithRank(rank).AsDivision(division).AsHrb(hrb).Build();

    private static readonly PersonnelBoardGrouping[] Groupings = Enum.GetValues<PersonnelBoardGrouping>();

    [Fact]
    public void Every_agent_sits_in_exactly_one_shown_column()
    {
        var agents = RankDisplay.All.Select(r => Row(r))
            .Append(Row(Rank.SpecialAgent, Division.Hrt, Department.Giu))
            .Append(Row(null, null, status: AgentStatus.Pending))
            .ToList();

        foreach (var grouping in Groupings)
        {
            var columns = PersonnelBoard.Columns(agents, grouping, User(Rank.Trainee));

            Assert.Equal(columns.Count, columns.Select(c => c.Key).Distinct().Count());
            Assert.Equal(agents.Count, columns.Sum(c => c.Count));
        }
    }

    [Theory]
    [InlineData(Rank.Trainee, null, PersonnelBoard.TraineeKey)]
    [InlineData(Rank.SpecialAgent, null, PersonnelBoard.PendingKey)]
    [InlineData(Rank.SpecialAgent, Department.Giu, "dep-Giu")]
    [InlineData(Rank.DeputySectionChief, null, PersonnelBoard.LeadershipKey)]
    [InlineData(Rank.Director, null, PersonnelBoard.LeadershipKey)]
    [InlineData(null, null, PersonnelBoard.NoRankKey)]
    public void Department_column_follows_rank_and_department(Rank? rank, Department? department, string expected)
        => Assert.Equal(expected, PersonnelBoard.ColumnOf(Row(rank, department: department), PersonnelBoardGrouping.Department));

    [Fact]
    public void Division_column_seats_the_board_apart_from_its_home()
    {
        Assert.Equal(PersonnelBoard.BoardKey, PersonnelBoard.ColumnOf(Row(Rank.Director, Division.Hrt), PersonnelBoardGrouping.Division));
        Assert.Equal("abt-Hrt", PersonnelBoard.ColumnOf(Row(Rank.SpecialAgent, Division.Hrt), PersonnelBoardGrouping.Division));
        Assert.Equal("abt-Id", PersonnelBoard.ColumnOf(Row(Rank.SpecialAgent), PersonnelBoardGrouping.Division));
    }

    [Fact]
    public void Column_keys_resolve_back_to_their_value()
    {
        Assert.All(RankDisplay.All, r => Assert.Equal(r, PersonnelBoard.RankOf(PersonnelBoard.Key(r))));
        Assert.All(DepartmentDisplay.All, d => Assert.Equal(d, PersonnelBoard.DepartmentOf(PersonnelBoard.Key(d))));
        Assert.All(DivisionDisplay.All, d => Assert.Equal(d, PersonnelBoard.DivisionOf(PersonnelBoard.Key(d))));
        Assert.Null(PersonnelBoard.RankOf(PersonnelBoard.NoRankKey));
        Assert.Null(PersonnelBoard.DepartmentOf(PersonnelBoard.PendingKey));
        Assert.Null(PersonnelBoard.DivisionOf(PersonnelBoard.BoardKey));
    }

    [Fact]
    public void Empty_columns_show_only_to_those_who_may_fill_them()
    {
        Agent[] agents = [Row(Rank.SpecialAgent, department: Department.Giu)];

        Assert.Equal(["rang-SpecialAgent"],
            PersonnelBoard.Columns(agents, PersonnelBoardGrouping.Rank, User(Rank.SpecialAgent)).Select(c => c.Key));
        Assert.Equal(RankDisplay.All.Reverse().Select(PersonnelBoard.Key),
            PersonnelBoard.Columns(agents, PersonnelBoardGrouping.Rank, User(Rank.Director)).Select(c => c.Key));
    }

    [Fact]
    public void A_division_lead_moves_ranks_only_in_the_own_division_and_below_the_ceiling()
    {
        var chief = User(Rank.SectionChief);
        var target = PersonnelBoard.Key(Rank.SeniorSpecialAgent);

        Assert.True(PersonnelBoard.MayMove(Row(Rank.SpecialAgent), target, PersonnelBoardGrouping.Rank, chief));
        Assert.False(PersonnelBoard.MayMove(Row(Rank.SpecialAgent, Division.Hrt), target, PersonnelBoardGrouping.Rank, chief));
        Assert.False(PersonnelBoard.MayMove(Row(Rank.SpecialAgent), PersonnelBoard.Key(Rank.DeputySectionChief),
            PersonnelBoardGrouping.Rank, chief));
        Assert.False(PersonnelBoard.MayMove(Row(Rank.SpecialAgent), PersonnelBoard.Key(Department.Giu),
            PersonnelBoardGrouping.Department, chief));
        Assert.False(PersonnelBoard.MayMove(Row(Rank.SpecialAgent), PersonnelBoard.Key(Division.Hrt),
            PersonnelBoardGrouping.Division, chief));
    }

    [Fact]
    public void The_administration_moves_departments_and_nothing_else()
    {
        var admin = User(Rank.SpecialAgent, hrb: true);
        var row = Row(Rank.SpecialAgent, department: Department.Giu);

        Assert.True(PersonnelBoard.MayMove(row, PersonnelBoard.Key(Department.Doa), PersonnelBoardGrouping.Department, admin));
        Assert.False(PersonnelBoard.MayMove(row, PersonnelBoard.PendingKey, PersonnelBoardGrouping.Department, admin));
        Assert.False(PersonnelBoard.MayMove(Row(Rank.Trainee), PersonnelBoard.Key(Department.Doa), PersonnelBoardGrouping.Department, admin));
        Assert.False(PersonnelBoard.MayMove(Row(Rank.SectionChief), PersonnelBoard.Key(Department.Doa), PersonnelBoardGrouping.Department, admin));
        Assert.False(PersonnelBoard.MayMove(row, PersonnelBoard.Key(Rank.SeniorSpecialAgent), PersonnelBoardGrouping.Rank, admin));
        Assert.False(PersonnelBoard.MayMove(row, PersonnelBoard.Key(Division.Hrt), PersonnelBoardGrouping.Division, admin));
    }

    [Fact]
    public void The_board_moves_divisions_but_never_a_trainee_into_the_hrt_or_a_board_seat()
    {
        var director = User(Rank.Director);
        var hrt = PersonnelBoard.Key(Division.Hrt);

        Assert.True(PersonnelBoard.MayMove(Row(Rank.SpecialAgent), hrt, PersonnelBoardGrouping.Division, director));
        Assert.False(PersonnelBoard.MayMove(Row(Rank.Trainee), hrt, PersonnelBoardGrouping.Division, director));
        Assert.False(PersonnelBoard.MayMove(Row(Rank.AssistantDirector), hrt, PersonnelBoardGrouping.Division, director));
        Assert.False(PersonnelBoard.MayMove(Row(Rank.SpecialAgent), PersonnelBoard.BoardKey, PersonnelBoardGrouping.Division, director));
    }

    [Fact]
    public void Nobody_moves_a_card_onto_its_own_column_or_an_account_that_is_not_active()
    {
        var director = User(Rank.Director);

        Assert.False(PersonnelBoard.MayMove(Row(Rank.SpecialAgent), PersonnelBoard.Key(Rank.SpecialAgent),
            PersonnelBoardGrouping.Rank, director));
        Assert.False(PersonnelBoard.MayMove(Row(null, null, status: AgentStatus.Pending), PersonnelBoard.Key(Rank.Trainee),
            PersonnelBoardGrouping.Rank, director));
    }

    [Fact]
    public void Supervision_and_demo_never_move_a_card()
    {
        ClaimsPrincipal[] readers =
        [
            ClaimsPrincipalBuilder.Agent().WithRank(Rank.Director).AsHrb().AsTeamLead().Build(),
            ClaimsPrincipalBuilder.Agent().WithRank(Rank.Director).AsHrb().AsDemo().Build(),
        ];
        var row = Row(Rank.SpecialAgent, department: Department.Giu);

        foreach (var reader in readers)
        {
            Assert.False(PersonnelBoard.MayMove(row, PersonnelBoard.Key(Rank.SeniorSpecialAgent), PersonnelBoardGrouping.Rank, reader));
            Assert.False(PersonnelBoard.MayMove(row, PersonnelBoard.Key(Department.Doa), PersonnelBoardGrouping.Department, reader));
            Assert.False(PersonnelBoard.MayMove(row, PersonnelBoard.Key(Division.Hrt), PersonnelBoardGrouping.Division, reader));
        }
    }

    [Theory]
    [InlineData("Division", PersonnelBoardGrouping.Division)]
    [InlineData("99", PersonnelBoardGrouping.Rank)]
    [InlineData(null, PersonnelBoardGrouping.Rank)]
    public void An_unknown_grouping_falls_back_to_the_rank(string? stored, PersonnelBoardGrouping expected)
        => Assert.Equal(expected, PersonnelBoard.ParseGrouping(stored));
}
