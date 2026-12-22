using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services.Administration;

namespace NOOSE_Website.Services;

/// <summary>Who may read and write service evaluations. Sole source for the guards and the pages that mirror them.</summary>
public static class EvaluationRules
{
    /// <summary>Longest title the column holds.</summary>
    public const int MaxTitleLength = 200;

    /// <summary>Usual interval between two evaluations per the service regulation.</summary>
    public static readonly TimeSpan UsualInterval = TimeSpan.FromDays(28);

    /// <summary>Older than this, an evaluation no longer carries a promotion.</summary>
    public static readonly TimeSpan PromotionValidity = TimeSpan.FromDays(14);

    /// <summary>Longest reason for lifting the block.</summary>
    public const int MaxOverrideLength = 500;

    /// <summary>One's own file always, anybody else's with leadership, supervision or the Administration Division.</summary>
    public static bool MayRead(ClaimsPrincipal viewer, string agentId)
        => viewer.IsInternalAgent()
           && (string.Equals(viewer.GetAgentId(), agentId, StringComparison.Ordinal)
               || viewer.IsHrbOrLeadership()
               || viewer.IsOnlyReader());

    /// <summary>Writing and deleting: leadership and the Administration Division with write access.</summary>
    public static bool MayWrite(ClaimsPrincipal actor) => actor.MayWrite() && actor.IsHrbOrLeadership();

    /// <summary>The preset title for an evaluation on the given day.</summary>
    public static string DefaultTitle(DateTime entryDate) => $"Beurteilung vom {entryDate:dd.MM.yyyy}";

    /// <summary>Trimmed title, the preset when empty; an oversized one is refused.</summary>
    public static string CleanTitle(string? title, DateTime entryDate)
    {
        var text = title?.Trim() ?? string.Empty;
        if (text.Length == 0)
        {
            return DefaultTitle(entryDate);
        }
        if (text.Length > MaxTitleLength)
        {
            throw new InvalidOperationException($"Der Titel darf höchstens {MaxTitleLength} Zeichen lang sein.");
        }
        return text;
    }

    /// <summary>Grades that count as a negative evaluation.</summary>
    public static bool IsNegative(EvaluationGrade grade) => grade >= EvaluationGrade.Poor;

    /// <summary>True without an evaluation or with one older than the validity; both dates are local.</summary>
    public static bool IsStale(DateTime? lastEntry, DateTime now) => lastEntry is not { } last || now - last > PromotionValidity;

    /// <summary>Why the latest evaluation blocks a promotion; null when it does not.</summary>
    public static string? PromotionBlock(DateTime? lastEntry, EvaluationGrade? lastGrade, DateTime now)
    {
        if (lastEntry is not { } last || lastGrade is not { } grade)
        {
            return "Es gibt noch keine Beurteilung.";
        }
        if (IsNegative(grade))
        {
            return $"Die letzte Beurteilung vom {last:dd.MM.yyyy} ist {EvaluationGradeDisplay.Word(grade)}.";
        }
        return IsStale(last, now)
            ? $"Die letzte Beurteilung vom {last:dd.MM.yyyy} ist älter als {PromotionValidity.Days} Tage."
            : null;
    }

    /// <summary>The block per agent, only for those that have one.</summary>
    public static async Task<Dictionary<string, string>> PromotionBlocksAsync(AppDbContext db, IReadOnlyCollection<string> agentIds,
        CancellationToken cancellationToken = default)
    {
        var rows = (await db.AgentEvaluations.AsNoTracking()
                .Where(e => agentIds.Contains(e.AgentId))
                .Select(e => new { e.AgentId, e.EntryDate, e.CreatedAt, e.Grade })
                .ToListAsync(cancellationToken))
            .ToLookup(e => e.AgentId, StringComparer.Ordinal);
        var blocks = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var id in agentIds.Distinct(StringComparer.Ordinal))
        {
            var last = rows[id].OrderByDescending(e => e.EntryDate).ThenByDescending(e => e.CreatedAt).FirstOrDefault();
            if (PromotionBlock(last?.EntryDate, last?.Grade, DateTime.Now) is { } block)
            {
                blocks[id] = block;
            }
        }
        return blocks;
    }

    /// <summary>Who is asked for an evaluation: Administration and own division lead, else the Board.</summary>
    public static async Task<List<string>> EvaluatorIdsAsync(AppDbContext db, Agent agent, string? requesterId,
        CancellationToken cancellationToken = default)
    {
        var excluded = await PersonalRelationRules.RelatedIdsAsync(db, agent.Id, cancellationToken);
        excluded.Add(agent.Id);
        if (requesterId is not null)
        {
            excluded.Add(requesterId);
        }
        var home = DivisionRules.Of(agent).Home;
        var candidates = (await db.Users.AsNoTracking().OnlySelectable()
                .Where(u => u.IsHRB || u.Rank >= RankRules.LeadershipFloor)
                .ToListAsync(cancellationToken))
            .Where(u => !excluded.Contains(u.Id))
            .ToList();
        var asked = candidates
            .Where(u => u.IsHRB || (RankRules.IsDivisionLead(u.Rank) && home is not null && DivisionRules.Of(u).Home == home))
            .ToList();
        return (asked.Count > 0 ? asked : candidates.Where(u => DivisionRules.IsBoard(u.Rank)))
            .Select(u => u.Id)
            .ToList();
    }

    /// <summary>Guards a rank write; returns the note for the log when the block was lifted.</summary>
    public static async Task<string?> RequirePromotableAsync(AppDbContext db, PromotionStanding actor, string agentId,
        Rank? fromRank, Rank toRank, string? overrideReason, CancellationToken cancellationToken = default)
    {
        // raises only
        if (fromRank is not { } from || toRank <= from
            || !(await PromotionBlocksAsync(db, [agentId], cancellationToken)).TryGetValue(agentId, out var block))
        {
            return null;
        }
        var reason = overrideReason.TrimToNull();
        if (reason is null || !actor.SeesAll)
        {
            throw new EvaluationBlockException(block);
        }
        if (reason.Length > MaxOverrideLength)
        {
            throw new InvalidOperationException($"Die Begründung darf höchstens {MaxOverrideLength} Zeichen lang sein.");
        }
        return $", trotz Beurteilungssperre: {reason}";
    }

    /// <summary>Refuses a grade outside the five steps.</summary>
    public static void RequireValidGrade(EvaluationGrade grade)
    {
        if (!Enum.IsDefined(grade))
        {
            throw new InvalidOperationException("Bitte eine Note von 1 bis 5 wählen.");
        }
    }
}
