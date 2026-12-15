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
public sealed class AgentSessionCheck(IDbContextFactory<AppDbContext> factory, IOptions<IdentityOptions> options)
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
            var row = await db.Users.AsNoTracking()
                .Where(a => a.Id == id)
                .Select(a => new { a.Status, a.SecurityStamp })
                .FirstOrDefaultAsync(cancellationToken);

            // applicants hold sessions
            if (row is null || !AgentStatusRules.MayHoldSession(row.Status))
            {
                return false;
            }

            return principal.FindFirstValue(identity.SecurityStampClaimType) == row.SecurityStamp;
        }
        catch
        {
            /* transient DB fault: keep the session, the next tick decides */
            return true;
        }
    }
}
