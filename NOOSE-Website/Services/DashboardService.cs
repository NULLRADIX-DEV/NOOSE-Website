using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Authorization;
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
using NOOSE_Website.Models.Statistics;
using NOOSE_Website.Services.Dashboard;

namespace NOOSE_Website.Services;

public class DashboardService(IDbContextFactory<AppDbContext> dbFactory, IRequestService requestService,
    IRecencyService recency, DashboardCache cache, DbFanOutGate gate, TimeProvider? clock = null) : IDashboardService
{
    private readonly DbFanOutGate _gate = gate;
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;

    private sealed record SharedMetrics(int People, int Organisations, int Operations, int OpenCases,
        int OpenRequests, int Classified, int StaleRecords);

    private sealed record UpdateNeedRows(List<DashboardStaleRecord> BeforeTaskforces, List<DashboardStaleRecord> AfterTaskforces);

    private sealed record SharedDistributions(IReadOnlyList<DistributionSegment> CasesByClassification,
        IReadOnlyList<DistributionSegment> MeasureOutcomes, IReadOnlyList<DistributionSegment> FactionsByHazard,
        int Upgrades, int Registrations, int NameChanges);

    public async Task<DashboardMetrics> GetMetricsAsync(ViewerScope scope, Task<PersonalRequestCounts>? requestCounts = null,
        CancellationToken cancellationToken = default)
    {
        var audience = await AudienceAsync(scope, cancellationToken);
        var shared = cache.GetOrAddAsync("dashboard.metrics", audience,
            ct => LoadSharedMetricsAsync(audience, ct), cancellationToken);
        var counts = requestCounts ?? GetPersonalRequestCountsAsync(scope, cancellationToken);
        var stale = Leaf(() => CountStaleTaskforcesAsync(scope, cancellationToken), cancellationToken);
        await Task.WhenAll(shared, counts, stale);
        var s = await shared;
        var p = await counts;

        return new DashboardMetrics(s.People, s.Organisations, s.Operations, s.OpenCases,
            s.OpenRequests + p.Taskforces + p.Promotions, s.Classified, s.StaleRecords + await stale);
    }

    private async Task<SharedMetrics> LoadSharedMetricsAsync(DashboardAudience audience, CancellationToken cancellationToken)
    {
        var counts = Leaf(() => CountRecordsAsync(audience.Clearance, cancellationToken), cancellationToken);
        // leadership, supervision only
        var classified = audience.LeadershipRead
            ? Leaf(() => CountClassifiedAsync(audience.Clearance, cancellationToken), cancellationToken)
            : Task.FromResult(0);
        var stale = Leaf(() => CountStaleAsync(audience.Clearance, cancellationToken), cancellationToken);
        var requests = Leaf(() => CountSharedRequestsAsync(audience, cancellationToken), cancellationToken);
        await Task.WhenAll(counts, classified, stale, requests);
        var c = await counts;
        return new SharedMetrics(c.People, c.Organisations, c.Operations, c.OpenCases, await requests, await classified, await stale);
    }

    private async Task<(int People, int Organisations, int Operations, int OpenCases)> CountRecordsAsync(
        ClearanceScope clearance, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        // matches list view
        var people = await db.People.OnlyActive().OnlyVisible(db, clearance).CountAsync(cancellationToken);
        var factions = await db.Factions.OnlyActive().OnlyVisible(db, clearance).CountAsync(cancellationToken);
        var groups = await db.PersonGroups.OnlyActive().OnlyVisible(db, clearance).CountAsync(cancellationToken);
        var parties = await db.Parties.OnlyActive().OnlyVisible(db, clearance).CountAsync(cancellationToken);
        var operations = await db.Operations.OnlyActive().OnlyVisible(db, clearance).CountAsync(cancellationToken);

        // Open cases = not yet completed/archived.
        var openCases = await db.Cases.OnlyActive().OnlyVisible(db, clearance)
            .CountAsync(v => v.Status != CaseStatus.Completed && v.Status != CaseStatus.Archived, cancellationToken);
        return (people, factions + groups + parties, operations, openCases);
    }

    private async Task<int> CountClassifiedAsync(ClearanceScope clearance, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.People.OnlyActive().OnlyVisible(db, clearance).OnlyRestricted().CountAsync(cancellationToken)
            + await db.Factions.OnlyActive().OnlyVisible(db, clearance).OnlyRestricted().CountAsync(cancellationToken)
            + await db.PersonGroups.OnlyActive().OnlyVisible(db, clearance).OnlyRestricted().CountAsync(cancellationToken)
            + await db.Parties.OnlyActive().OnlyVisible(db, clearance).OnlyRestricted().CountAsync(cancellationToken)
            + await db.DrugRoutes.OnlyActive().OnlyVisible(db, clearance).OnlyRestricted().CountAsync(cancellationToken)
            + await db.Operations.OnlyActive().OnlyVisible(db, clearance).OnlyRestricted().CountAsync(cancellationToken)
            + await db.Taskforces.OnlyActive().CountAsync(t => t.IsClassified, cancellationToken)
            + await db.Cases.OnlyActive().OnlyVisible(db, clearance).OnlyRestricted().CountAsync(cancellationToken);
    }

    private async Task<int> CountSharedRequestsAsync(DashboardAudience audience, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await requestService.GetOpenCountAsync(audience.Viewer, cancellationToken)
            + await db.Users.CountAsync(a => a.Status == AgentStatus.Pending, cancellationToken)
            + await db.Users.CountAsync(a => a.NameChangeRequestedAt != null, cancellationToken);
    }

    private async Task<int> CountStaleAsync(ClearanceScope clearance, CancellationToken cancellationToken)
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
        return (settings[nameof(Person)].AgingDisabled ? 0 : await db.People.OnlyActive().OnlyVisible(db, clearance).CountAsync(p => !p.AgingDisabled && (p.ModifiedAt ?? p.CreatedAt) < sP, cancellationToken))
            // factions age by their four facet stamps, so the cutoff test goes through the shared filter
            + (settings[nameof(Faction)].AgingDisabled ? 0 : await db.Factions.OnlyActive()
                .OnlyVisible(db, clearance)
                .Where(f => !f.IsStateFaction && !f.AgingDisabled)
                .Where(FactionRecency.ReferenceBefore(sF))
                .CountAsync(cancellationToken))
            + (settings[nameof(PersonGroup)].AgingDisabled ? 0 : await db.PersonGroups.OnlyActive().OnlyVisible(db, clearance).CountAsync(g => !g.AgingDisabled && (g.ModifiedAt ?? g.CreatedAt) < sG, cancellationToken))
            + (settings[nameof(Party)].AgingDisabled ? 0 : await db.Parties.OnlyActive().OnlyVisible(db, clearance).CountAsync(p => !p.AgingDisabled && (p.ModifiedAt ?? p.CreatedAt) < sPt, cancellationToken))
            + (settings[nameof(DrugRoute)].AgingDisabled ? 0 : await db.DrugRoutes.OnlyActive().OnlyVisible(db, clearance).CountAsync(r => !r.AgingDisabled && (r.ModifiedAt ?? r.CreatedAt) < sDr, cancellationToken))
            + (settings[nameof(Operation)].AgingDisabled ? 0 : await db.Operations.OnlyActive().OnlyVisible(db, clearance).CountAsync(o => !o.AgingDisabled && (o.ModifiedAt ?? o.CreatedAt) < sO, cancellationToken))
            + (settings[nameof(Case)].AgingDisabled ? 0 : await db.Cases.OnlyActive().OnlyVisible(db, clearance).CountAsync(v => !v.AgingDisabled && (v.ModifiedAt ?? v.CreatedAt) < sV, cancellationToken));
    }

    public async Task<PersonalRequestCounts> GetPersonalRequestCountsAsync(ViewerScope scope,
        CancellationToken cancellationToken = default)
    {
        var requested = Leaf(() => CountRequestedTaskforcesAsync(scope, cancellationToken), cancellationToken);
        var promotions = Leaf(() => CountPromotionsAsync(scope.MeId, cancellationToken), cancellationToken);
        await Task.WhenAll(requested, promotions);
        return new PersonalRequestCounts(await requested, await promotions);
    }

    private async Task<int> CountRequestedTaskforcesAsync(ViewerScope scope, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Taskforces.OnlyVisible(db, scope.MayAllTaskforces, scope.MeId).OnlyActive()
            .CountAsync(t => t.Status == TaskforceStatus.Requested, cancellationToken);
    }

    private async Task<int> CountStaleTaskforcesAsync(ViewerScope scope, CancellationToken cancellationToken)
    {
        var settings = await recency.GetAllSettingsAsync(cancellationToken);
        if (settings[nameof(Taskforce)].AgingDisabled)
        {
            return 0;
        }
        var sT = DateTime.UtcNow.AddDays(-settings[nameof(Taskforce)].StaleDays);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Taskforces.OnlyVisible(db, scope.MayAllTaskforces, scope.MeId).OnlyActive()
            .CountAsync(t => !t.AgingDisabled && (t.ModifiedAt ?? t.CreatedAt) < sT, cancellationToken);
    }

    private async Task<int> CountPromotionsAsync(string? meId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await PromotionRules.CountOpenAsync(db, await StandingAsync(db, meId, cancellationToken), cancellationToken);
    }

    public async Task<List<DashboardStaleRecord>> GetUpdateNeedAsync(ViewerScope scope, int max = 30,
        CancellationToken cancellationToken = default)
    {
        var audience = await AudienceAsync(scope, cancellationToken);
        var shared = cache.GetOrAddAsync($"dashboard.update-need.{max}", audience,
            ct => Leaf(() => LoadSharedUpdateNeedAsync(audience.Clearance, max, ct), ct), cancellationToken);
        var taskforces = Leaf(() => LoadTaskforceUpdateNeedAsync(scope, max, cancellationToken), cancellationToken);
        await Task.WhenAll(shared, taskforces);
        var rows = await shared;

        // Taskforces join early.
        return rows.BeforeTaskforces.Concat(await taskforces).Concat(rows.AfterTaskforces)
            .OrderBy(e => e.ReferenceUtc).Take(max).ToList();
    }

    private async Task<UpdateNeedRows> LoadSharedUpdateNeedAsync(ClearanceScope clearance, int max, CancellationToken cancellationToken)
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
                .OnlyVisible(db, clearance)
                .Where(p => !p.AgingDisabled && (p.ModifiedAt ?? p.CreatedAt) < cutP)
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
                .OnlyVisible(db, clearance)
                .Where(f => !f.IsStateFaction && !f.AgingDisabled)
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
                .OnlyVisible(db, clearance)
                .Where(g => !g.AgingDisabled && (g.ModifiedAt ?? g.CreatedAt) < cutG)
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
                .OnlyVisible(db, clearance)
                .Where(p => !p.AgingDisabled && (p.ModifiedAt ?? p.CreatedAt) < cutPt)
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
                .OnlyVisible(db, clearance)
                .Where(r => !r.AgingDisabled && (r.ModifiedAt ?? r.CreatedAt) < cutDr)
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
                .OnlyVisible(db, clearance)
                .Where(o => !o.AgingDisabled && (o.ModifiedAt ?? o.CreatedAt) < cutO)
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
                .OnlyVisible(db, clearance)
                .Where(v => !v.AgingDisabled && (v.ModifiedAt ?? v.CreatedAt) < cutV)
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

    private async Task<List<DashboardStaleRecord>> LoadTaskforceUpdateNeedAsync(ViewerScope scope, int max,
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
            foreach (var x in await db.Taskforces.OnlyVisible(db, scope.MayAllTaskforces, scope.MeId).OnlyActive()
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

    public async Task<List<DashboardFactionHazard>> GetFactionsByHazardAsync(ViewerScope scope,
        CancellationToken cancellationToken = default)
    {
        var audience = await AudienceAsync(scope, cancellationToken);
        return (await cache.GetOrAddAsync("dashboard.factions-hazard", audience,
            ct => Leaf(() => LoadFactionsByHazardAsync(audience.Clearance, ct), ct), cancellationToken)).ToList();
    }

    private async Task<List<DashboardFactionHazard>> LoadFactionsByHazardAsync(ClearanceScope clearance, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        // Most dangerous first; hazard level derived on-read from the threat score, no score sorts last.
        var rows = await db.Factions.OnlyActive()
            .OnlyVisible(db, clearance)
            .OrderByDescending(f => f.ThreatScore ?? 0)
            .ThenBy(f => f.Name)
            .Select(f => new { f.Id, f.Name, f.CaseNumber, f.ThreatScore })
            .ToListAsync(cancellationToken);

        return rows.Select(f => new DashboardFactionHazard(
            f.Id, f.Name, f.CaseNumber, $"/fraktionen/{f.Id}", HazardLevelLogic.From(f.ThreatScore), f.ThreatScore)).ToList();
    }

    public async Task<List<DashboardFactionHazard>> GetPeopleByHazardAsync(ViewerScope scope,
        CancellationToken cancellationToken = default)
    {
        var audience = await AudienceAsync(scope, cancellationToken);
        return (await cache.GetOrAddAsync("dashboard.people-hazard", audience,
            ct => Leaf(() => LoadPeopleByHazardAsync(audience.Clearance, ct), ct), cancellationToken)).ToList();
    }

    private async Task<List<DashboardFactionHazard>> LoadPeopleByHazardAsync(ClearanceScope clearance, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        // Counterpart to the faction tile, most dangerous first; only scored people (> 0), top 15.
        var rows = await db.People.OnlyActive()
            .OnlyVisible(db, clearance)
            .Where(p => p.ThreatScore != null && p.ThreatScore > 0)
            .OrderByDescending(p => p.ThreatScore)
            .ThenBy(p => p.Name)
            .Select(p => new { p.Id, p.Name, p.CaseNumber, p.ThreatScore })
            .Take(15)
            .ToListAsync(cancellationToken);

        return rows.Select(p => new DashboardFactionHazard(
            p.Id, p.Name, p.CaseNumber, $"/personen/{p.Id}", HazardLevelLogic.From(p.ThreatScore), p.ThreatScore)).ToList();
    }

    public async Task<IReadOnlyList<InventoryCell>> GetInventoryAsync(ViewerScope scope,
        CancellationToken cancellationToken = default)
    {
        if (!IsInside(scope))
        {
            return [];
        }
        var audience = await AudienceAsync(scope, cancellationToken);
        var shared = cache.GetOrAddAsync("dashboard.inventory", audience,
            ct => Leaf(() => LoadSharedInventoryAsync(audience, ct), ct), cancellationToken);
        // never cached
        var taskforces = Leaf(() => LoadTaskforceInventoryAsync(scope, cancellationToken), cancellationToken);
        await Task.WhenAll(shared, taskforces);
        return [.. await shared, .. await taskforces];
    }

    private async Task<List<InventoryCell>> LoadSharedInventoryAsync(DashboardAudience audience, CancellationToken cancellationToken)
    {
        var settings = await recency.GetAllSettingsAsync(cancellationToken);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await DashboardInventoryQuery.SharedAsync(db, audience.Clearance, audience.LeadershipRead, settings,
            _clock.GetUtcNow().UtcDateTime, cancellationToken);
    }

    private async Task<List<InventoryCell>> LoadTaskforceInventoryAsync(ViewerScope scope, CancellationToken cancellationToken)
    {
        var settings = await recency.GetAllSettingsAsync(cancellationToken);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await DashboardInventoryQuery.TaskforcesAsync(db, scope, settings[nameof(Taskforce)],
            _clock.GetUtcNow().UtcDateTime, cancellationToken);
    }

    public async Task<DashboardPulse> GetPulseAsync(ViewerScope scope, CancellationToken cancellationToken = default)
    {
        var today = MeetingTime.Day(_clock.GetUtcNow().UtcDateTime);
        var inside = IsInside(scope);
        var ownOnly = !inside || !scope.IsLeadership;
        if (!inside || (ownOnly && scope.MeId is null))
        {
            return new DashboardPulse(ownOnly, DashboardPulseQuery.Fill(today, new Dictionary<DateOnly, int>()));
        }
        // nothing hidden, shareable
        if (!ownOnly && scope.Clearance.SeesAll)
        {
            var audience = DashboardAudience.From(scope, onSapList: false);
            var shared = await cache.GetOrAddAsync($"dashboard.pulse.{today.DayNumber}", audience,
                ct => Leaf(() => LoadPulseAsync(audience.Viewer, ownId: null, today, ct), ct), cancellationToken);
            return new DashboardPulse(ownOnly, shared);
        }
        var days = await Leaf(() => LoadPulseAsync(scope, ownOnly ? scope.MeId : null, today, cancellationToken), cancellationToken);
        return new DashboardPulse(ownOnly, days);
    }

    private async Task<IReadOnlyList<ChartDay>> LoadPulseAsync(ViewerScope viewer, string? ownId, DateOnly today,
        CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var hidden = await LogVisibility.HiddenAsync(db, viewer, cancellationToken);
        var rows = db.AuditLogs.OnlyReadable(db, hidden);
        if (ownId is not null)
        {
            rows = rows.Where(a => a.AgentId == ownId);
        }
        return await DashboardPulseQuery.DaysAsync(rows, today, cancellationToken);
    }

    // partners have no figures
    private static bool IsInside(ViewerScope scope)
        => !scope.IsPartner && (scope.Clearance.IsInternal || scope.Clearance.SeesAll);

    /// <summary>Who shares the cached parts with this viewer; the loads read nothing else.</summary>
    private async Task<DashboardAudience> AudienceAsync(ViewerScope scope, CancellationToken cancellationToken)
    {
        var personal = DashboardAudience.From(scope, onSapList: true);
        var meId = personal.Clearance.MeId;
        if (meId is null)
        {
            return personal;
        }
        var listed = await cache.GetOrAddAsync("dashboard.sap-listed", personal,
            ct => Leaf(() => IsSapListedAsync(meId, ct), ct), cancellationToken);
        return DashboardAudience.From(scope, listed);
    }

    private async Task<bool> IsSapListedAsync(string meId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.SapGrants.AnyAsync(g => g.AgentId == meId, cancellationToken);
    }

    // fan-out leaves only
    private Task<T> Leaf<T>(Func<Task<T>> query, CancellationToken ct) => _gate.RunAsync(query, ct);

    // same list the inbox shows
    private static async Task<PromotionStanding> StandingAsync(AppDbContext db, string? meId, CancellationToken cancellationToken)
        => PromotionStanding.Of(meId is null
            ? null
            : await db.Users.AsNoTracking().FirstOrDefaultAsync(a => a.Id == meId, cancellationToken));

    public async Task<DashboardDistributions> GetDistributionsAsync(ViewerScope scope, Task<PersonalRequestCounts>? requestCounts = null,
        CancellationToken cancellationToken = default)
    {
        var audience = await AudienceAsync(scope, cancellationToken);
        var shared = cache.GetOrAddAsync("dashboard.distributions", audience,
            ct => LoadSharedDistributionsAsync(audience, ct), cancellationToken);
        var counts = requestCounts ?? GetPersonalRequestCountsAsync(scope, cancellationToken);
        await Task.WhenAll(shared, counts);
        var s = await shared;
        var p = await counts;

        // Five sub-counts.
        var openRequestsByKind = new List<DistributionSegment>
        {
            new("Hochstufung", s.Upgrades),
            new("Registrierung", s.Registrations),
            new("Namensänderung", s.NameChanges),
            new("Taskforce", p.Taskforces),
            new("Beförderung", p.Promotions),
        };

        return new DashboardDistributions(s.CasesByClassification, s.MeasureOutcomes, s.FactionsByHazard, openRequestsByKind);
    }

    private async Task<SharedDistributions> LoadSharedDistributionsAsync(DashboardAudience audience, CancellationToken cancellationToken)
    {
        var charts = Leaf(() => LoadChartDistributionsAsync(audience.Clearance, cancellationToken), cancellationToken);
        var requests = Leaf(() => CountSharedRequestParts(audience, cancellationToken), cancellationToken);
        await Task.WhenAll(charts, requests);
        var c = await charts;
        var r = await requests;
        return new SharedDistributions(c.Cases, c.Outcomes, c.Factions, r.Upgrades, r.Registrations, r.NameChanges);
    }

    private async Task<(int Upgrades, int Registrations, int NameChanges)> CountSharedRequestParts(
        DashboardAudience audience, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return (await requestService.GetOpenCountAsync(audience.Viewer, cancellationToken),
            await db.Users.CountAsync(a => a.Status == AgentStatus.Pending, cancellationToken),
            await db.Users.CountAsync(a => a.NameChangeRequestedAt != null, cancellationToken));
    }

    private async Task<(List<DistributionSegment> Cases, List<DistributionSegment> Outcomes, List<DistributionSegment> Factions)>
        LoadChartDistributionsAsync(ClearanceScope clearance, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        // Cases by classification; all enum values filled so the legend stays stable.
        var classificationCount = (await db.Cases.OnlyActive()
                .OnlyVisible(db, clearance)
                .GroupBy(v => v.Classification)
                .Select(g => new { Value = g.Key, Count = g.Count() })
                .ToListAsync(cancellationToken))
            .ToDictionary(x => x.Value, x => x.Count);
        var casesByClassification = ClassificationDisplay.All
            .Select(e => new DistributionSegment(ClassificationDisplay.Name(e), classificationCount.GetValueOrDefault(e)))
            .ToList();

        // follows parent person
        var people = db.People.OnlyVisible(db, clearance).Select(p => p.Id);
        var outcomeCount = (await db.PersonDocs
                .Where(d => people.Contains(d.PersonId))
                .GroupBy(d => d.Outcome)
                .Select(g => new { Value = g.Key, Count = g.Count() })
                .ToListAsync(cancellationToken))
            .ToDictionary(x => x.Value, x => x.Count);
        var measureOutcomes = MeasureOutcomeDisplay.All
            .Select(a => new DistributionSegment(MeasureOutcomeDisplay.Name(a), outcomeCount.GetValueOrDefault(a)))
            .ToList();

        // Factions by hazard, derived on-read from the threat score; bucketed in-memory to avoid a CASE translation.
        var scores = await db.Factions.OnlyActive()
            .OnlyVisible(db, clearance)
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
