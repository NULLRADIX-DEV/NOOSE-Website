using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities;
using NOOSE_Website.Data.Entities.Agents;
using NOOSE_Website.Infrastructure.Audit;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Personnel;
using NOOSE_Website.Services.Administration;

namespace NOOSE_Website.Services;

/// <inheritdoc cref="IClearanceGrantService" />
public class ClearanceGrantService(IDbContextFactory<AppDbContext> dbFactory) : IClearanceGrantService
{
    /// <summary>Change-log field naming the agent; printed verbatim.</summary>
    public const string AgentField = "Agent";

    /// <summary>Change-log field naming the program; printed verbatim.</summary>
    public const string ProgramField = "Programm";

    /// <summary>Change-log field with the end of the grant; printed verbatim.</summary>
    public const string EndField = "Gültig bis";

    /// <summary>What <see cref="EndField"/> says without an end.</summary>
    public const string NoEnd = "unbefristet";

    public async Task GrantAsync(string agentId, ClearanceProgram program, DateTime? validUntilUtc, string? reason,
        ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        ClearanceGrantRules.RequireMayManage(
            await ClearanceGrantStanding.ReadAsync(db.Users, actor, cancellationToken), program);
        if (string.Equals(actor.GetAgentId(), agentId, StringComparison.OrdinalIgnoreCase))
        {
            throw new UnauthorizedAccessException(ClearanceGrantRules.SelfDenied);
        }
        var now = DateTime.UtcNow;
        var end = ClearanceGrantRules.CleanEnd(validUntilUtc, now);
        var text = ClearanceGrantRules.CleanReason(reason);

        // stamp settles races
        var target = await db.Users.OnlySelectable()
                .FirstOrDefaultAsync(u => u.Id == agentId && u.Rank != null, cancellationToken)
            ?? throw new InvalidOperationException("Freigaben gibt es nur für aktive Agenten des FIB mit Dienstgrad.");
        await PersonalRelationRules.RequireNotRelatedAsync(db, actor, target.Id, cancellationToken);

        var grant = await db.AgentClearanceGrants.OnlyRunning(now)
            .Where(g => g.AgentId == target.Id && g.Program == program)
            .OrderBy(g => g.GrantedAt)
            .FirstOrDefaultAsync(cancellationToken);
        var isNew = grant is null;
        var endBefore = grant?.ValidUntil;
        if (grant is null)
        {
            grant = new AgentClearanceGrant { AgentId = target.Id, Program = program };
            db.AgentClearanceGrants.Add(grant);
        }
        grant.GrantedById = actor.GetAgentId();
        grant.GrantedAt = now;
        grant.ValidUntil = end;
        grant.Reason = text;

        db.AuditLogs.Add(Row(grant, target.Codename, isNew ? AuditAction.Created : AuditAction.Modified, endBefore, actor));
        await SaveAsync(db, target, cancellationToken);
    }

    public async Task RevokeAsync(string grantId, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var standing = await ClearanceGrantStanding.ReadAsync(db.Users, actor, cancellationToken);
        if (!ClearanceGrantRules.Programs.Any(p => ClearanceGrantRules.MayManage(standing, p)))
        {
            // no existence hint
            throw new UnauthorizedAccessException("Freigaben entziehen nur das Board, Admins und die zuständige Leitung.");
        }
        var held = await db.AgentClearanceGrants.AsNoTracking().Where(g => g.Id == grantId)
                .Select(g => new { g.AgentId, g.Program }).FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException("Die Freigabe ist schon entzogen.");
        ClearanceGrantRules.RequireMayManage(standing, held.Program);
        await PersonalRelationRules.RequireNotRelatedAsync(db, actor, held.AgentId, cancellationToken);

        // stamp settles races
        var target = await db.Users.FirstAsync(u => u.Id == held.AgentId, cancellationToken);
        var grant = await db.AgentClearanceGrants.OnlyRunning(DateTime.UtcNow)
                .FirstOrDefaultAsync(g => g.Id == grantId, cancellationToken)
            ?? throw new InvalidOperationException("Die Freigabe ist schon abgelaufen oder entzogen.");
        db.AgentClearanceGrants.Remove(grant);
        db.AuditLogs.Add(Row(grant, target.Codename, AuditAction.Deleted, null, actor));
        await SaveAsync(db, target, cancellationToken);
    }

    public async Task<IReadOnlyList<ClearanceHoldingView>> GetForAgentAsync(string agentId, ClaimsPrincipal viewer,
        CancellationToken cancellationToken = default)
        => (await LoadAsync([agentId], viewer, withEnded: true, cancellationToken)).GetValueOrDefault(agentId) ?? [];

    public Task<IReadOnlyDictionary<string, IReadOnlyList<ClearanceHoldingView>>> GetForAgentsAsync(
        IReadOnlyCollection<string> agentIds, ClaimsPrincipal viewer, CancellationToken cancellationToken = default)
        => LoadAsync(agentIds, viewer, withEnded: false, cancellationToken);

    /// <summary>Drops the running grants of a leaving agent; the caller saves and renews the stamp.</summary>
    internal static async Task EndAllInSaveAsync(AppDbContext db, Agent agent, ClaimsPrincipal actor,
        CancellationToken cancellationToken = default)
    {
        var running = await db.AgentClearanceGrants.OnlyRunning(DateTime.UtcNow)
            .Where(g => g.AgentId == agent.Id).ToListAsync(cancellationToken);
        db.AgentClearanceGrants.RemoveRange(running);
        db.AuditLogs.AddRange(running.Select(g => Row(g, agent.Codename, AuditAction.Deleted, null, actor)));
    }

    private async Task<IReadOnlyDictionary<string, IReadOnlyList<ClearanceHoldingView>>> LoadAsync(
        IReadOnlyCollection<string> agentIds, ClaimsPrincipal viewer, bool withEnded, CancellationToken cancellationToken)
    {
        var audience = ClearanceGrantAudience.Of(viewer);
        var ids = agentIds.Where(audience.MayOpen).Distinct(StringComparer.Ordinal).ToList();
        if (ids.Count == 0)
        {
            return new Dictionary<string, IReadOnlyList<ClearanceHoldingView>>();
        }
        var now = DateTime.UtcNow;
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var accounts = await RecipientScopes.Accounts(db, ids).ToDictionaryAsync(a => a.Id, cancellationToken);
        var grants = (await GrantsQuery(db, ids, audience, withEnded ? null : now).ToListAsync(cancellationToken))
            .ToLookup(g => g.AgentId, StringComparer.Ordinal);
        return ids.ToDictionary(id => id, IReadOnlyList<ClearanceHoldingView> (id) =>
        [
            .. accounts.TryGetValue(id, out var account) ? ByOffice(account) : [],
            .. grants[id].Select(g => ByGrant(g, now)).OrderBy(h => h.Ended),
        ], StringComparer.Ordinal);
    }

    /// <summary>One single grant with the name of its granter.</summary>
    internal sealed record GrantRow(string Id, string AgentId, ClearanceProgram Program, DateTime GrantedAt,
        DateTime? ValidUntil, string? Reason, string? GrantedBy, string? GrantedById);

    /// <summary>The readable grants of these agents, newest first; a time leaves only those running then.</summary>
    internal static IQueryable<GrantRow> GrantsQuery(AppDbContext db, List<string> ids, ClearanceGrantAudience audience,
        DateTime? runningAt)
    {
        var grants = db.AgentClearanceGrants.AsNoTracking().OnlyReadable(audience).Where(g => ids.Contains(g.AgentId));
        if (runningAt is { } at)
        {
            grants = grants.OnlyRunning(at);
        }
        return grants.OrderByDescending(g => g.GrantedAt).Select(g => new GrantRow(g.Id, g.AgentId, g.Program, g.GrantedAt,
            g.ValidUntil, g.Reason,
            // supervision never named
            db.Users.Where(u => u.Id == g.GrantedById && !u.IsTeamLead).Select(u => u.Codename).FirstOrDefault(),
            db.Users.Where(u => u.Id == g.GrantedById && !u.IsTeamLead).Select(u => u.Id).FirstOrDefault()));
    }

    /// <summary>What an active account holds without a grant, read from the scope its login gets.</summary>
    private static List<ClearanceHoldingView> ByOffice(Agent account)
    {
        var scope = ClearanceScope.From(new ClaimsPrincipal(new ClaimsIdentity(
            AgentAccessClaims.Of(account, []).Append(new Claim(ClaimTypes.NameIdentifier, account.Id)))));
        var held = new List<ClearanceHoldingView>();
        if (!scope.IsInternal)
        {
            return held;
        }
        void Add(DocumentClassification level, string source)
            => held.Add(new(DocumentClassificationDisplay.ChipLabel(level), source, null, null) { Level = level });

        Add(DocumentClassification.Fap, "Grundfreigabe");
        if (DivisionRules.IsBoard(account.Rank))
        {
            Add(DocumentClassification.Leadership, "Amt (Board)");
        }
        if (scope.HasRap)
        {
            Add(DocumentClassification.Tru, "Division HRT");
        }
        if (scope.HasAap)
        {
            Add(DocumentClassification.Hrb, "Administration Division");
        }
        if (scope.Department is { } department)
        {
            Add(DocumentClassificationRules.ForDepartment(department), $"Department {DepartmentDisplay.Short(department)}");
        }
        return held;
    }

    private static ClearanceHoldingView ByGrant(GrantRow grant, DateTime utcNow)
    {
        var ended = !ClearanceGrantRules.IsRunning(grant.ValidUntil, utcNow);
        var source = grant.ValidUntil is not { } end ? "Einzelvergabe"
            : ended ? $"Einzelvergabe, abgelaufen am {MeetingTime.Text(end)}"
            : $"Einzelvergabe bis {MeetingTime.Text(end)}";
        return new(ClearanceGrantRules.Name(grant.Program), source, grant.ValidUntil, grant.Id)
        {
            Level = ClearanceGrantRules.LevelOf(grant.Program),
            Granted = grant.Program,
            Ended = ended,
            GrantedAt = grant.GrantedAt,
            GrantedBy = grant.GrantedBy,
            GrantedById = grant.GrantedById,
            Reason = grant.Reason,
        };
    }

    /// <summary>Saves with a new stamp for the target: the claims carry the grants.</summary>
    private static async Task SaveAsync(AppDbContext db, Agent target, CancellationToken cancellationToken)
    {
        target.SecurityStamp = Guid.NewGuid().ToString();
        // not renewed automatically
        target.ConcurrencyStamp = Guid.NewGuid().ToString();
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new InvalidOperationException("Der Agent wurde gerade geändert. Lade die Seite neu und versuche es noch einmal.", ex);
        }
    }

    /// <summary>Audit row in words; the reason stays out.</summary>
    private static AuditLog Row(AgentClearanceGrant grant, string agent, AuditAction action, DateTime? endBefore, ClaimsPrincipal actor)
    {
        static string End(DateTime? end) => end is { } at ? MeetingTime.Text(at) : NoEnd;
        object?[] Pair(string value) => action == AuditAction.Deleted ? [value, null] : [null, value];

        return ManualAudit.Row(nameof(AgentClearanceGrant), grant.Id, action, actor, new Dictionary<string, object?[]>
        {
            [AgentField] = Pair(agent),
            [ProgramField] = Pair(ClearanceGrantRules.Name(grant.Program)),
            [EndField] = action == AuditAction.Modified ? [End(endBefore), End(grant.ValidUntil)] : Pair(End(grant.ValidUntil)),
        });
    }
}
