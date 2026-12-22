using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Factions;

namespace NOOSE_Website.Services;

/// <inheritdoc cref="IClearanceDefaults"/>
public class ClearanceDefaults(IDbContextFactory<AppDbContext> dbFactory) : IClearanceDefaults
{
    public async Task<ClearanceDraft> ForNewAsync(string entityType, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var level = await DefaultClearance.ForNewAsync(db, entityType, actor, cancellationToken: cancellationToken);
        var badFactionLevel = entityType == nameof(Faction)
            ? await DefaultClearance.ForNewAsync(db, entityType, actor, isBadFaction: true, cancellationToken)
            : level;
        return ClearanceDraft.ForNew(actor, level, badFactionLevel);
    }
}
