using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Errors;
using NOOSE_Website.Services.Usage;

namespace NOOSE_Website.Services.Errors;

/// <summary>Reads the collected errors and settles them.</summary>
/// <remarks>Admins and the read-only supervision read; only admins with write access change a status.</remarks>
public interface IErrorOverviewService
{
    /// <summary>Errors of one status, newest first; a typed number searches every status instead.</summary>
    Task<IReadOnlyList<ErrorRow>> ListAsync(ErrorStatus status, string? typedNumber, ClaimsPrincipal actor,
        CancellationToken ct = default);

    /// <summary>One error by its stored number; null if unknown.</summary>
    Task<ErrorDetail?> GetAsync(string number, ClaimsPrincipal actor, CancellationToken ct = default);

    /// <summary>How many errors are open.</summary>
    Task<int> OpenCountAsync(ClaimsPrincipal actor, CancellationToken ct = default);

    /// <summary>Opens, settles or ignores one error.</summary>
    Task SetStatusAsync(string number, ErrorStatus status, ClaimsPrincipal actor, CancellationToken ct = default);
}

/// <inheritdoc cref="IErrorOverviewService" />
public sealed class ErrorOverviewService(IDbContextFactory<AppDbContext> dbFactory, TimeProvider? clock = null)
    : IErrorOverviewService
{
    private const int MaxRows = 500;
    private const int RecentDays = 7;

    private readonly TimeProvider _clock = clock ?? TimeProvider.System;

    public async Task<IReadOnlyList<ErrorRow>> ListAsync(ErrorStatus status, string? typedNumber, ClaimsPrincipal actor,
        CancellationToken ct = default)
    {
        Permission.RequireAdminPageRead(actor);
        var searching = !string.IsNullOrWhiteSpace(typedNumber);
        var number = searching ? ErrorNumber.Normalize(typedNumber) : null;
        if (searching && number is null)
        {
            return [];
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var query = db.ErrorGroups.AsNoTracking();
        query = searching ? query.Where(g => g.Number == number) : query.Where(g => g.Status == status);
        var groups = await query
            .OrderByDescending(g => g.LastSeenUtc).ThenBy(g => g.Number)
            .Take(MaxRows)
            .Select(g => new { g.Number, g.Type, g.Place, g.Page, g.LastSeenUtc, g.Status, g.Returned })
            .ToListAsync(ct);

        var numbers = groups.Select(g => g.Number).ToList();
        var (from, today) = RecentRange();
        var sums = await db.ErrorDays.AsNoTracking()
            .Where(d => numbers.Contains(d.Number) && d.Day >= from && d.Day <= today)
            .GroupBy(d => d.Number)
            .Select(g => new { Number = g.Key, Count = g.Sum(d => d.Count) })
            .ToDictionaryAsync(s => s.Number, s => s.Count, ct);

        return groups
            .Select(g => new ErrorRow(g.Number, g.Type, g.Place, g.Page, sums.GetValueOrDefault(g.Number),
                g.LastSeenUtc, g.Status, g.Returned))
            .ToList();
    }

    public async Task<ErrorDetail?> GetAsync(string number, ClaimsPrincipal actor, CancellationToken ct = default)
    {
        Permission.RequireAdminPageRead(actor);

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var group = await db.ErrorGroups.AsNoTracking().FirstOrDefaultAsync(g => g.Number == number, ct);
        if (group is null)
        {
            return null;
        }

        var stored = await db.ErrorDays.AsNoTracking()
            .Where(d => d.Number == group.Number)
            .OrderByDescending(d => d.Day)
            .Select(d => new { d.Day, d.Count })
            .ToListAsync(ct);
        var (from, today) = RecentRange();
        var row = new ErrorRow(group.Number, group.Type, group.Place, group.Page,
            stored.Where(d => d.Day >= from && d.Day <= today).Sum(d => d.Count),
            group.LastSeenUtc, group.Status, group.Returned);

        return new ErrorDetail(row, group.Text, group.Trace, group.FirstSeenUtc, group.FirstBuild, group.LastBuild,
            stored.Select(d => (d.Day, d.Count)).ToList());
    }

    public async Task<int> OpenCountAsync(ClaimsPrincipal actor, CancellationToken ct = default)
    {
        Permission.RequireAdminPageRead(actor);

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.ErrorGroups.CountAsync(g => g.Status == ErrorStatus.Open, ct);
    }

    public async Task SetStatusAsync(string number, ErrorStatus status, ClaimsPrincipal actor,
        CancellationToken ct = default)
    {
        Permission.RequireWriteAccess(actor);
        Permission.RequireAdmin(actor);
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status));
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var group = db.ErrorGroups.Where(g => g.Number == number);
        var changed = status == ErrorStatus.Done
            ? await group.ExecuteUpdateAsync(s => s
                .SetProperty(g => g.Status, status)
                .SetProperty(g => g.ResolvedBuild, g => g.LastBuild)
                .SetProperty(g => g.Returned, false), ct)
            : await group.ExecuteUpdateAsync(s => s
                .SetProperty(g => g.Status, status)
                .SetProperty(g => g.ResolvedBuild, (string?)null)
                .SetProperty(g => g.Returned, false), ct);
        if (changed == 0)
        {
            throw new KeyNotFoundException("Diesen Fehler gibt es nicht mehr.");
        }
    }

    // today and six before
    private (DateOnly From, DateOnly Today) RecentRange()
    {
        var today = UsageCollector.DayOf(_clock.GetUtcNow().UtcDateTime);
        return (today.AddDays(-(RecentDays - 1)), today);
    }
}
