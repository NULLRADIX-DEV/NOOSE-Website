using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities;
using NOOSE_Website.Data.Entities.Personnel;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Personnel;

namespace NOOSE_Website.Services;

/// <inheritdoc cref="IFirearmUseService" />
public class FirearmUseService(
    IDbContextFactory<AppDbContext> dbFactory,
    INotificationService notifications) : IFirearmUseService
{
    /// <summary>Page route of the overview; the bell links here.</summary>
    public const string OverviewRoute = "/schusswaffengebrauch";

    /// <summary>Rows one list returns; a filter narrows further.</summary>
    public const int MaxRows = 500;

    public Task<FirearmUse> ReportAsync(string reason, ClaimsPrincipal actor,
        CancellationToken cancellationToken = default)
        => ReportAsync(reason, actor, [], cancellationToken);

    public async Task<FirearmUse> ReportAsync(string reason, ClaimsPrincipal actor,
        IReadOnlyCollection<string> coAgentIds, CancellationToken cancellationToken = default)
    {
        Permission.RequireFirearmUseReport(actor);
        var text = FirearmUseRules.CleanReason(reason);
        var agentId = actor.GetAgentId()
            ?? throw new UnauthorizedAccessException("Ohne Agenten-Kontext ist keine Meldung möglich.");

        // reporter once
        var others = coAgentIds
            .Where(id => !string.IsNullOrWhiteSpace(id) && !string.Equals(id, agentId, StringComparison.Ordinal))
            .Distinct(StringComparer.Ordinal)
            .ToList();
        if (others.Count > FirearmUseRules.MaxCoAgents)
        {
            throw new InvalidOperationException(
                $"Eine Meldung umfasst höchstens {FirearmUseRules.MaxCoAgents} weitere Agenten.");
        }

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (others.Count > 0)
        {
            var allowed = await CoAgentPool(db, agentId).Where(a => others.Contains(a.Id))
                .Select(a => a.Id).ToListAsync(cancellationToken);
            if (allowed.Count != others.Count)
            {
                throw new InvalidOperationException(
                    "Mindestens ein gewählter Agent kann nicht mitgemeldet werden. Bitte die Auswahl prüfen.");
            }
        }

        // shared stamp groups
        var now = DateTime.UtcNow;
        var rows = new[] { agentId }.Concat(others)
            .Select(id => new FirearmUse { AgentId = id, Timestamp = now, Reason = text, CreatedById = agentId })
            .ToList();
        db.FirearmUses.AddRange(rows);
        await db.SaveChangesAsync(cancellationToken);

        await NotifyLeadershipAsync(db, rows[0], [agentId, .. others], cancellationToken);
        return rows[0];
    }

    public async Task<List<CoAgentOption>> GetCoAgentOptionsAsync(ClaimsPrincipal actor,
        CancellationToken cancellationToken = default)
    {
        Permission.RequireFirearmUseReport(actor);
        var agentId = actor.GetAgentId()
            ?? throw new UnauthorizedAccessException("Ohne Agenten-Kontext ist keine Meldung möglich.");

        // names never leave the database for who may not read them
        var names = RealNameScope.For(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var options = await CoAgentPool(db, agentId).OrderBy(a => a.Codename)
            .Select(a => new { a.Id, a.Codename, a.BadgeNumber, a.Rank, a.Division, a.IsTRU, RealName = names.Regular ? a.RealName : null })
            .ToListAsync(cancellationToken);
        return options.Select(a => new CoAgentOption(a.Id, a.Codename, a.BadgeNumber,
            names.Of(a.Id, a.RealName, a.Rank, a.Division, a.IsTRU))).ToList();
    }

    public async Task<List<FirearmUseRow>> GetListAsync(FirearmUseFilter filter, ClaimsPrincipal viewer,
        CancellationToken cancellationToken = default)
    {
        Permission.RequireFirearmUseOverview(viewer);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var query = db.FirearmUses.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(filter.AgentId))
        {
            query = query.Where(x => x.AgentId == filter.AgentId);
        }
        if (filter.FromUtc is { } from)
        {
            query = query.Where(x => x.Timestamp >= from);
        }
        if (filter.ToUtc is { } to)
        {
            query = query.Where(x => x.Timestamp < to);
        }
        if (filter.Division is { } division)
        {
            var members = await MembersOfAsync(db, division, cancellationToken);
            query = query.Where(x => members.Contains(x.AgentId));
        }
        return await RowsAsync(db, query, viewer, cancellationToken);
    }

    public async Task<List<FirearmUseRow>> GetForAgentAsync(string agentId, ClaimsPrincipal viewer,
        CancellationToken cancellationToken = default)
    {
        if (!FirearmUseRules.MayRead(viewer, agentId))
        {
            throw new UnauthorizedAccessException(
                "Diese Meldungen sehen nur der Agent selbst, die Führung und die Aufsicht.");
        }

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await RowsAsync(db, db.FirearmUses.AsNoTracking().Where(x => x.AgentId == agentId), viewer,
            cancellationToken);
    }

    public async Task<List<(string Id, string Codename)>> GetAgentOptionsAsync(ClaimsPrincipal viewer,
        CancellationToken cancellationToken = default)
    {
        Permission.RequireFirearmUseOverview(viewer);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var ids = await db.FirearmUses.AsNoTracking().Select(x => x.AgentId).Distinct().ToListAsync(cancellationToken);
        return await AgentDirectory.ByIdsAsync(db, ids, cancellationToken);
    }

    public async Task DeleteAsync(string id, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireFirearmUseDelete(actor);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var row = await db.FirearmUses.FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new InvalidOperationException($"Meldung '{id}' nicht gefunden.");

        if (!FirearmUseRules.MayDelete(actor, row.AgentId))
        {
            throw new UnauthorizedAccessException(
                "Die eigene Meldung löscht ein anderes Mitglied der Führung, nicht der Meldende selbst.");
        }

        db.FirearmUses.Remove(row);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<List<FirearmUse>> GetTrashAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.FirearmUses.IgnoreQueryFilters().AsNoTracking()
            // the trash page shows the codename, not the raw agent id
            .Include(x => x.Agent)
            .Where(x => x.IsDeleted)
            .OrderByDescending(x => x.DeletedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task RestoreAsync(string id, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireFirearmUseDelete(actor);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var row = await db.FirearmUses.IgnoreQueryFilters()
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new InvalidOperationException($"Meldung '{id}' nicht gefunden.");

        row.IsDeleted = false;
        row.DeletedAt = null;
        row.DeletedById = null;
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Agents whose home division is the given one; resolved in memory because the home may be derived.</summary>
    private static async Task<List<string>> MembersOfAsync(AppDbContext db, Division division,
        CancellationToken cancellationToken)
    {
        var agents = await db.Users.AsNoTracking().OnlyListable().Where(a => a.Rank != null)
            .Select(a => new { a.Id, a.Rank, a.Division, a.IsTRU })
            .ToListAsync(cancellationToken);
        return agents
            .Where(a => DivisionRules.Of(a.Rank, a.Division, a.IsTRU).Home == division)
            .Select(a => a.Id)
            .ToList();
    }

    /// <summary>Who may be named next to the reporter; the picker and the write check share it.</summary>
    private static IQueryable<Agent> CoAgentPool(AppDbContext db, string reporterId)
        => db.Users.AsNoTracking().OnlySelectable().Where(a => a.Rank != null && a.Id != reporterId);

    private static async Task<List<FirearmUseRow>> RowsAsync(AppDbContext db, IQueryable<FirearmUse> query,
        ClaimsPrincipal viewer, CancellationToken cancellationToken)
    {
        var rows = await query.OrderByDescending(x => x.Timestamp).Take(MaxRows)
            .Select(x => new
            {
                x.Id,
                x.AgentId,
                Codename = x.Agent!.Codename,
                Rank = x.Agent!.Rank,
                Division = x.Agent!.Division,
                IsTru = x.Agent!.IsTRU,
                Partner = x.Agent!.PartnerAgency,
                x.Timestamp,
                x.Reason,
            })
            .ToListAsync(cancellationToken);

        var coAgents = await CoAgentsAsync(db, rows.Select(r => r.Id).ToList(), cancellationToken);

        return rows.Select(r =>
        {
            var unit = DivisionRules.Of(r.Rank, r.Division, r.IsTru, r.Partner is null);
            return new FirearmUseRow(r.Id, r.AgentId, r.Codename, r.Rank, unit.Home, unit.IsBoard, r.Timestamp,
                r.Reason, FirearmUseRules.MayDelete(viewer, r.AgentId),
                coAgents.TryGetValue(r.Id, out var with) ? with.Select(a => a.Name!).ToList() : [])
            {
                With = with ?? [],
            };
        }).ToList();
    }

    /// <summary>Codenames of the other rows of the same report, per row id.</summary>
    private static async Task<Dictionary<string, IReadOnlyList<NamedAgent>>> CoAgentsAsync(AppDbContext db,
        List<string> ids, CancellationToken cancellationToken)
    {
        if (ids.Count == 0)
        {
            return new Dictionary<string, IReadOnlyList<NamedAgent>>();
        }

        // codenames only
        var pairs = await (
                from x in db.FirearmUses.AsNoTracking()
                where ids.Contains(x.Id) && x.CreatedById != null
                join o in db.FirearmUses.AsNoTracking()
                    on new { x.CreatedById, x.Timestamp } equals new { o.CreatedById, o.Timestamp }
                where o.Id != x.Id
                select new { x.Id, o.AgentId, Codename = o.Agent!.Codename })
            .ToListAsync(cancellationToken);

        return pairs
            .GroupBy(p => p.Id)
            .ToDictionary(g => g.Key,
                g => (IReadOnlyList<NamedAgent>)g.OrderBy(p => p.Codename, StringComparer.CurrentCulture)
                    .Select(p => new NamedAgent(p.AgentId, p.Codename)).ToList());
    }

    /// <summary>Best effort; the reason never goes into the title, the overview carries it.</summary>
    /// <remarks>One bell for the whole report; nobody who fired hears about it.</remarks>
    private async Task NotifyLeadershipAsync(AppDbContext db, FirearmUse row, IReadOnlyList<string> involvedIds,
        CancellationToken cancellationToken)
    {
        try
        {
            var ids = involvedIds.ToList();
            var found = await db.Users.AsNoTracking().Where(u => ids.Contains(u.Id))
                .Select(u => new { u.Id, u.Codename, u.Rank, u.Division, u.IsTRU, u.PartnerAgency, u.Department })
                .ToListAsync(cancellationToken);
            // reporter first
            var involved = found
                .OrderBy(u => u.Id == row.AgentId ? 0 : 1)
                .ThenBy(u => u.Codename, StringComparer.CurrentCulture)
                .Select(u => new
                {
                    u.Codename,
                    DivisionRules.Of(u.Rank, u.Division, u.IsTRU, u.PartnerAgency is null).Home,
                    u.Department,
                })
                .ToList();

            // selectable staff only
            var candidates = await db.Users.AsNoTracking().OnlySelectable()
                .Where(u => u.Rank >= FirearmUseRules.NotifyFloor && !ids.Contains(u.Id))
                .Select(u => new { u.Id, u.Rank, u.Division, u.IsTRU, u.Department })
                .ToListAsync(cancellationToken);
            var recipients = candidates
                .Where(c =>
                {
                    var unit = DivisionRules.Of(c.Rank, c.Division, c.IsTRU);
                    return involved.Count == 0
                        ? FirearmUseRules.Notifies(c.Rank, unit, c.Department, null, null)
                        : involved.Any(i => FirearmUseRules.Notifies(c.Rank, unit, c.Department, i.Home, i.Department));
                })
                .Select(c => c.Id)
                .ToList();

            if (recipients.Count == 0)
            {
                return;
            }

            var names = involved.Count == 0 ? "Unbekannt" : FirearmUseRules.NameList(involved.Select(i => i.Codename).ToList());
            var local = MeetingTime.Local(row.Timestamp);
            var title = $"Schusswaffengebrauch: {names} am {local:dd.MM.yyyy} um {local:HH:mm} Uhr.";

            await notifications.NotifyManyInAppAsync(recipients, NotificationType.FirearmUseReported,
                title.Length > 300 ? title[..297] + "…" : title, OverviewRoute, row.AgentId, cancellationToken);
        }
        catch { /* best effort */ }
    }
}
