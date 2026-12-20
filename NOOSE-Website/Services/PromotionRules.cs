using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities;
using NOOSE_Website.Data.Entities.Personnel;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Services;

/// <summary>Who acts: admin flag, rank and home division. A guard reads it from the row, the UI from the claims.</summary>
public readonly record struct PromotionStanding(bool IsAdmin, Rank? ActorRank, Division? Home)
{
    /// <summary>Board by rank alone; the admin flag makes no Board member.</summary>
    public bool IsBoard => DivisionRules.IsBoard(ActorRank);

    /// <summary>Sees and decides everything: Board or admin.</summary>
    public bool SeesAll => IsAdmin || IsBoard;

    /// <summary>Passes the coarse gate, the twin of <c>MayPromotionDecide</c>.</summary>
    public bool MayDecideAny => IsAdmin || ActorRank >= PromotionRules.DeciderFloor;

    /// <summary>From the claims; for buttons and pickers, never a guard.</summary>
    public static PromotionStanding Of(ClaimsPrincipal user)
    {
        var rank = user.GetRank();
        return new(user.IsAdmin(), rank, DivisionRules.Of(rank, user.GetDivision(), user.IsTRU()).Home);
    }

    /// <summary>From the actor's row; a row that is gone, inactive or external has no rank.</summary>
    public static PromotionStanding Of(ClaimsPrincipal user, Agent? row)
    {
        if (row is not { Status: AgentStatus.Active, PartnerAgency: null, Rank: not null })
        {
            return new(user.IsAdmin(), null, null);
        }
        return new(user.IsAdmin(), row.Rank, DivisionRules.Of(row).Home);
    }

    /// <summary>From a row alone, for a caller without a principal; the admin flag is the row's.</summary>
    public static PromotionStanding Of(Agent? row)
    {
        if (row is not { Status: AgentStatus.Active, PartnerAgency: null, Rank: not null })
        {
            return new(row?.IsAdmin == true && row.Status == AgentStatus.Active, null, null);
        }
        return new(row.IsAdmin, row.Rank, DivisionRules.Of(row).Home);
    }

    /// <summary>The actor's standing fresh from the database; claims are up to 30 seconds old.</summary>
    public static async Task<PromotionStanding> ReadAsync(IQueryable<Agent> users, ClaimsPrincipal user,
        CancellationToken cancellationToken = default)
    {
        var id = user.GetAgentId();
        if (string.IsNullOrEmpty(id))
        {
            return Of(user, null);
        }
        return Of(user, await users.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id, cancellationToken));
    }
}

/// <summary>Who may hand out which rank to whom; the guards and the buttons mirroring them share it.</summary>
/// <remarks>Division leads act inside their own division only.</remarks>
public static class PromotionRules
{
    /// <summary>Lowest rank that passes the coarse gate.</summary>
    public const Rank DeciderFloor = RankRules.LeadershipFloor;

    /// <summary>A division lead assigns only ranks below this, to agents below it.</summary>
    public const Rank SectionChiefCeiling = Rank.DeputySectionChief;

    /// <summary>Cap of the decider's final reason, the column width.</summary>
    public const int MaxDecisionNoteLength = 2000;

    /// <summary>History label of an approved request that raises the rank.</summary>
    public const string PromotionLabel = "Beförderung";

    /// <summary>History label of an approved request that lowers the rank.</summary>
    public const string DemotionLabel = "Degradierung";

    /// <summary>A target below the rank held is a demotion; a first rank never is.</summary>
    public static bool IsDemotion(Rank? from, Rank to) => from is { } held && to < held;

    /// <summary>Label of the history row an approved request writes.</summary>
    public static string HistoryLabel(Rank? from, Rank to) => IsDemotion(from, to) ? DemotionLabel : PromotionLabel;

    /// <summary>Rank held just before <paramref name="at"/>, read back from the history; null means now.</summary>
    public static Rank? RankBefore(IEnumerable<AgentRankHistory> history, DateTime? at, Rank? current)
    {
        if (at is not { } moment)
        {
            return current;
        }
        var rows = history.ToList();
        if (rows.Where(h => h.Timestamp < moment).MaxBy(h => h.Timestamp) is { } before)
        {
            return before.New;
        }
        return rows.Where(h => h.Timestamp >= moment).MinBy(h => h.Timestamp) is { } after ? after.Alt : current;
    }

    /// <summary>May the actor give a target in <paramref name="targetDivision"/> the rank <paramref name="toRank"/>?</summary>
    /// <param name="fromRank">Current rank of the target; null for a first release.</param>
    public static bool MayAssign(PromotionStanding actor, Division? targetDivision, Rank? fromRank, Rank toRank)
    {
        if (actor.SeesAll)
        {
            return true;
        }
        return RankRules.IsDivisionLead(actor.ActorRank) && actor.Home is { } home && targetDivision == home
            && toRank < SectionChiefCeiling && (fromRank is null || fromRank < SectionChiefCeiling);
    }

    /// <summary>Why <see cref="MayAssign"/> says no; null when it says yes.</summary>
    public static string? Refusal(PromotionStanding actor, Division? targetDivision, Rank? fromRank, Rank toRank)
    {
        if (MayAssign(actor, targetDivision, fromRank, toRank))
        {
            return null;
        }
        var ceiling = RankDisplay.DefaultName(SectionChiefCeiling);
        if (!RankRules.IsDivisionLead(actor.ActorRank))
        {
            return "Dienstgrade vergeben das Board, Admins und in der eigenen Abteilung ein Section Chief oder Deputy Section Chief.";
        }
        return toRank >= SectionChiefCeiling || fromRank >= SectionChiefCeiling
            ? $"Dienstgrade ab {ceiling} vergeben nur das Board oder ein Admin."
            : "Als Section Chief oder Deputy Section Chief vergibst du Dienstgrade nur in deiner eigenen Abteilung.";
    }

    /// <summary>The guard every rank write passes after its write guard.</summary>
    public static void RequireMayAssign(PromotionStanding actor, Division? targetDivision, Rank? fromRank, Rank toRank)
    {
        if (Refusal(actor, targetDivision, fromRank, toRank) is { } message)
        {
            throw new UnauthorizedAccessException(message);
        }
    }

    /// <summary>Release division for an actor without a division picker.</summary>
    public static Division ReleaseDivision(PromotionStanding actor)
        => RankRules.IsDivisionLead(actor.ActorRank) && actor.Home is { } home ? home : Division.Id;

    /// <summary>The ranks a picker may offer for this target; empty when the actor assigns none.</summary>
    public static IReadOnlyList<Rank> AssignableRanks(PromotionStanding actor, Division? targetDivision, Rank? fromRank)
        => RankDisplay.All.Where(r => MayAssign(actor, targetDivision, fromRank, r)).ToList();

    /// <summary>May the actor decide a request for <paramref name="toRank"/> on this agent? One button per row.</summary>
    public static bool MayDecide(PromotionStanding actor, Agent? target, Rank toRank)
        => actor.MayDecideAny && target is not null && MayAssign(actor, DivisionRules.Of(target).Home, target.Rank, toRank);

    /// <summary>May the actor turn this rank-holding agent into a partner? That takes the rank away, so it passes the same fine gate.</summary>
    /// <remarks>Board and admin always, division leads inside their division.</remarks>
    public static bool MayConvertToPartner(PromotionStanding actor, Division? targetDivision, Rank fromRank)
        => actor.SeesAll
           || (RankRules.IsDivisionLead(actor.ActorRank) && actor.Home is { } home && targetDivision == home
               && fromRank < SectionChiefCeiling);

    /// <summary>The guard of the partner switch, after the write guard.</summary>
    public static void RequireMayConvertToPartner(PromotionStanding actor, Division? targetDivision, Rank fromRank)
    {
        if (MayConvertToPartner(actor, targetDivision, fromRank))
        {
            return;
        }
        var ceiling = RankDisplay.DefaultName(SectionChiefCeiling);
        throw new UnauthorizedAccessException(RankRules.IsDivisionLead(actor.ActorRank) && fromRank < SectionChiefCeiling
            ? "Als Section Chief oder Deputy Section Chief änderst du die Zugehörigkeit nur in deiner eigenen Abteilung."
            : $"Die Zugehörigkeit von Agenten ab {ceiling} ändern nur das Board oder ein Admin, darunter in der eigenen Abteilung ein Section Chief oder Deputy Section Chief.");
    }

    /// <summary>Open requests the actor may decide, oldest first; the one source of list, badge and dashboard.</summary>
    public static async Task<List<AgentPromotionRequest>> OpenRequestsAsync(AppDbContext db, PromotionStanding actor,
        CancellationToken cancellationToken = default)
    {
        if (!actor.MayDecideAny)
        {
            return [];
        }
        var open = await db.AgentPromotionRequests.AsNoTracking()
            .Where(a => a.Status == PromotionStatus.Requested)
            .OrderBy(a => a.CreatedAt)
            .ToListAsync(cancellationToken);
        if (actor.SeesAll || open.Count == 0)
        {
            return open;
        }
        // few rows, home resolved in memory
        var ids = open.Select(a => a.AgentId).Distinct().ToList();
        var targets = await db.Users.AsNoTracking().Where(u => ids.Contains(u.Id)).ToListAsync(cancellationToken);
        return open.Where(r => MayDecide(actor, targets.FirstOrDefault(t => t.Id == r.AgentId), r.TargetRank)).ToList();
    }

    /// <summary>Number of open requests the actor may see.</summary>
    public static async Task<int> CountOpenAsync(AppDbContext db, PromotionStanding actor,
        CancellationToken cancellationToken = default)
        => (await OpenRequestsAsync(db, actor, cancellationToken)).Count;
}
