using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data.Entities;
using NOOSE_Website.Data.Entities.Agents;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Services;

/// <summary>Who grants: the guard reads it from the row, the UI from the claims.</summary>
public readonly record struct ClearanceGrantStanding(bool IsAdmin, Rank? Rank, bool InAdministration, Division? Home)
{
    /// <summary>From the claims; for buttons, never a guard.</summary>
    public static ClearanceGrantStanding Of(ClaimsPrincipal user)
    {
        if (!user.IsInternalAgent() || user.IsOnlyReader())
        {
            return default;
        }
        var rank = user.GetRank();
        return new(user.IsAdmin(), rank, user.IsHRB(), DivisionRules.Of(rank, user.GetDivision(), user.IsTRU()).Home);
    }

    /// <summary>From the actor's row; one that is gone, inactive, external or read-only has no rights.</summary>
    public static ClearanceGrantStanding Of(Agent? row)
        => row is not { Status: AgentStatus.Active, PartnerAgency: null } || row is { IsTeamLead: true, IsAdmin: false }
            ? default
            : new(row.IsAdmin, row.Rank, row.IsHRB, DivisionRules.Of(row).Home);

    /// <summary>The actor's standing fresh from the database; claims are up to 30 seconds old.</summary>
    public static async Task<ClearanceGrantStanding> ReadAsync(IQueryable<Agent> users, ClaimsPrincipal user,
        CancellationToken cancellationToken = default)
    {
        var id = user.GetAgentId();
        return string.IsNullOrEmpty(id)
            ? default
            : Of(await users.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id, cancellationToken));
    }
}

/// <summary>Whose single grants a viewer may know of; the default knows none.</summary>
/// <param name="All">Board, admin, supervision and the Administration Division.</param>
/// <param name="Rap">The lead of the HRT reads the RAP grants of everyone.</param>
/// <param name="MeId">The viewer, who always reads their own.</param>
public readonly record struct ClearanceGrantAudience(bool All, bool Rap, string? MeId)
{
    public static ClearanceGrantAudience Of(ViewerScope scope)
        // never in a channel
        => !scope.IsInternalAgent || scope.Clearance.ChannelOnly
            ? default
            : new(scope.MayAdministration, scope.IsTru && RankRules.IsDivisionLead(scope.Rank), scope.MeId);

    public static ClearanceGrantAudience Of(ClaimsPrincipal user) => Of(ViewerScope.From(user));

    /// <summary>Reads grants of other agents, all or only RAP.</summary>
    public bool ReadsOthers => All || Rap;

    /// <summary>May open the clearance section of this agent.</summary>
    public bool MayOpen(string agentId)
        => ReadsOthers || (!string.IsNullOrEmpty(MeId) && string.Equals(MeId, agentId, StringComparison.OrdinalIgnoreCase));
}

/// <summary>Sole source for who grants AAP and RAP and who may know of it.</summary>
public static class ClearanceGrantRules
{
    /// <summary>Longest reason the column holds.</summary>
    public const int MaxReasonLength = 500;

    /// <summary>Refusal of a grant to oneself.</summary>
    public const string SelfDenied = "Eine Freigabe vergibst du nicht dir selbst.";

    /// <summary>Refusal of an end that has passed.</summary>
    public const string PastEnd = "Das Ende der Freigabe muss in der Zukunft liegen.";

    /// <summary>Programs that exist as a single grant, in picker order.</summary>
    public static readonly IReadOnlyList<ClearanceProgram> Programs = [ClearanceProgram.Rap, ClearanceProgram.Aap];

    /// <summary>The record level a program opens.</summary>
    public static DocumentClassification LevelOf(ClearanceProgram program) => program switch
    {
        ClearanceProgram.Rap => DocumentClassification.Tru,
        ClearanceProgram.Aap => DocumentClassification.Hrb,
        _ => throw new ArgumentOutOfRangeException(nameof(program), program, "Unknown program."),
    };

    /// <summary>Short name of a program.</summary>
    public static string Name(ClearanceProgram program) => DocumentClassificationDisplay.ChipLabel(LevelOf(program));

    /// <summary>A grant counts until its end; nothing has to switch it off.</summary>
    public static bool IsRunning(DateTime? validUntil, DateTime utcNow) => validUntil is null || validUntil > utcNow;

    /// <summary>Board and admin manage both, the Administration's leadership AAP, the HRT lead RAP.</summary>
    public static bool MayManage(ClearanceGrantStanding actor, ClearanceProgram program)
        => program switch
        {
            ClearanceProgram.Aap => IsTop(actor) || (actor.InAdministration && actor.Rank >= RankRules.LeadershipFloor),
            ClearanceProgram.Rap => IsTop(actor) || (RankRules.IsDivisionLead(actor.Rank) && actor.Home == Division.Hrt),
            _ => false,
        };

    private static bool IsTop(ClearanceGrantStanding actor) => actor.IsAdmin || DivisionRules.IsBoard(actor.Rank);

    /// <summary>The guard of every grant write, after the write guard.</summary>
    public static void RequireMayManage(ClearanceGrantStanding actor, ClearanceProgram program)
    {
        if (!MayManage(actor, program))
        {
            throw new UnauthorizedAccessException(program == ClearanceProgram.Rap
                ? "RAP vergeben und entziehen nur das Board, Admins und die Leitung des HRT."
                : "AAP vergeben und entziehen nur das Board, Admins und die Administration Division ab Deputy Section Chief.");
        }
    }

    /// <summary>May receive a grant: active in-house staff with a rank.</summary>
    public static bool MayReceive(Agent target) => AgentSelection.IsSelectable(target) && target.Rank is not null;

    /// <summary>The end in UTC; one that has already passed is refused.</summary>
    public static DateTime? CleanEnd(DateTime? validUntil, DateTime utcNow)
    {
        if (validUntil is not { } end)
        {
            return null;
        }
        var utc = end.Kind == DateTimeKind.Local ? end.ToUniversalTime() : DateTime.SpecifyKind(end, DateTimeKind.Utc);
        return utc > utcNow ? utc : throw new InvalidOperationException(PastEnd);
    }

    /// <summary>Trimmed reason, null when empty; an oversized one is refused.</summary>
    public static string? CleanReason(string? reason)
    {
        var text = reason?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }
        return text.Length <= MaxReasonLength
            ? text
            : throw new InvalidOperationException($"Die Begründung darf höchstens {MaxReasonLength} Zeichen lang sein.");
    }

    /// <summary>The grants this viewer may know of.</summary>
    public static IQueryable<AgentClearanceGrant> OnlyReadable(this IQueryable<AgentClearanceGrant> grants,
        ClearanceGrantAudience audience)
    {
        if (audience.All)
        {
            return grants;
        }
        var (_, rap, me) = audience;
        return rap
            ? grants.Where(g => g.Program == ClearanceProgram.Rap || g.AgentId == me)
            : grants.Where(g => g.AgentId == me);
    }

    /// <summary>The grants still counting at this time.</summary>
    public static IQueryable<AgentClearanceGrant> OnlyRunning(this IQueryable<AgentClearanceGrant> grants, DateTime utcNow)
        => grants.Where(g => g.ValidUntil == null || g.ValidUntil > utcNow);
}
