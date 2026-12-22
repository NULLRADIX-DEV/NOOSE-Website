using System.Security.Claims;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data.Entities;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Services;

/// <summary>What the columns of the personnel board stand for.</summary>
public enum PersonnelBoardGrouping
{
    Rank,
    Department,
    Division,
}

/// <summary>One column of the personnel board; the limit counts seats and is null without one.</summary>
public sealed record PersonnelBoardColumn(string Key, string Title, int Count, int? Limit)
{
    public bool OverLimit => Limit is { } limit && Count > limit;
}

/// <summary>Columns of the personnel board and who may move a card where. Mirrors the write guards.</summary>
public static class PersonnelBoard
{
    public const string NoRankKey = "ohne";
    public const string LeadershipKey = "fuehrung";
    public const string PendingKey = "offen";
    public const string TraineeKey = "trainee";
    public const string BoardKey = "board";

    /// <summary>Groupings with their label, in display order.</summary>
    public static readonly IReadOnlyList<(PersonnelBoardGrouping Grouping, string Label)> Groupings =
    [
        (PersonnelBoardGrouping.Rank, "Dienstgrad"),
        (PersonnelBoardGrouping.Department, "Department"),
        (PersonnelBoardGrouping.Division, "Abteilung"),
    ];

    /// <summary>Stored grouping, the rank for anything unknown.</summary>
    public static PersonnelBoardGrouping ParseGrouping(string? stored)
        => Groupings.Select(l => l.Grouping).FirstOrDefault(g => g.ToString() == stored, PersonnelBoardGrouping.Rank);

    public static string Key(Rank rank) => "rang-" + rank;
    public static string Key(Department department) => "dep-" + department;
    public static string Key(Division division) => "abt-" + division;

    /// <summary>The one column an agent sits in.</summary>
    public static string ColumnOf(Agent agent, PersonnelBoardGrouping grouping)
    {
        if (agent.Rank is not { } rank)
        {
            return NoRankKey;
        }
        if (grouping == PersonnelBoardGrouping.Rank)
        {
            return Key(rank);
        }
        if (grouping == PersonnelBoardGrouping.Department)
        {
            return rank >= DepartmentRules.CeilingRank ? LeadershipKey
                : !DepartmentRules.MayHold(rank) ? TraineeKey
                : agent.Department is { } department ? Key(department) : PendingKey;
        }
        var unit = DivisionRules.Of(agent);
        return unit.IsBoard ? BoardKey : unit.Home is { } home ? Key(home) : NoRankKey;
    }

    /// <summary>Rank a column stands for, null for every other column.</summary>
    public static Rank? RankOf(string key) => Match(RankDisplay.All, Key, key);

    /// <summary>Department a column stands for, null for every other column.</summary>
    public static Department? DepartmentOf(string key) => Match(DepartmentDisplay.All, Key, key);

    /// <summary>Division a column stands for, null for every other column.</summary>
    public static Division? DivisionOf(string key) => Match(DivisionDisplay.All, Key, key);

    /// <summary>May the viewer move this card there? Drop zones, menu and handler all ask here.</summary>
    public static bool MayMove(Agent agent, string targetKey, PersonnelBoardGrouping grouping, ClaimsPrincipal user)
    {
        if (!AgentSelection.IsSelectable(agent) || agent.Rank is null || ColumnOf(agent, grouping) == targetKey)
        {
            return false;
        }
        return grouping switch
        {
            PersonnelBoardGrouping.Rank => RankOf(targetKey) is { } rank && user.MayWrite() && user.IsLeadership()
                && PromotionRules.MayAssign(PromotionStanding.Of(user), DivisionRules.Of(agent).Home, agent.Rank, rank),
            PersonnelBoardGrouping.Department => DepartmentOf(targetKey) is not null && user.MayStaffingWrite()
                && DepartmentRules.MayHold(agent.Rank),
            PersonnelBoardGrouping.Division => DivisionOf(targetKey) is { } division && user.MayWrite() && user.MayDivisionSet()
                && !DivisionRules.IsBoard(agent.Rank) && DivisionRules.MayHold(division, agent.Rank),
            _ => false,
        };
    }

    /// <summary>Columns to show: filled ones, and empty ones the viewer may move somebody into.</summary>
    public static IReadOnlyList<PersonnelBoardColumn> Columns(IReadOnlyCollection<Agent> agents, PersonnelBoardGrouping grouping,
        ClaimsPrincipal user)
    {
        var counts = agents.CountBy(a => ColumnOf(a, grouping)).ToDictionary();
        return All(grouping)
            .Select(c => c with { Count = counts.GetValueOrDefault(c.Key) })
            .Where(c => c.Count > 0 || agents.Any(a => MayMove(a, c.Key, grouping, user)))
            .ToList();
    }

    /// <summary>Card order inside a column: highest rank first, then the codename.</summary>
    public static IReadOnlyList<Agent> Sort(IEnumerable<Agent> agents)
        => agents.OrderByDescending(a => a.Rank).ThenBy(a => a.Codename, StringComparer.CurrentCultureIgnoreCase).ToList();

    private static IEnumerable<PersonnelBoardColumn> All(PersonnelBoardGrouping grouping)
    {
        IEnumerable<PersonnelBoardColumn> columns = grouping switch
        {
            PersonnelBoardGrouping.Department =>
            [
                new(LeadershipKey, "Führung", 0, null),
                .. DepartmentDisplay.All.Select(d => new PersonnelBoardColumn(Key(d), DepartmentDisplay.Short(d), 0, null)),
                new(PendingKey, DepartmentRules.PendingLabel, 0, null),
                new(TraineeKey, "Trainees", 0, null),
            ],
            PersonnelBoardGrouping.Division =>
            [
                new(BoardKey, DivisionDisplay.BoardShort, 0, DivisionDisplay.BoardLimit),
                .. DivisionDisplay.All.Select(d => new PersonnelBoardColumn(Key(d), DivisionDisplay.Short(d), 0, DivisionDisplay.Limit(d))),
            ],
            _ => RankDisplay.All.Reverse().Select(r => new PersonnelBoardColumn(Key(r), RankDisplay.Name(r), 0, null)),
        };
        return columns.Append(new(NoRankKey, "Ohne Dienstgrad", 0, null));
    }

    private static T? Match<T>(IEnumerable<T> values, Func<T, string> key, string wanted) where T : struct
        => values.Where(v => key(v) == wanted).Select(v => (T?)v).FirstOrDefault();
}
