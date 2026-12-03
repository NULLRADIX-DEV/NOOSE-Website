using NOOSE_Website.Data.Entities;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;
using NOOSE_Website.Tests.Infrastructure;

namespace NOOSE_Website.Tests.Services;

/// <summary>Division membership, the HRT rank threshold, the Board by rank and the soft seat limits.</summary>
public class DivisionRulesTests
{
    // ---- Board ----

    [Theory]
    [MemberData(nameof(AllRanks))]
    public void IsBoard_FollowsTheBoardFloor(Rank rank)
        => Assert.Equal(rank >= DivisionRules.BoardFloor, DivisionRules.IsBoard(rank));

    [Fact]
    public void IsBoard_DirectorIsOnTheBoardAndSpecialAgentInChargeIsNot()
    {
        Assert.True(DivisionRules.IsBoard(Rank.Director));
        Assert.False(DivisionRules.IsBoard(Rank.SpecialAgentInCharge));
        Assert.False(DivisionRules.IsBoard(Rank.DeputySectionChief));
    }

    [Fact]
    public void IsBoard_WithoutRankIsFalse()
        => Assert.False(DivisionRules.IsBoard(null));

    public static TheoryData<Rank> AllRanks()
    {
        var data = new TheoryData<Rank>();
        foreach (var rank in Enum.GetValues<Rank>())
        {
            data.Add(rank);
        }
        return data;
    }

    // ---- Of ----

    [Fact]
    public void Of_StoredDivisionWins()
    {
        var unit = DivisionRules.Of(Rank.SpecialAgent, Division.Id, isTru: true);

        Assert.Equal(new OrgUnit(Division.Id, false), unit);
    }

    /// <summary>An unmigrated CTD row.</summary>
    [Fact]
    public void Of_TheDissolvedCtdReadsAsId()
        => Assert.Equal(new OrgUnit(Division.Id, false), DivisionRules.Of(Rank.SpecialAgent, Division.Ctd, isTru: false));

    [Fact]
    public void Of_EmptyDivisionOnARankedAccountDerivesFromTheLegacyTruFlag()
    {
        Assert.Equal(Division.Hrt, DivisionRules.Of(Rank.SpecialAgent, null, isTru: true).Home);
        Assert.Equal(Division.Id, DivisionRules.Of(Rank.SpecialAgent, null, isTru: false).Home);
    }

    [Fact]
    public void Of_BoardMemberKeepsTheHomeDivision()
    {
        var unit = DivisionRules.Of(Rank.Director, Division.Hrt, isTru: false);

        Assert.True(unit.IsBoard);
        Assert.Equal(Division.Hrt, unit.Home);
    }

    /// <summary>A row demoted by the old release keeps its HRT value but can no longer hold it.</summary>
    [Fact]
    public void Of_HrtBelowSpecialAgentReadsAsId()
        => Assert.Equal(Division.Id, DivisionRules.Of(Rank.Trainee, Division.Hrt, isTru: false).Home);

    [Fact]
    public void Of_AccountWithoutRankHasNoUnit()
        => Assert.True(DivisionRules.Of(null, Division.Id, isTru: false).IsNone);

    [Fact]
    public void Of_PartnerHasNoUnit()
    {
        var partner = Seed.Agent("p", Rank.SpecialAgent, configure: a =>
        {
            a.Rank = null;
            a.PartnerAgency = PartnerAgency.LSPD;
        });

        Assert.True(DivisionRules.Of(partner).IsNone);
    }

    // ---- Normalize / Apply ----

    [Fact]
    public void Normalize_WithoutRankIsNone()
        => Assert.Null(DivisionRules.Normalize(null, Division.Id));

    [Fact]
    public void Normalize_NothingRequestedMeansId()
        => Assert.Equal(Division.Id, DivisionRules.Normalize(Rank.Trainee, null));

    [Fact]
    public void Normalize_IdTakesTrainees()
        => Assert.Equal(Division.Id, DivisionRules.Normalize(Rank.Trainee, Division.Id));

    [Theory]
    [InlineData(Rank.Trainee)]
    [InlineData(Rank.SpecialAgent)]
    [InlineData(Rank.Director)]
    public void Normalize_TheDissolvedCtdBecomesId(Rank rank)
        => Assert.Equal(Division.Id, DivisionRules.Normalize(rank, Division.Ctd));

    [Fact]
    public void Normalize_HrtBelowSpecialAgentFallsBackToId()
        => Assert.Equal(Division.Id, DivisionRules.Normalize(Rank.Trainee, Division.Hrt));

    [Fact]
    public void Normalize_HrtFromSpecialAgentStays()
        => Assert.Equal(Division.Hrt, DivisionRules.Normalize(Rank.SpecialAgent, Division.Hrt));

    [Theory]
    [InlineData(Rank.SpecialAgent, Division.Hrt, true)]
    [InlineData(Rank.Director, Division.Hrt, false)]
    [InlineData(Rank.SpecialAgent, Division.Id, false)]
    public void IsTru_IsTheHrtBelowTheBoard(Rank rank, Division home, bool expected)
    {
        Assert.Equal(expected, DivisionRules.IsTru(rank, home));
        Assert.Equal(expected, DivisionRules.IsTru(DivisionRules.Of(rank, home, isTru: false)));
    }

    [Fact]
    public void Apply_WritesDivisionAndTruFromTheRank()
    {
        var agent = Seed.Agent("a", Rank.SpecialAgent);

        DivisionRules.Apply(agent, Division.Hrt);
        Assert.Equal(Division.Hrt, agent.Division);
        Assert.True(agent.IsTRU);

        agent.Rank = Rank.Director;
        DivisionRules.Apply(agent, Division.Hrt);
        Assert.Equal(Division.Hrt, agent.Division);
        Assert.False(agent.IsTRU);
    }

    [Fact]
    public void Clear_EmptiesDivisionAndTru()
    {
        var agent = Seed.Agent("a", Rank.SpecialAgent, configure: a => { a.Division = Division.Hrt; a.IsTRU = true; });

        DivisionRules.Clear(agent);

        Assert.Null(agent.Division);
        Assert.False(agent.IsTRU);
    }

    [Fact]
    public void Clear_EmptiesTheDepartmentToo()
    {
        var agent = Seed.Agent("a", Rank.SpecialAgent, configure: a =>
        {
            a.Division = Division.Hrt;
            a.IsTRU = true;
            a.Department = Department.Giu;
        });

        DivisionRules.Clear(agent);

        Assert.Null(agent.Department);
        Assert.Null(agent.Division);
        Assert.False(agent.IsTRU);
    }

    // ---- hold ----

    [Theory]
    [InlineData(Division.Id, Rank.Trainee, true)]
    [InlineData(Division.Ctd, Rank.Trainee, false)]
    [InlineData(Division.Ctd, Rank.Director, false)]
    [InlineData(Division.Hrt, Rank.Trainee, false)]
    [InlineData(Division.Hrt, Rank.SpecialAgent, true)]
    [InlineData(Division.Hrt, Rank.Director, true)]
    public void MayHold_OnlyTheHrtAsksForARank(Division division, Rank rank, bool expected)
        => Assert.Equal(expected, DivisionRules.MayHold(division, rank));

    [Theory]
    [InlineData(Division.Id)]
    [InlineData(Division.Ctd)]
    [InlineData(Division.Hrt)]
    public void MayHold_RanklessNeverMay(Division division)
        => Assert.False(DivisionRules.MayHold(division, null));

    [Fact]
    public void RequireMayHold_NamesTheDivisionAndTheRank()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => DivisionRules.RequireMayHold(Division.Hrt, Rank.Trainee));

        Assert.StartsWith("Das Hostage Rescue Team (HRT)", ex.Message, StringComparison.Ordinal);
        Assert.Contains("Special Agent", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RequireMayHold_RanklessAccountBelongsToNoDivision()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => DivisionRules.RequireMayHold(Division.Id, null));

        Assert.Contains("Dienstgrad", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RequireMayHold_RefusesTheDissolvedCtd()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => DivisionRules.RequireMayHold(Division.Ctd, Rank.SpecialAgent));

        Assert.Contains("aufgelöst", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RequireMayHold_PassesAtTheThreshold()
        => DivisionRules.RequireMayHold(Division.Hrt, Rank.SpecialAgent);

    [Fact]
    public void PickerHint_ExplainsTheClosedHrtForATrainee_AndIsEmptyOnceEveryDivisionIsOpen()
    {
        var hint = DivisionRules.PickerHint(Rank.Trainee);

        Assert.NotNull(hint);
        Assert.Equal(DivisionRules.HoldHint(Division.Hrt, Rank.Trainee), hint);
        Assert.Contains("Hostage Rescue Team", hint, StringComparison.Ordinal);
        Assert.Null(DivisionRules.PickerHint(Rank.SpecialAgent));
        Assert.Null(DivisionRules.PickerHint(Rank.Director));
    }

    [Fact]
    public void PickerHint_RanklessAccountHasNoDivisionToPick()
        => Assert.Contains("Dienstgrad", DivisionRules.PickerHint(null), StringComparison.Ordinal);

    [Fact]
    public void IsMember_BoardIsASeatOfItsOwnNotTheHomeDivision()
    {
        var operatorRow = Seed.Agent("op", Rank.SpecialAgent, configure: a => a.Division = Division.Hrt);
        var director = Seed.Agent("dir", Rank.Director, configure: a => a.Division = Division.Hrt);
        var legacyTru = Seed.Agent("tru", Rank.SpecialAgent, configure: a => a.IsTRU = true);

        Assert.True(DivisionRules.IsMember(operatorRow, Division.Hrt));
        Assert.False(DivisionRules.IsMember(operatorRow, Division.Id));
        Assert.False(DivisionRules.IsMember(director, Division.Hrt));
        Assert.True(DivisionRules.IsMember(legacyTru, Division.Hrt));
    }

    // ---- display and limits ----

    [Fact]
    public void DivisionDisplay_KnowsEveryDivision()
    {
        // CTD not offered
        Assert.Equal(new[] { Division.Id, Division.Hrt }, DivisionDisplay.All);
        Assert.Equal("Investigation Division (ID)", DivisionDisplay.Name(Division.Id));
        Assert.Equal("Counterterrorism Division (CTD, aufgelöst)", DivisionDisplay.Name(Division.Ctd));
        Assert.Equal("CTD (aufgelöst)", DivisionDisplay.Short(Division.Ctd));
        Assert.Equal("Hostage Rescue Team (HRT)", DivisionDisplay.Name(Division.Hrt));
        foreach (var division in DivisionDisplay.All)
        {
            Assert.NotEqual("—", DivisionDisplay.Short(division));
            Assert.NotEmpty(DivisionDisplay.Icon(division));
            Assert.NotEqual(MudBlazor.Color.Default, DivisionDisplay.Colour(division));
        }
    }

    [Fact]
    public void Limits_AreTheConceptNumbers()
    {
        Assert.Equal(27, DivisionDisplay.Limit(Division.Id));
        Assert.Equal(0, DivisionDisplay.Limit(Division.Ctd));
        Assert.Equal(9, DivisionDisplay.Limit(Division.Hrt));
        Assert.Equal(4, DivisionDisplay.BoardLimit);
        Assert.Equal(4, DivisionRules.Limit(new OrgUnit(Division.Id, IsBoard: true)));
        Assert.Equal(9, DivisionRules.Limit(new OrgUnit(Division.Hrt, IsBoard: false)));
    }

    [Fact]
    public void Label_SaysBoardWithTheHome()
    {
        Assert.Equal("ID", DivisionRules.Label(new OrgUnit(Division.Id, false)));
        Assert.Equal("Board (HRT)", DivisionRules.Label(new OrgUnit(Division.Hrt, true)));
        Assert.Equal("—", DivisionRules.Label(default));
    }

    [Fact]
    public void LongLabel_NamesTheDivisionOrTheBoardWithItsHome()
    {
        Assert.Equal("Hostage Rescue Team (HRT)", DivisionRules.LongLabel(new OrgUnit(Division.Hrt, false)));
        Assert.Equal("Board of Directors (Heimatabteilung: ID)", DivisionRules.LongLabel(new OrgUnit(Division.Id, true)));
        Assert.Equal("Board of Directors", DivisionRules.LongLabel(new OrgUnit(null, true)));
        Assert.Equal("—", DivisionRules.LongLabel(default));
    }

    [Fact]
    public void Colour_BoardAndEveryDivisionGetOneOfTheirOwn()
    {
        Assert.Equal(DivisionDisplay.BoardColour, DivisionRules.Colour(new OrgUnit(Division.Hrt, true)));
        Assert.Equal(DivisionDisplay.Colour(Division.Id), DivisionRules.Colour(new OrgUnit(Division.Id, false)));
        Assert.Equal(MudBlazor.Color.Default, DivisionRules.Colour(default));
    }

    [Fact]
    public void SameSeat_ABoardMemberHoldsOneWhateverTheHome()
    {
        Assert.True(DivisionRules.SameSeat(new OrgUnit(Division.Id, true), new OrgUnit(Division.Hrt, true)));
        Assert.False(DivisionRules.SameSeat(new OrgUnit(Division.Id, true), new OrgUnit(Division.Id, false)));
        Assert.True(DivisionRules.SameSeat(new OrgUnit(Division.Hrt, false), new OrgUnit(Division.Hrt, false)));
        Assert.False(DivisionRules.SameSeat(new OrgUnit(Division.Hrt, false), new OrgUnit(Division.Id, false)));
    }

    [Fact]
    public void RequireSeat_BelowTheLimitPasses()
        => DivisionRules.RequireSeat(new OrgUnit(Division.Hrt, false), takenByOthers: 8, confirmOverLimit: false);

    [Fact]
    public void RequireSeat_FullWithoutConfirmationThrowsTheGermanMessage()
    {
        var ex = Assert.Throws<DivisionLimitExceededException>(
            () => DivisionRules.RequireSeat(new OrgUnit(Division.Hrt, false), takenByOthers: 9, confirmOverLimit: false));

        Assert.Equal(9, ex.Taken);
        Assert.Equal(9, ex.Limit);
        Assert.StartsWith("Das Hostage Rescue Team (HRT) ist mit 9 von 9 Plätzen", ex.Message, StringComparison.Ordinal);
        Assert.Contains("Bestätigung", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RequireSeat_TheIdHoldsTwentySevenSeats()
    {
        DivisionRules.RequireSeat(new OrgUnit(Division.Id, false), takenByOthers: 26, confirmOverLimit: false);

        var ex = Assert.Throws<DivisionLimitExceededException>(
            () => DivisionRules.RequireSeat(new OrgUnit(Division.Id, false), takenByOthers: 27, confirmOverLimit: false));

        Assert.StartsWith("Die Investigation Division (ID) ist mit 27 von 27 Plätzen", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RequireSeat_FullWithConfirmationPasses()
        => DivisionRules.RequireSeat(new OrgUnit(Division.Hrt, false), takenByOthers: 12, confirmOverLimit: true);

    [Fact]
    public void RequireSeat_TheBoardHasItsOwnLimit()
    {
        var ex = Assert.Throws<DivisionLimitExceededException>(
            () => DivisionRules.RequireSeat(new OrgUnit(Division.Id, true), takenByOthers: 4, confirmOverLimit: false));

        Assert.StartsWith("Das Board of Directors ist mit 4 von 4 Plätzen", ex.Message, StringComparison.Ordinal);
    }

    // ---- counting ----

    private static async Task<int> CountAsync(SqliteTestContext ctx, OrgUnit unit, string? except = null)
    {
        await using var db = ctx.NewContext();
        return await DivisionRules.CountAsync(db.Users, unit, except);
    }

    [Fact]
    public async Task CountAsync_CountsSelectableAgentsOfTheUnitOnly()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.Users.AddRange(
                Seed.Agent("id-1", Rank.Trainee, configure: a => a.Division = Division.Id),
                Seed.Agent("id-2", Rank.SpecialAgent, configure: a => a.Division = Division.Id),
                Seed.Agent("hrt-1", Rank.SpecialAgent, configure: a => a.Division = Division.Hrt),
                Seed.Agent("blocked", Rank.SpecialAgent, AgentStatus.Blocked, a => a.Division = Division.Id),
                Seed.Agent("lead", Rank.SpecialAgent, configure: a => { a.Division = Division.Id; a.IsTeamLead = true; }),
                Seed.Agent("partner", Rank.SpecialAgent, configure: a =>
                {
                    a.Rank = null;
                    a.PartnerAgency = PartnerAgency.DoJ;
                }));
            db.SaveChanges();
        }

        Assert.Equal(2, await CountAsync(ctx, new OrgUnit(Division.Id, false)));
        Assert.Equal(1, await CountAsync(ctx, new OrgUnit(Division.Hrt, false)));
    }

    [Fact]
    public async Task CountAsync_CountsAnUnmigratedCtdRowInTheId()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.Users.Add(Seed.Agent("old", Rank.SpecialAgent, configure: a => a.Division = Division.Ctd));
            db.SaveChanges();
        }

        Assert.Equal(1, await CountAsync(ctx, new OrgUnit(Division.Id, false)));
        Assert.Equal(0, await CountAsync(ctx, new OrgUnit(Division.Ctd, false)));
    }

    [Fact]
    public async Task CountAsync_LeavesOutTheAgentBeingMoved()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.Users.AddRange(
                Seed.Agent("a", Rank.SpecialAgent, configure: x => x.Division = Division.Hrt),
                Seed.Agent("b", Rank.SpecialAgent, configure: x => x.Division = Division.Hrt));
            db.SaveChanges();
        }

        Assert.Equal(1, await CountAsync(ctx, new OrgUnit(Division.Hrt, false), except: "a"));
    }

    /// <summary>The Board counts as one unit by rank; its members hold no seat in their home division.</summary>
    [Fact]
    public async Task CountAsync_BoardMembersCountAsTheBoardNotTheirHome()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.Users.AddRange(
                Seed.Agent("director", Rank.Director, configure: a => a.Division = Division.Hrt),
                Seed.Agent("deputy", Rank.DeputyDirector, configure: a => a.Division = Division.Id),
                Seed.Agent("agent", Rank.SpecialAgent, configure: a => a.Division = Division.Hrt));
            db.SaveChanges();
        }

        Assert.Equal(2, await CountAsync(ctx, new OrgUnit(null, IsBoard: true)));
        Assert.Equal(1, await CountAsync(ctx, new OrgUnit(Division.Hrt, false)));
        Assert.Equal(0, await CountAsync(ctx, new OrgUnit(Division.Id, false)));
    }

    [Fact]
    public async Task CountAsync_DerivesTheHomeOfARowWithoutDivision()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.Users.AddRange(
                Seed.Agent("tru", Rank.SpecialAgent, configure: a => a.IsTRU = true),
                Seed.Agent("plain", Rank.SpecialAgent));
            db.SaveChanges();
        }

        Assert.Equal(1, await CountAsync(ctx, new OrgUnit(Division.Hrt, false)));
        Assert.Equal(1, await CountAsync(ctx, new OrgUnit(Division.Id, false)));
    }
}
