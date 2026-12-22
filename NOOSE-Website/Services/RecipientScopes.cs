using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Services;

/// <summary>An active account that is not signed in right now, with the read scope its own login would give it.</summary>
public readonly record struct Recipient(string Id, ViewerScope Scope);

/// <summary>Who of a list of accounts may be told about a record; each is judged by their own rights.</summary>
public static class RecipientScopes
{
    /// <summary>The active accounts among these ids with their scopes, in the order of the database; two queries.</summary>
    public static async Task<List<Recipient>> LoadAsync(AppDbContext db, IReadOnlyCollection<string> accountIds,
        CancellationToken cancellationToken = default)
    {
        var ids = accountIds.Distinct(StringComparer.Ordinal).ToList();
        if (ids.Count == 0)
        {
            return [];
        }
        var accounts = await Accounts(db, ids).ToListAsync(cancellationToken);
        var grants = (await db.AgentClearanceGrants.AsNoTracking()
                .Where(g => ids.Contains(g.AgentId))
                .Select(g => new { g.AgentId, g.Program, g.ValidUntil })
                .ToListAsync(cancellationToken))
            .ToLookup(g => g.AgentId, g => (g.Program, g.ValidUntil), StringComparer.Ordinal);
        return accounts.Select(a => new Recipient(a.Id, ScopeOf(a, grants[a.Id]))).ToList();
    }

    /// <summary>The active accounts with the columns that decide their rights, nothing else.</summary>
    internal static IQueryable<Agent> Accounts(AppDbContext db, List<string> ids)
        => db.Users.AsNoTracking()
            .Where(u => ids.Contains(u.Id) && u.Status == AgentStatus.Active)
            .Select(u => new Agent
            {
                Id = u.Id, Status = u.Status, IsAdmin = u.IsAdmin, IsTeamLead = u.IsTeamLead, IsHRB = u.IsHRB,
                IsTRU = u.IsTRU, Rank = u.Rank, Division = u.Division, Department = u.Department,
                PartnerAgency = u.PartnerAgency,
            });

    /// <summary>The scope of one account; null when it is not active.</summary>
    public static async Task<ViewerScope?> OfAsync(AppDbContext db, string accountId, CancellationToken cancellationToken = default)
        => await LoadAsync(db, [accountId], cancellationToken) is [var only] ? only.Scope : null;

    private static ViewerScope ScopeOf(Agent account, IEnumerable<(ClearanceProgram Program, DateTime? ValidUntil)> grants)
        => ViewerScope.From(new ClaimsPrincipal(new ClaimsIdentity(
            AgentAccessClaims.Of(account, grants).Append(new Claim(ClaimTypes.NameIdentifier, account.Id)))));

    /// <summary>Of these accounts, the active ones who may open the record now, in the order of the database.</summary>
    /// <remarks>A record with a level takes a fixed number of queries for all in-house accounts; a partner is checked
    /// against their own release, any other type account by account through <see cref="Visibility"/>.</remarks>
    public static async Task<List<string>> WhoMaySeeAsync(AppDbContext db, string entityType, string entityId,
        IReadOnlyCollection<string> accountIds, DateTime utcNow, CancellationToken cancellationToken = default)
    {
        var allowed = new List<string>();
        if (accountIds.Count == 0)
        {
            return allowed;
        }
        if (!RecordVisibility.CarriesLevel(entityType))
        {
            foreach (var recipient in await LoadAsync(db, accountIds, cancellationToken))
            {
                if (await Visibility.IsRecordVisibleAsync(db, entityType, entityId, recipient.Scope, cancellationToken))
                {
                    allowed.Add(recipient.Id);
                }
            }
            return allowed;
        }

        if (await RecordVisibility.LiveLevelAsync(db, entityType, entityId, cancellationToken) is not { } level)
        {
            return allowed;
        }
        var ids = accountIds.Distinct(StringComparer.Ordinal).ToList();
        var accounts = await db.Users.AsNoTracking()
            .Where(u => ids.Contains(u.Id) && u.Status == AgentStatus.Active)
            .Select(u => new { u.Id, u.PartnerAgency })
            .ToListAsync(cancellationToken);
        var cleared = (await db.Users.AsNoTracking().Where(u => ids.Contains(u.Id))
                .WhoMaySee(db, entityType, entityId, level, utcNow)
                .Select(u => u.Id)
                .ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.Ordinal);
        foreach (var account in accounts)
        {
            if (account.PartnerAgency is { } agency
                ? await PartnerVisibility.IsRecordVisibleToPartnerAsync(db, entityType, entityId, agency, account.Id, cancellationToken)
                : cleared.Contains(account.Id))
            {
                allowed.Add(account.Id);
            }
        }
        return allowed;
    }
}
