using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities;
using NOOSE_Website.Data.Entities.Personnel;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Services;

/// <summary>Demo partner accounts and running probations.</summary>
public partial class DemoDataService
{
    private sealed record PartnerSpec(string Id, string Codename, PartnerAgency Agency, PartnerRank Tier, bool Lead, int RegisteredDaysAgo,
        AgentStatus Status = AgentStatus.Active);

    private static readonly PartnerSpec[] Partners =
    [
        new("demo-partner-elster", "Elster", PartnerAgency.DoJ, PartnerRank.Special, true, 210),
        new("demo-partner-zeisig", "Zeisig", PartnerAgency.DoJ, PartnerRank.Member, false, 130),
        new("demo-partner-kiebitz", "Kiebitz", PartnerAgency.LSPD, PartnerRank.Chief, true, 160),
        new("demo-partner-sperling", "Sperling", PartnerAgency.LSPD, PartnerRank.Member, false, 45),
        new("demo-partner-storch", "Storch", PartnerAgency.LSMD, PartnerRank.Member, false, 80, AgentStatus.Blocked),
    ];

    /// <summary>Create partner accounts outside the transaction.</summary>
    private async Task<int> EnsurePartnerAccountsAsync()
    {
        var added = 0;
        foreach (var spec in Partners)
        {
            if (await userManager.FindByIdAsync(spec.Id) is not null)
            {
                continue;
            }
            var registered = DateTime.UtcNow.AddDays(-spec.RegisteredDaysAgo);
            var result = await userManager.CreateAsync(new Agent
            {
                Id = spec.Id,
                UserName = spec.Id,
                DiscordId = spec.Id,
                DiscordUsername = spec.Codename.ToLowerInvariant(),
                Codename = spec.Codename,
                Status = spec.Status,
                PartnerAgency = spec.Agency,
                PartnerRank = spec.Tier,
                PartnerUnitId = PartnerUnits.ForLegacy(spec.Agency, spec.Tier),
                IsPartnerUnitLead = spec.Lead,
                RegisteredAt = registered,
                ReleasedAt = registered.AddDays(1),
                ReleasedById = DemoIdentity.AgentId,
            });
            if (!result.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Demo-Partner {spec.Id} konnte nicht angelegt werden: "
                    + string.Join("; ", result.Errors.Select(e => e.Description)));
            }
            added++;
        }
        return added;
    }

    /// <summary>Seed the probations of both trainees, one of them about to end.</summary>
    private static async Task<int> SeedProbationsAsync(AppDbContext db, CancellationToken ct)
    {
        (string AgentId, string MentorId, int StartedDaysAgo, int EndsInDays)[] plans = [(Specht, Habicht, 23, 2), (Reiher, Fuchs, 11, 10)];
        var known = (await db.AgentProbations.Select(p => p.AgentId).ToListAsync(ct)).ToHashSet();
        var added = 0;
        foreach (var (agent, mentor, started, ends) in plans.Where(p => !known.Contains(p.AgentId)))
        {
            db.AgentProbations.Add(new AgentProbation
            {
                AgentId = agent,
                MentorAgentId = mentor,
                StartedAt = DateTime.UtcNow.AddDays(-started),
                EndsAt = DateTime.UtcNow.AddDays(ends),
            });
            added++;
        }
        return added;
    }
}
