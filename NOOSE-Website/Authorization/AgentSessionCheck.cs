using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NOOSE_Website.Data;
using NOOSE_Website.Services;

namespace NOOSE_Website.Authorization;

/// <summary>Decides per circuit whether a signed-in principal may keep its session.</summary>
public interface IAgentSessionCheck
{
    Task<bool> IsValidAsync(ClaimsPrincipal principal, CancellationToken cancellationToken = default);
}

/// <summary>Reads only status and security stamp of one agent row.</summary>
public sealed class AgentSessionCheck(IDbContextFactory<AppDbContext> factory, IOptions<IdentityOptions> options,
    ILogger<AgentSessionCheck> logger)
    : IAgentSessionCheck
{
    public async Task<bool> IsValidAsync(ClaimsPrincipal principal, CancellationToken cancellationToken = default)
    {
        // demo always valid
        if (principal.IsDemo())
        {
            return true;
        }

        try
        {
            var identity = options.Value.ClaimsIdentity;
            var id = principal.FindFirstValue(identity.UserIdClaimType);
            if (id is null)
            {
                return false;
            }

            await using var db = await factory.CreateDbContextAsync(cancellationToken);
            var row = await CompiledQueries.SessionRow(db, id, cancellationToken);

            // missing or barred
            if (row is null || !AgentStatusRules.MayHoldSession(row.Status))
            {
                return false;
            }

            return principal.FindFirstValue(identity.SecurityStampClaimType) == row.SecurityStamp;
        }
        catch
        {
            /* best effort */
            // open until next tick
            if (!cancellationToken.IsCancellationRequested)
            {
                logger.LogWarning("Sitzungsprüfung: Datenbank nicht erreichbar, Sitzung bleibt bis zur nächsten Prüfung bestehen.");
            }
            return true;
        }
    }
}
