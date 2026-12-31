using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.People;
using NOOSE_Website.Models.Recruiting;

namespace NOOSE_Website.Services.Lists;

/// <inheritdoc cref="IApplicationListInsightService" />
/// <remarks>One query per kind of detail, never one per row; not cached.</remarks>
public class ApplicationListInsightService(IDbContextFactory<AppDbContext> dbFactory) : IApplicationListInsightService
{
    private static readonly IReadOnlyDictionary<string, ApplicationRowExtras> None = new Dictionary<string, ApplicationRowExtras>();

    public async Task<IReadOnlyDictionary<string, ApplicationRowExtras>> GetExtrasAsync(IReadOnlyList<string> ids,
        ViewerScope scope, CancellationToken cancellationToken = default)
    {
        if (!MayRead(scope) || ids.Count == 0)
        {
            return None;
        }

        var now = DateTime.UtcNow;
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var rows = await db.Bewerbungen.AsNoTracking()
            .Where(b => ids.Contains(b.Id) && b.ApplicantUserId != scope.MeId)
            .Select(b => new
            {
                b.Id, b.Kind, b.Status, b.SecurityCheckPassed, b.AssignedAgentId, b.AssignedAgentName, b.ApplicantUserId,
                b.PriorExperience, b.CoverLetter, b.Look,
            })
            .ToListAsync(cancellationToken);
        if (rows.Count == 0)
        {
            return None;
        }

        var found = rows.Select(r => r.Id).ToList();
        var attempts = (await db.BewerbungTestAssignments.AsNoTracking()
                .Where(a => found.Contains(a.BewerbungId))
                .ToListAsync(cancellationToken))
            .ToLookup(a => a.BewerbungId);
        var applicants = rows.Select(r => r.ApplicantUserId).Distinct().ToList();
        // partners stay Active
        var agents = (await db.Users.AsNoTracking()
                .Where(u => applicants.Contains(u.Id) && u.PartnerAgency == null
                    && (u.Status == AgentStatus.Active || u.Status == AgentStatus.Blocked || u.Status == AgentStatus.Terminated))
                .Select(u => u.Id)
                .ToListAsync(cancellationToken))
            .ToHashSet();
        var messages = (await db.BewerbungMessages.AsNoTracking()
                .Where(m => found.Contains(m.BewerbungId) && m.Audience == BewerbungMessageAudience.Bewerber)
                .Select(m => new { m.BewerbungId, m.CreatedAt, m.AuthorIsApplicant })
                .ToListAsync(cancellationToken))
            .ToLookup(m => m.BewerbungId);

        return rows.ToDictionary(r => r.Id, r =>
        {
            var handler = string.IsNullOrWhiteSpace(r.AssignedAgentName) ? null : r.AssignedAgentName.Trim();
            var mine = ApplicationListRules.IsMine(r.AssignedAgentId, scope.MeId);
            var promoted = agents.Contains(r.ApplicantUserId);
            var tests = attempts[r.Id].ToList();
            var step = new ApplicationStep(r.Kind, r.Status, r.SecurityCheckPassed, !string.IsNullOrEmpty(r.AssignedAgentId), mine,
                ApplicationOverview.AnyToGrade(tests, now), promoted);
            var waiting = messages[r.Id].OrderByDescending(m => m.CreatedAt).FirstOrDefault()?.AuthorIsApplicant == true;
            var hints = ApplicationHints.For(step, waiting,
                tests.Any(a => ApplicationOverview.TestStage(a, now) == ApplicationTestStage.Expired));
            var summary = ListWording.Summary(r.PriorExperience) ?? ListWording.Summary(r.CoverLetter);
            return new ApplicationRowExtras(summary, hints.Count > 0 ? hints[0].Title : null, handler, mine, PersonLook.Parse(r.Look))
            {
                Promoted = promoted,
                Hints = hints,
            };
        });
    }

    public async Task<IReadOnlyDictionary<string, int>> GetPresetCountsAsync(ViewerScope scope,
        CancellationToken cancellationToken = default)
    {
        if (!MayRead(scope))
        {
            return new Dictionary<string, int>();
        }

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var rows = await db.Bewerbungen.AsNoTracking()
            .Where(b => b.ApplicantUserId != scope.MeId)
            .Select(b => new { b.Status, b.Kind, b.AssignedAgentId, b.IsInternal })
            .ToListAsync(cancellationToken);
        return ApplicationListRules.Presets.ToDictionary(p => p.Key,
            p => rows.Count(r => ApplicationListRules.Shows(p.Filter.Show, r.Status, r.Kind, r.AssignedAgentId, scope.MeId, r.IsInternal)),
            StringComparer.Ordinal);
    }

    // mirrors MayStaffing
    private static bool MayRead(ViewerScope scope) => scope.MayAdministration && !scope.IsPartner;
}
