using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities;
using NOOSE_Website.Services;

namespace NOOSE_Website.Components.Account;

/// <summary>Writes the NOOSE-specific claims into the identity cookie at login so policies and UI decide from claims without per-request DB hits.</summary>
public class AgentClaimsPrincipalFactory(
    UserManager<Agent> userManager,
    RoleManager<IdentityRole> roleManager,
    IOptions<IdentityOptions> optionsAccessor,
    IConfiguration configuration,
    IDbContextFactory<AppDbContext> dbFactory)
    : UserClaimsPrincipalFactory<Agent, IdentityRole>(userManager, roleManager, optionsAccessor)
{
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(Agent user)
    {
        var identity = await base.GenerateClaimsAsync(user);

        identity.AddClaim(new Claim(AgentClaimTypes.Codename, user.Codename ?? string.Empty));
        identity.AddClaim(new Claim(AgentClaimTypes.BadgeNumber, user.BadgeNumber ?? string.Empty));
        identity.AddClaim(new Claim(AgentClaimTypes.IsBootstrap, BootstrapAdmins.Contains(configuration, user.DiscordId) ? "true" : "false"));
        identity.AddClaim(new Claim(AgentClaimTypes.IsAiOwner, AiOwners.Contains(configuration, user.DiscordId) ? "true" : "false"));

        if (user.PartnerAgency is not null && user.PartnerUnitId is { } partnerUnit)
        {
            identity.AddClaim(new Claim(AgentClaimTypes.PartnerUnit, partnerUnit));
            identity.AddClaim(new Claim(AgentClaimTypes.IsPartnerUnitLead, user.IsPartnerUnitLead ? "true" : "false"));
        }

        var now = DateTime.UtcNow;
        await using var db = await dbFactory.CreateDbContextAsync();
        var grants = await db.AgentClearanceGrants.AsNoTracking()
            .Where(g => g.AgentId == user.Id && (g.ValidUntil == null || g.ValidUntil > now))
            .Select(g => new { g.Program, g.ValidUntil })
            .ToListAsync();
        identity.AddClaims(AgentAccessClaims.Of(user, grants.Select(g => (g.Program, g.ValidUntil))));

        return identity;
    }
}
