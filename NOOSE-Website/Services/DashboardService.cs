using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.DrugRoutes;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.Groups;
using NOOSE_Website.Data.Entities.Operations;
using NOOSE_Website.Data.Entities.Parties;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Data.Entities.Taskforces;
using NOOSE_Website.Data.Entities.Cases;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Infrastructure.Audit;
using NOOSE_Website.Models.Dashboard;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Services;

public class DashboardService(IDbContextFactory<AppDbContext> dbFactory, IRequestService requestService,
    IRecencyService recency, DashboardCache cache, DbFanOutGate gate) : IDashboardService
{
    private readonly DbFanOutGate _gate = gate;

    private sealed record SharedMetrics(int People, int Organisations, int Operations, int OpenCases,
        int OpenRequests, int Classified, int StaleRecords);

    private sealed record PersonalMetrics(int RequestedTaskforces, int StaleTaskforces, int Promotions);

    private sealed record UpdateNeedRows(List<DashboardStaleRecord> BeforeTaskforces, List<DashboardStaleRecord> AfterTaskforces);

    private sealed record SharedDistributions(IReadOnlyList<DistributionSegment> CasesByClassification,
        IReadOnlyList<DistributionSegment> MeasureOutcomes, IReadOnlyList<DistributionSegment> FactionsByHazard,
        int Upgrades, int Registrations, int NameChanges);

    public async Task<DashboardMetrics> GetMetricsAsync(bool isLeadership, string? meId, CancellationToken cancellationToken = default)
    {
        var shared = cache.GetOrAddAsync("dashboard.metrics", new DashboardAudience(isLeadership),
            ct => LoadSharedMetricsAsync(isLeadership, ct), cancellationToken);
        var personal = LoadPersonalMetricsAsync(isLeadership, meId, cancellationToken);
        await Task.WhenAll(shared, personal);
        var (s, p) = (await shared, await personal);

        return new DashboardMetrics(s.People, s.Organisations, s.Operations, s.OpenCases,
            s.OpenRequests + p.RequestedTaskforces + p.Promotions, s.Classified, s.StaleRecords + p.StaleTaskforces);
    }

    private async Task<SharedMetrics> LoadSharedMetricsAsync(bool isLeadership, CancellationToken cancellationToken)
    {
        var counts = Leaf(() => CountRecordsAsync(isLeadership, cancellationToken), cancellationToken);
        // leadership-only figure
        var classified = isLeadership ? Leaf(() => CountClassifiedAsync(cancellationToken), cancellationToken) : Task.FromResult(0);
        var stale = Leaf(() => CountStaleAsync(isLeadership, cancellationToken), cancellationToken);
        var requests = Leaf(() => CountSharedRequestsAsync(isLeadership, cancellationToken), cancellationToken);
        await Task.WhenAll(counts, classified, stale, requests);
        var c = await counts;
        return new SharedMetrics(c.People, c.Organisations, c.Operations, c.OpenCases, await requests, await classified, await stale);
    }

    private async Task<(int People, int Organisations, int Operations, int OpenCases)> CountRecordsAsync(
        bool isLeadership, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        // Classification filter mirrors each list view so the tile matches its hit count.
        var people = await db.People.OnlyActive().CountAsync(p => isLeadership || !p.IsClassified, cancellationToken);
        var factions = await db.Factions.OnlyActive().CountAsync(f => isLeadership || !f.IsClassified, cancellationToken);
        var groups = await db.PersonGroups.OnlyActive().CountAsync(g => isLeadership || !g.IsClassified, cancellationToken);
        var parties = await db.Parties.OnlyActive().CountAsync(p => isLeadership || !p.IsClassified, cancellationToken);
        var operations = await db.Operations.OnlyActive().CountAsync(o => isLeadership || !o.IsClassified, cancellationToken);

        // Open cases = not yet completed/archived.
        var openCases = await db.Cases.OnlyActive().CountAsync(v => (isLeadership || !v.IsClassified)
            && v.Status != CaseStatus.Completed && v.Status != CaseStatus.Archived, cancellationToken);
        return (people, factions + groups + parties, operations, openCases);
    }

    private async Task<int> CountClassifiedAsync(CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.People.OnlyActive().CountAsync(p => p.IsClassified, cancellationToken)
            + await db.Factions.OnlyActive().CountAsync(f => f.IsClassified, cancellationToken)
            + await db.PersonGroups.OnlyActive().CountAsync(g => g.IsClassified, cancellationToken)
            + await db.Parties.OnlyActive().CountAsync(p => p.IsClassified, cancellationToken)
            + await db.DrugRoutes.OnlyActive().CountAsync(r => r.IsClassified, cancellationToken)
            + await db.Operations.OnlyActive().CountAsync(o => o.IsClassified, cancellationToken)
            + await db.Taskforces.OnlyActive().CountAsync(t => t.IsClassified, cancellationToken)
            + await db.Cases.OnlyActive().CountAsync(v => v.IsClassified, cancellationToken);
    }

    private async Task<int> CountSharedRequestsAsync(bool isLeadership, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await requestService.GetOpenCountAsync(isLeadership, cancellationToken)
            + await db.Users.CountAsync(a => a.Status == AgentStatus.Pending, cancellationToken)
            + await db.Users.CountAsync(a => a.NameChangeRequestedAt != null, cancellationToken);
    }

    private async Task<int> CountStaleAsync(bool isLeadership, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var settings = await recency.GetAllSettingsAsync(cancellationToken);
        var now = DateTime.UtcNow;
        DateTime CutoffDate(string type) => now.AddDays(-settings[type].StaleDays);
        var sP = CutoffDate(nameof(Person));
        var sF = CutoffDate(nameof(Faction));
        var sG = CutoffDate(nameof(PersonGroup));
        var sPt = CutoffDate(nameof(Party));
        var sDr = CutoffDate(nameof(DrugRoute));
        var sO = CutoffDate(nameof(Operation));
        var sV = CutoffDate(nameof(Case));
        // A type with aging disabled contributes nothing; exempt records drop out per type.
        return (settings[nameof(Person)].AgingDisabled ? 0 : await db.People.OnlyActive().CountAsync(p => (isLeadership || !p.IsClassified) && !p.AgingDisabled && (p.ModifiedAt ?? p.CreatedAt) < sP, cancellationToken))
            // factions age by their four facet stamps, so the cutoff test goes through the shared filter
            + (settings[nameof(Faction)].AgingDisabled ? 0 : await db.Factions.OnlyActive()
                .Where(f => (isLeadership || !f.IsClassified) && !f.IsStateFaction && !f.AgingDisabled)
                .Where(FactionRecency.ReferenceBefore(sF))
                .CountAsync(cancellationToken))
            + (settings[nameof(PersonGroup)].AgingDisabled ? 0 : await db.PersonGroups.OnlyActive().CountAsync(g => (isLeadership || !g.IsClassified) && !g.AgingDisabled && (g.ModifiedAt ?? g.CreatedAt) < sG, cancellationToken))
            + (settings[nameof(Party)].AgingDisabled ? 0 : await db.Parties.OnlyActive().CountAsync(p => (isLeadership || !p.IsClassified) && !p.AgingDisabled && (p.ModifiedAt ?? p.CreatedAt) < sPt, cancellationToken))
            + (settings[nameof(DrugRoute)].AgingDisabled ? 0 : await db.DrugRoutes.OnlyActive().CountAsync(r => (isLeadership || !r.IsClassified) && !r.AgingDisabled && (r.ModifiedAt ?? r.CreatedAt) < sDr, cancellationToken))
            + (settings[nameof(Operation)].AgingDisabled ? 0 : await db.Operations.OnlyActive().CountAsync(o => (isLeadership || !o.IsClassified) && !o.AgingDisabled && (o.ModifiedAt ?? o.CreatedAt) < sO, cancellationToken))
            + (settings[nameof(Case)].AgingDisabled ? 0 : await db.Cases.OnlyActive().CountAsync(v => (isLeadership || !v.IsClassified) && !v.AgingDisabled && (v.ModifiedAt ?? v.CreatedAt) < sV, cancellationToken));
    }

    private async Task<PersonalMetrics> LoadPersonalMetricsAsync(bool isLeadership, string? meId, CancellationToken cancellationToken)
    {
        var requested = Leaf(() => CountRequestedTaskforcesAsync(isLeadership, meId, cancellationToken), cancellationToken);
        var stale = Leaf(() => CountStaleTaskforcesAsync(isLeadership, meId, cancellationToken), cancellationToken);
        var promotions = Leaf(() => CountPromotionsAsync(meId, cancellationToken), cancellationToken);
        await Task.WhenAll(requested, stale, promotions);
        return new PersonalMetrics(await requested, await stale, await promotions);
    }

    private async Task<int> CountRequestedTaskforcesAsync(bool isLeadership, string? meId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Taskforces.OnlyVisible(db, isLeadership, meId).OnlyActive()
            .CountAsync(t => t.Status == TaskforceStatus.Requested, cancellationToken);
    }

    private async Task<int> CountStaleTaskforcesAsync(bool isLeadership, string? meId, CancellationToken cancellationToken)
    {
        var settings = await recency.GetAllSettingsAsync(cancellationToken);
        if (settings[nameof(Taskforce)].AgingDisabled)
        {
            return 0;
        }
        var sT = DateTime.UtcNow.AddDays(-settings[nameof(Taskforce)].StaleDays);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Taskforces.OnlyVisible(db, isLeadership, meId).OnlyActive()
            .CountAsync(t => !t.AgingDisabled && (t.ModifiedAt ?? t.CreatedAt) < sT, cancellationToken);
    }

    private async Task<int> CountPromotionsAsync(string? meId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await PromotionRules.CountOpenAsync(db, await StandingAsync(db, meId, cancellationToken), cancellationToken);
    }

    public async Task<List<DashboardStaleRecord>> GetUpdateNeedAsync(bool isLeadership, string? meId, int max = 30,
        CancellationToken cancellationToken = default)
    {
        var shared = cache.GetOrAddAsync($"dashboard.update-need.{max}", new DashboardAudience(isLeadership),
            ct => Leaf(() => LoadSharedUpdateNeedAsync(isLeadership, max, ct), ct), cancellationToken);
        var taskforces = Leaf(() => LoadTaskforceUpdateNeedAsync(isLeadership, meId, max, cancellationToken), cancellationToken);
        await Task.WhenAll(shared, taskforces);
        var rows = await shared;

        // Taskforces join early.
        return rows.BeforeTaskforces.Concat(await taskforces).Concat(rows.AfterTaskforces)
            .OrderBy(e => e.ReferenceUtc).Take(max).ToList();
    }

    private async Task<UpdateNeedRows> LoadSharedUpdateNeedAsync(bool isLeadership, int max, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var settings = await recency.GetAllSettingsAsync(cancellationToken);
        var now = DateTime.UtcNow;
        var result = new List<DashboardStaleRecord>();

        // Update need starts at the yellow threshold; load the oldest N per type, then globally sort and cap.
        // A type with aging disabled is skipped entirely; exempt records drop out per type.
        var setP = settings[nameof(Person)];
        if (!setP.AgingDisabled)
        {
            var cutP = now.AddDays(-setP.WarningDays);
            foreach (var x in await db.People.OnlyActive()
                .Where(p => (isLeadership || !p.IsClassified) && !p.AgingDisabled && (p.ModifiedAt ?? p.CreatedAt) < cutP)
                .OrderBy(p => p.ModifiedAt ?? p.CreatedAt)
                .Select(p => new { p.Id, p.Name, p.CaseNumber, Reference = p.ModifiedAt ?? p.CreatedAt })
                .Take(max).ToListAsync(cancellationToken))
            {
                result.Add(new DashboardStaleRecord(DashboardRecordType.Person, x.Name, x.CaseNumber, $"/personen/{x.Id}",
                    RecencyAssessment.Level(setP.WarningDays, setP.StaleDays, x.Reference, now), x.Reference));
            }
        }

        var setF = settings[nameof(Faction)];
        if (!setF.AgingDisabled)
        {
            var cutF = now.AddDays(-setF.WarningDays);
            // The oldest of four facet stamps has no SQL minimum, so cap in memory after the cutoff filter.
            var factionRows = await db.Factions.OnlyActive()
                .Where(f => (isLeadership || !f.IsClassified) && !f.IsStateFaction && !f.AgingDisabled)
                .Where(FactionRecency.ReferenceBefore(cutF))
                .Select(f => new
                {
                    f.Id, f.Name, f.CaseNumber, f.CreatedAt,
                    f.MembersRefreshedAt, f.StockRefreshedAt, f.ActivitiesRefreshedAt, f.DocsRefreshedAt,
                })
                .ToListAsync(cancellationToken);
            foreach (var x in factionRows
                .Select(f => new
                {
                    f.Id, f.Name, f.CaseNumber,
                    Reference = FactionRecency.Reference(f.CreatedAt, f.MembersRefreshedAt, f.StockRefreshedAt,
                        f.ActivitiesRefreshedAt, f.DocsRefreshedAt),
                })
                .OrderBy(f => f.Reference)
                .Take(max))
            {
                result.Add(new DashboardStaleRecord(DashboardRecordType.Faction, x.Name, x.CaseNumber, $"/fraktionen/{x.Id}",
                    RecencyAssessment.Level(setF.WarningDays, setF.StaleDays, x.Reference, now), x.Reference));
            }
        }

        var setG = settings[nameof(PersonGroup)];
        if (!setG.AgingDisabled)
        {
            var cutG = now.AddDays(-setG.WarningDays);
            foreach (var x in await db.PersonGroups.OnlyActive()
                .Where(g => (isLeadership || !g.IsClassified) && !g.AgingDisabled && (g.ModifiedAt ?? g.CreatedAt) < cutG)
                .OrderBy(g => g.ModifiedAt ?? g.CreatedAt)
                .Select(g => new { g.Id, g.Name, g.CaseNumber, Reference = g.ModifiedAt ?? g.CreatedAt })
                .Take(max).ToListAsync(cancellationToken))
            {
                result.Add(new DashboardStaleRecord(DashboardRecordType.PersonGroup, x.Name, x.CaseNumber, $"/personengruppen/{x.Id}",
                    RecencyAssessment.Level(setG.WarningDays, setG.StaleDays, x.Reference, now), x.Reference));
            }
        }

        var setPt = settings[nameof(Party)];
        if (!setPt.AgingDisabled)
        {
            var cutPt = now.AddDays(-setPt.WarningDays);
            foreach (var x in await db.Parties.OnlyActive()
                .Where(p => (isLeadership || !p.IsClassified) && !p.AgingDisabled && (p.ModifiedAt ?? p.CreatedAt) < cutPt)
                .OrderBy(p => p.ModifiedAt ?? p.CreatedAt)
                .Select(p => new { p.Id, p.Name, p.CaseNumber, Reference = p.ModifiedAt ?? p.CreatedAt })
                .Take(max).ToListAsync(cancellationToken))
            {
                result.Add(new DashboardStaleRecord(DashboardRecordType.Party, x.Name, x.CaseNumber, $"/parteien/{x.Id}",
                    RecencyAssessment.Level(setPt.WarningDays, setPt.StaleDays, x.Reference, now), x.Reference));
            }
        }

        var setDr = settings[nameof(DrugRoute)];
        if (!setDr.AgingDisabled)
        {
            var cutDr = now.AddDays(-setDr.WarningDays);
            foreach (var x in await db.DrugRoutes.OnlyActive()
                .Where(r => (isLeadership || !r.IsClassified) && !r.AgingDisabled && (r.ModifiedAt ?? r.CreatedAt) < cutDr)
                .OrderBy(r => r.ModifiedAt ?? r.CreatedAt)
                .Select(r => new { r.Id, Name = r.Designation, r.CaseNumber, Reference = r.ModifiedAt ?? r.CreatedAt })
                .Take(max).ToListAsync(cancellationToken))
            {
                result.Add(new DashboardStaleRecord(DashboardRecordType.DrugRoute, x.Name, x.CaseNumber, $"/drogenrouten/{x.Id}",
                    RecencyAssessment.Level(setDr.WarningDays, setDr.StaleDays, x.Reference, now), x.Reference));
            }
        }

        var setO = settings[nameof(Operation)];
        if (!setO.AgingDisabled)
        {
            var cutO = now.AddDays(-setO.WarningDays);
            foreach (var x in await db.Operations.OnlyActive()
                .Where(o => (isLeadership || !o.IsClassified) && !o.AgingDisabled && (o.ModifiedAt ?? o.CreatedAt) < cutO)
                .OrderBy(o => o.ModifiedAt ?? o.CreatedAt)
                .Select(o => new { o.Id, Name = o.Title, o.CaseNumber, Reference = o.ModifiedAt ?? o.CreatedAt })
                .Take(max).ToListAsync(cancellationToken))
            {
                result.Add(new DashboardStaleRecord(DashboardRecordType.Operation, x.Name, x.CaseNumber, $"/operationen/{x.Id}",
                    RecencyAssessment.Level(setO.WarningDays, setO.StaleDays, x.Reference, now), x.Reference));
            }
        }

        var afterTaskforces = new List<DashboardStaleRecord>();
        var setV = settings[nameof(Case)];
        if (!setV.AgingDisabled)
        {
            var cutV = now.AddDays(-setV.WarningDays);
            foreach (var x in await db.Cases.OnlyActive()
                .Where(v => (isLeadership || !v.IsClassified) && !v.AgingDisabled && (v.ModifiedAt ?? v.CreatedAt) < cutV)
                .OrderBy(v => v.ModifiedAt ?? v.CreatedAt)
                .Select(v => new { v.Id, Name = v.Title, v.CaseNumber, Reference = v.ModifiedAt ?? v.CreatedAt })
                .Take(max).ToListAsync(cancellationToken))
            {
                afterTaskforces.Add(new DashboardStaleRecord(DashboardRecordType.Case, x.Name, x.CaseNumber, $"/vorgaenge/{x.Id}",
                    RecencyAssessment.Level(setV.WarningDays, setV.StaleDays, x.Reference, now), x.Reference));
            }
        }

        return new UpdateNeedRows(result, afterTaskforces);
    }

    private async Task<List<DashboardStaleRecord>> LoadTaskforceUpdateNeedAsync(bool isLeadership, string? meId, int max,
        CancellationToken cancellationToken)
    {
        var settings = await recency.GetAllSettingsAsync(cancellationToken);
        var now = DateTime.UtcNow;
        var result = new List<DashboardStaleRecord>();
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        var setT = settings[nameof(Taskforce)];
        if (!setT.AgingDisabled)
        {
            var cutT = now.AddDays(-setT.WarningDays);
            foreach (var x in await db.Taskforces.OnlyVisible(db, isLeadership, meId).OnlyActive()
                .Where(t => !t.AgingDisabled && (t.ModifiedAt ?? t.CreatedAt) < cutT)
                .OrderBy(t => t.ModifiedAt ?? t.CreatedAt)
                .Select(t => new { t.Id, t.Name, t.CaseNumber, Reference = t.ModifiedAt ?? t.CreatedAt })
                .Take(max).ToListAsync(cancellationToken))
            {
                result.Add(new DashboardStaleRecord(DashboardRecordType.Taskforce, x.Name, x.CaseNumber, $"/taskforces/{x.Id}",
                    RecencyAssessment.Level(setT.WarningDays, setT.StaleDays, x.Reference, now), x.Reference));
            }
        }

        return result;
    }

    public async Task<List<DashboardFactionHazard>> GetFactionsByHazardAsync(bool isLeadership,
        CancellationToken cancellationToken = default)
        => (await cache.GetOrAddAsync("dashboard.factions-hazard", new DashboardAudience(isLeadership),
            ct => Leaf(() => LoadFactionsByHazardAsync(isLeadership, ct), ct), cancellationToken)).ToList();

    private async Task<List<DashboardFactionHazard>> LoadFactionsByHazardAsync(bool isLeadership, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        // Most dangerous first; hazard level derived on-read from the threat score, no score sorts last.
        var rows = await db.Factions.OnlyActive()
            .Where(f => isLeadership || !f.IsClassified)
            .OrderByDescending(f => f.ThreatScore ?? 0)
            .ThenBy(f => f.Name)
            .Select(f => new { f.Id, f.Name, f.CaseNumber, f.ThreatScore })
            .ToListAsync(cancellationToken);

        return rows.Select(f => new DashboardFactionHazard(
            f.Id, f.Name, f.CaseNumber, $"/fraktionen/{f.Id}", HazardLevelLogic.From(f.ThreatScore))).ToList();
    }

    public async Task<List<DashboardFactionHazard>> GetPeopleByHazardAsync(bool isLeadership,
        CancellationToken cancellationToken = default)
        => (await cache.GetOrAddAsync("dashboard.people-hazard", new DashboardAudience(isLeadership),
            ct => Leaf(() => LoadPeopleByHazardAsync(isLeadership, ct), ct), cancellationToken)).ToList();

    private async Task<List<DashboardFactionHazard>> LoadPeopleByHazardAsync(bool isLeadership, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        // Counterpart to the faction tile, most dangerous first; only scored people (> 0), top 15.
        var rows = await db.People.OnlyActive()
            .Where(p => (isLeadership || !p.IsClassified) && p.ThreatScore != null && p.ThreatScore > 0)
            .OrderByDescending(p => p.ThreatScore)
            .ThenBy(p => p.Name)
            .Select(p => new { p.Id, p.Name, p.CaseNumber, p.ThreatScore })
            .Take(15)
            .ToListAsync(cancellationToken);

        return rows.Select(p => new DashboardFactionHazard(
            p.Id, p.Name, p.CaseNumber, $"/personen/{p.Id}", HazardLevelLogic.From(p.ThreatScore))).ToList();
    }

    // fan-out leaves only
    private Task<T> Leaf<T>(Func<Task<T>> query, CancellationToken ct) => _gate.RunAsync(query, ct);

    // same list the inbox shows
    private static async Task<PromotionStanding> StandingAsync(AppDbContext db, string? meId, CancellationToken cancellationToken)
        => PromotionStanding.Of(meId is null
            ? null
            : await db.Users.AsNoTracking().FirstOrDefaultAsync(a => a.Id == meId, cancellationToken));

    public async Task<DashboardDistributions> GetDistributionsAsync(bool isLeadership, string? meId, CancellationToken cancellationToken = default)
    {
        var shared = cache.GetOrAddAsync("dashboard.distributions", new DashboardAudience(isLeadership),
            ct => LoadSharedDistributionsAsync(isLeadership, ct), cancellationToken);
        var taskforces = Leaf(() => CountRequestedTaskforcesAsync(isLeadership, meId, cancellationToken), cancellationToken);
        var promotions = Leaf(() => CountPromotionsAsync(meId, cancellationToken), cancellationToken);
        await Task.WhenAll(shared, taskforces, promotions);
        var s = await shared;

        // Five sub-counts.
        var openRequestsByKind = new List<DistributionSegment>
        {
            new("Hochstufung", s.Upgrades),
            new("Registrierung", s.Registrations),
            new("Namensänderung", s.NameChanges),
            new("Taskforce", await taskforces),
            new("Beförderung", await promotions),
        };

        return new DashboardDistributions(s.CasesByClassification, s.MeasureOutcomes, s.FactionsByHazard, openRequestsByKind);
    }

    private async Task<SharedDistributions> LoadSharedDistributionsAsync(bool isLeadership, CancellationToken cancellationToken)
    {
        var charts = Leaf(() => LoadChartDistributionsAsync(isLeadership, cancellationToken), cancellationToken);
        var requests = Leaf(() => CountSharedRequestParts(isLeadership, cancellationToken), cancellationToken);
        await Task.WhenAll(charts, requests);
        var c = await charts;
        var r = await requests;
        return new SharedDistributions(c.Cases, c.Outcomes, c.Factions, r.Upgrades, r.Registrations, r.NameChanges);
    }

    private async Task<(int Upgrades, int Registrations, int NameChanges)> CountSharedRequestParts(
        bool isLeadership, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return (await requestService.GetOpenCountAsync(isLeadership, cancellationToken),
            await db.Users.CountAsync(a => a.Status == AgentStatus.Pending, cancellationToken),
            await db.Users.CountAsync(a => a.NameChangeRequestedAt != null, cancellationToken));
    }

    private async Task<(List<DistributionSegment> Cases, List<DistributionSegment> Outcomes, List<DistributionSegment> Factions)>
        LoadChartDistributionsAsync(bool isLeadership, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        // Cases by classification; all enum values filled so the legend stays stable.
        var classificationCount = (await db.Cases.OnlyActive()
                .Where(v => isLeadership || !v.IsClassified)
                .GroupBy(v => v.Classification)
                .Select(g => new { Value = g.Key, Count = g.Count() })
                .ToListAsync(cancellationToken))
            .ToDictionary(x => x.Value, x => x.Count);
        var casesByClassification = ClassificationDisplay.All
            .Select(e => new DistributionSegment(ClassificationDisplay.Name(e), classificationCount.GetValueOrDefault(e)))
            .ToList();

        // Person-doc outcomes; classification filtered via the parent person (INNER JOIN also hides deleted ones).
        var outcomeCount = (await db.PersonDocs
                .Where(d => isLeadership || !d.Person!.IsClassified)
                .GroupBy(d => d.Outcome)
                .Select(g => new { Value = g.Key, Count = g.Count() })
                .ToListAsync(cancellationToken))
            .ToDictionary(x => x.Value, x => x.Count);
        var measureOutcomes = MeasureOutcomeDisplay.All
            .Select(a => new DistributionSegment(MeasureOutcomeDisplay.Name(a), outcomeCount.GetValueOrDefault(a)))
            .ToList();

        // Factions by hazard, derived on-read from the threat score; bucketed in-memory to avoid a CASE translation.
        var scores = await db.Factions.OnlyActive()
            .Where(f => isLeadership || !f.IsClassified)
            .Select(f => f.ThreatScore)
            .ToListAsync(cancellationToken);
        var hazardCount = scores
            .GroupBy(HazardLevelLogic.From)
            .ToDictionary(g => g.Key, g => g.Count());
        var factionsByHazard = HazardLevelLogic.All
            .Select(s => new DistributionSegment(HazardLevelLogic.Name(s), hazardCount.GetValueOrDefault(s)))
            .ToList();

        return (casesByClassification, measureOutcomes, factionsByHazard);
    }
}
