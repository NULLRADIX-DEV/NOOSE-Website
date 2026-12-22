using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Data.Entities.Public;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Public;
using NOOSE_Website.Models.Recruiting;

namespace NOOSE_Website.Services.Public;

/// <inheritdoc cref="IBuergerService" />
/// <remarks>
/// No <see cref="ManualAudit"/> anywhere: <see cref="BuergerProfil"/> is <c>IAuditable</c> and every write here
/// goes through a plain SaveChanges, so the audit interceptor already records the field diff. A manual row would
/// double-log the same rename. The one exception is the trust counter, which is a derived cache and deliberately
/// silent — like a threat score, it would otherwise stamp the profile on every status change of any tip.
/// </remarks>
public class BuergerService(IDbContextFactory<AppDbContext> dbFactory) : IBuergerService
{
    private const int NameMaxLength = 64;

    public async Task<BuergerProfil?> GetOwnAsync(ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireCitizenPortal(actor);

        var userId = actor.GetAgentId();
        if (string.IsNullOrEmpty(userId))
        {
            return null;
        }

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.BuergerProfile.AsNoTracking()
            .FirstOrDefaultAsync(p => p.UserId == userId, cancellationToken);
    }

    public async Task<BuergerProfil> SaveOwnAsync(string firstName, string lastName, ClaimsPrincipal actor,
        CancellationToken cancellationToken = default)
    {
        Permission.RequireCitizenPortal(actor);
        // not the plain write guard: a ticket or a tip needs a name, and the person behind a partner or supervision
        // account plays a civilian too. Only the demo visitor gets none — it is a principal, not a person
        Permission.RequireCitizenSubmission(actor);

        var userId = actor.GetAgentId()
            ?? throw new InvalidOperationException("Kein angemeldetes Konto.");
        var first = Clean(firstName, "Vorname");
        var last = Clean(lastName, "Nachname");

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var profile = await db.BuergerProfile.FirstOrDefaultAsync(p => p.UserId == userId, cancellationToken);
        if (profile is null)
        {
            profile = new BuergerProfil { UserId = userId, FirstName = first, LastName = last };
            db.BuergerProfile.Add(profile);
        }
        else
        {
            // settled at the first save: the name is an identity claim elsewhere, and a rewritable one made the
            // objection gate self-asserted. A repeated save of the SAME name is not a change and stays silent.
            if (BuergerNameRules.IsLocked(profile))
            {
                if (BuergerNameRules.Same(profile.FirstName, profile.LastName, first, last))
                {
                    return profile;
                }
                throw new InvalidOperationException(BuergerNameRules.LockedMessage);
            }
            profile.FirstName = first;
            profile.LastName = last;
        }

        var inserting = db.Entry(profile).State == EntityState.Added;
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException) when (inserting)
        {
            // read-then-insert against a unique UserId: two tabs both found no profile and both inserted, and the
            // loser got a raw provider error on its own account page. Only the insert branch can lose, so the
            // retry reads the row the winner wrote and applies the same name to it. A plain SaveChanges again, so
            // the audit interceptor still records the field diff.
            db.Entry(profile).State = EntityState.Detached;
            await using var retry = await dbFactory.CreateDbContextAsync(cancellationToken);
            var winner = await retry.BuergerProfile
                .FirstOrDefaultAsync(p => p.UserId == userId, cancellationToken);
            if (winner is null)
            {
                // not the race then, so the original failure stands
                throw;
            }
            winner.FirstName = first;
            winner.LastName = last;
            await retry.SaveChangesAsync(cancellationToken);
            return winner;
        }
        return profile;
    }

    public async Task<bool> HasCompleteProfileAsync(ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        var profile = await GetOwnAsync(actor, cancellationToken);
        return profile is not null
               && !string.IsNullOrWhiteSpace(profile.FirstName)
               && !string.IsNullOrWhiteSpace(profile.LastName);
    }

    public async Task<BuergerProfil> RequireSubmittingCitizenAsync(ClaimsPrincipal actor,
        CancellationToken cancellationToken = default)
    {
        var profile = await GetOwnAsync(actor, cancellationToken)
            ?? throw new InvalidOperationException("Bitte zuerst Vor- und Nachnamen angeben.");

        if (string.IsNullOrWhiteSpace(profile.FirstName) || string.IsNullOrWhiteSpace(profile.LastName))
        {
            throw new InvalidOperationException("Bitte zuerst Vor- und Nachnamen angeben.");
        }
        if (profile.IsBlocked)
        {
            throw new UnauthorizedAccessException(
                "Dieses Konto ist für Einreichungen gesperrt. Der öffentliche Bereich bleibt lesbar.");
        }
        return profile;
    }

    public async Task<IReadOnlyList<CitizenRow>> ListAsync(ClaimsPrincipal actor, string? search = null,
        CancellationToken cancellationToken = default)
    {
        Permission.RequireLeadership(actor);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var query = db.BuergerProfile.AsNoTracking().Include(p => p.User).AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(p => p.FirstName.Contains(term)
                                     || p.LastName.Contains(term)
                                     || (p.User != null && p.User.DiscordUsername != null
                                                        && p.User.DiscordUsername.Contains(term)));
        }

        var rows = await query.OrderByDescending(p => p.CreatedAt).ToListAsync(cancellationToken);
        return rows.Select(p => new CitizenRow(
            p.Id, p.UserId ?? string.Empty, p.FirstName, p.LastName, p.User?.DiscordUsername,
            p.IsBlocked, p.BlockedReason, p.BlockedAt,
            p.User?.Status == AgentStatus.Blocked,
            p.ConfirmedTips, p.LinkedPersonId,
            p.User?.RegisteredAt ?? p.CreatedAt)).ToList();
    }

    public async Task BlockAsync(string profileId, string reason, ClaimsPrincipal actor,
        CancellationToken cancellationToken = default)
    {
        Permission.RequireLeadership(actor);
        Permission.RequireWriteAccess(actor);

        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new InvalidOperationException("Bitte einen Sperrgrund angeben.");
        }

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var profile = await GetOrThrowAsync(db, profileId, cancellationToken);
        profile.IsBlocked = true;
        profile.BlockedReason = reason.Trim();
        profile.BlockedById = actor.GetAgentId();
        profile.BlockedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task UnblockAsync(string profileId, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireLeadership(actor);
        Permission.RequireWriteAccess(actor);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var profile = await GetOrThrowAsync(db, profileId, cancellationToken);
        profile.IsBlocked = false;
        // reason and timestamp stay: the history of a lifted block is worth keeping
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task LinkPersonAsync(string profileId, string? personId, ClaimsPrincipal actor,
        CancellationToken cancellationToken = default)
    {
        Permission.RequireLeadership(actor);
        Permission.RequireWriteAccess(actor);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var profile = await GetOrThrowAsync(db, profileId, cancellationToken);

        if (string.IsNullOrWhiteSpace(personId))
        {
            profile.LinkedPersonId = null;
        }
        else
        {
            // the visible read path, not a bare existence check: a classified file must not be linkable blind
            if (!await Visibility.IsRecordVisibleAsync(db, nameof(Person), personId,
                    ViewerScope.From(actor), cancellationToken))
            {
                throw new InvalidOperationException("Die ausgewählte Personenakte wurde nicht gefunden.");
            }
            profile.LinkedPersonId = personId;
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<LinkedPersonInfo?> GetLinkedPersonAsync(string profileId, ClaimsPrincipal actor,
        CancellationToken cancellationToken = default)
    {
        Permission.RequireLeadership(actor);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var personId = await db.BuergerProfile.AsNoTracking()
            .Where(p => p.Id == profileId).Select(p => p.LinkedPersonId)
            .FirstOrDefaultAsync(cancellationToken);
        if (string.IsNullOrEmpty(personId))
        {
            return null;
        }

        var person = await db.People.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == personId, cancellationToken);
        if (person is null || !await RecordVisibility.CanSeeLoadedAsync(db, nameof(Person), person.Id, person.SecrecyLevel,
                ClearanceScope.From(actor), cancellationToken))
        {
            return null;
        }
        return new LinkedPersonInfo(person.Id, person.Name, person.CaseNumber, person.ThreatScore,
            person.ThreatConfidence, person.ScoreCalculatedAt, person.IsRestricted);
    }

    public async Task SetNameAsync(string profileId, string firstName, string lastName, ClaimsPrincipal actor,
        CancellationToken cancellationToken = default)
    {
        Permission.RequireLeadership(actor);
        Permission.RequireWriteAccess(actor);

        var first = Clean(firstName, "Vorname");
        var last = Clean(lastName, "Nachname");

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var profile = await GetOrThrowAsync(db, profileId, cancellationToken);
        profile.FirstName = first;
        profile.LastName = last;
        // plain SaveChanges: the audit interceptor records the field diff, so who renamed whom is on the record
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <inheritdoc />
    /// <remarks>
    /// Status, not just the citizen flag: the login endpoint sends a Blocked account to /Account/Gesperrt and the
    /// circuit revalidation evicts a running session within 30 seconds. The security stamp is rotated with it, the
    /// house rule for every status change. The citizen-level block is set too, so the two levels never disagree.
    /// </remarks>
    public async Task BlockAccountAsync(string profileId, string reason, ClaimsPrincipal actor,
        CancellationToken cancellationToken = default)
    {
        Permission.RequireLeadership(actor);
        Permission.RequireWriteAccess(actor);

        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new InvalidOperationException("Bitte einen Sperrgrund angeben.");
        }

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var profile = await GetOrThrowAsync(db, profileId, cancellationToken);
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == profile.UserId, cancellationToken)
            ?? throw new InvalidOperationException("Zu diesem Profil gibt es kein Konto.");

        if (user.Id == actor.GetAgentId())
        {
            throw new InvalidOperationException("Du kannst dich nicht selbst aussperren.");
        }
        // this desk governs citizens; an agent, applicant or partner is shut out from the agent roster, where the
        // status machine and the personnel file live
        if (user.Status != AgentStatus.Civilian)
        {
            throw new InvalidOperationException(
                "Nur Bürgerkonten werden hier ausgesperrt. Agenten und Bewerber laufen über die Agentenverwaltung.");
        }

        user.Status = AgentStatus.Blocked;
        user.BlockedReason = reason.Trim();
        // rotates the cookie's stamp the way AgentManagementService.Save(newStamp: true) does; the status alone
        // already fails revalidation, this closes the same door from the second side
        user.SecurityStamp = Guid.NewGuid().ToString();

        profile.IsBlocked = true;
        profile.BlockedReason = reason.Trim();
        profile.BlockedById = actor.GetAgentId();
        profile.BlockedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task UnblockAccountAsync(string profileId, ClaimsPrincipal actor,
        CancellationToken cancellationToken = default)
    {
        Permission.RequireLeadership(actor);
        Permission.RequireWriteAccess(actor);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var profile = await GetOrThrowAsync(db, profileId, cancellationToken);
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == profile.UserId, cancellationToken)
            ?? throw new InvalidOperationException("Zu diesem Profil gibt es kein Konto.");

        // Civilian, never Active: the agent unblock path restores Active, and using it here would hand a citizen
        // the whole records database
        if (user.Status != AgentStatus.Blocked)
        {
            throw new InvalidOperationException("Dieses Konto ist nicht ausgesperrt.");
        }
        user.Status = AgentStatus.Civilian;
        user.BlockedReason = null;
        user.SecurityStamp = Guid.NewGuid().ToString();
        // no old grants
        await ClearanceGrantService.EndAllInSaveAsync(db, user, actor, cancellationToken);

        profile.IsBlocked = false;
        profile.BlockedReason = null;
        profile.BlockedById = null;
        profile.BlockedAt = null;
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task RecomputeConfirmedTipsAsync(string profileId, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var confirmed = await db.Hinweise.AsNoTracking().Where(TipRules.ConfirmedRows)
            .CountAsync(h => h.CitizenProfileId == profileId, cancellationToken);

        // ExecuteUpdate, and only when it moved: a tracked write would audit-stamp the profile per tip decision
        await db.BuergerProfile.Where(p => p.Id == profileId && p.ConfirmedTips != confirmed)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.ConfirmedTips, confirmed), cancellationToken);
    }

    private static async Task<BuergerProfil> GetOrThrowAsync(AppDbContext db, string profileId,
        CancellationToken cancellationToken)
        => await db.BuergerProfile.FirstOrDefaultAsync(p => p.Id == profileId, cancellationToken)
           ?? throw new InvalidOperationException("Bürgerkonto nicht gefunden.");

    private static string Clean(string value, string label)
    {
        var trimmed = value?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
        {
            throw new InvalidOperationException($"Bitte einen {label} angeben.");
        }
        if (trimmed.Length > NameMaxLength)
        {
            throw new InvalidOperationException($"Der {label} darf höchstens {NameMaxLength} Zeichen lang sein.");
        }
        return trimmed;
    }
}
