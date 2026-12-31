using Microsoft.Extensions.Caching.Memory;
using NOOSE_Website.Data.Entities.Cases;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.DrugRoutes;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.Groups;
using NOOSE_Website.Data.Entities.Operations;
using NOOSE_Website.Data.Entities.Parties;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Data.Entities.Taskforces;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Infrastructure.Audit;
using NOOSE_Website.Models.Dashboard;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>The dashboard cube and pulse: same visibility as the tiles, nothing hidden shows through.</summary>
public sealed class DashboardInventoryTests
{
    private const int WarningDays = 10;
    private const int StaleDays = 30;
    private const int Day = 86400;

    private static readonly DateTime _now = new(2026, 12, 16, 12, 0, 0, DateTimeKind.Utc);

    private sealed class FixedClock(DateTime utc) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(utc);
    }

    private static DashboardService Build(SqliteTestContext ctx, DateTime? now = null)
    {
        var requests = Substitute.For<IRequestService>();
        var recency = Substitute.For<IRecencyService>();
        var settings = new RecencySettings(WarningDays, StaleDays, false);
        recency.GetAllSettingsAsync(Arg.Any<CancellationToken>()).Returns(new Dictionary<string, RecencySettings>
        {
            [nameof(Person)] = settings,
            [nameof(Faction)] = settings,
            [nameof(PersonGroup)] = settings,
            [nameof(Party)] = settings,
            [nameof(DrugRoute)] = settings,
            [nameof(Operation)] = settings,
            [nameof(Taskforce)] = settings,
            [nameof(Case)] = settings,
        });
        TimeProvider clock = now is { } fixedNow ? new FixedClock(fixedNow) : TimeProvider.System;
        var cache = new DashboardCache(new MemoryCache(new MemoryCacheOptions()), clock);
        return new DashboardService(ctx.Factory, requests, recency, cache, DbFanOutGate.Unbounded, clock);
    }

    private static Taskforce Force(string id, DateTime created, bool classified = false) => new()
    {
        Id = id, Name = id, CaseNumber = $"FIB-TF-{id}", Status = TaskforceStatus.Approved, IsClassified = classified,
        CreatedAt = created,
    };

    private static PersonGroup Group(string id, DateTime created)
        => new() { Id = id, Name = id, CaseNumber = $"FIB-G-{id}", CreatedAt = created };

    private static Party PartyOf(string id, DateTime created)
        => new() { Id = id, Name = id, CaseNumber = $"FIB-PT-{id}", CreatedAt = created };

    private static Operation OperationOf(string id, DateTime created)
        => new() { Id = id, Title = id, CaseNumber = $"FIB-OP-{id}", CreatedAt = created };

    private static DrugRoute Route(string id, DateTime created)
        => new() { Id = id, Designation = id, CaseNumber = $"FIB-DR-{id}", CreatedAt = created };

    private static AuditLog Entry(DateTime utc, string agentId, string personId = "open") => new()
    {
        Timestamp = utc, AgentId = agentId, EntityType = nameof(Person), EntityId = personId, Action = AuditAction.Modified,
    };

    private static int Count(IEnumerable<InventoryCell> cells, Func<InventoryCell, bool> match)
        => cells.Where(match).Sum(c => c.Count);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Cells_add_up_to_the_tiles(bool leadership)
    {
        using var ctx = new SqliteTestContext();
        var old = DateTime.UtcNow.AddDays(-100);
        var fresh = DateTime.UtcNow.AddDays(-1);
        using (var db = ctx.NewContext())
        {
            db.People.AddRange(
                Seed.Person("p1", "Old", p => p.CreatedAt = old),
                Seed.Person("p2", "Secret", p => { p.CreatedAt = fresh; p.SecrecyLevel = DocumentClassification.Leadership; }),
                Seed.Person("p3", "Filed", p => { p.CreatedAt = old; p.IsArchived = true; }),
                Seed.Person("p4", "Trashed", p => { p.CreatedAt = old; p.IsDeleted = true; }));
            db.Factions.AddRange(
                Seed.Faction("f1", "Old", f => f.CreatedAt = old),
                Seed.Faction("f2", "State", f => { f.CreatedAt = old; f.IsStateFaction = true; }));
            db.PersonGroups.Add(Group("g1", old));
            db.Parties.Add(PartyOf("pt1", fresh));
            db.DrugRoutes.Add(Route("r1", old));
            db.Operations.Add(OperationOf("o1", fresh));
            db.Cases.AddRange(
                Seed.Case("c1", "Open", c => { c.CreatedAt = old; c.Status = CaseStatus.Open; }),
                Seed.Case("c2", "Done", c => { c.CreatedAt = old; c.Status = CaseStatus.Completed; }));
            db.Taskforces.AddRange(Force("t1", old, classified: true), Force("t2", fresh));
            db.SaveChanges();
        }
        var service = Build(ctx);
        var scope = leadership ? TestScopes.Board("lead") : TestScopes.Field("me");

        var tiles = await service.GetMetricsAsync(scope);
        var cells = await service.GetInventoryAsync(scope);

        Assert.Equal(tiles.People, Count(cells, c => c.Type == DashboardRecordType.Person));
        Assert.Equal(tiles.FactionsAndGroups, Count(cells, c => c.Type is DashboardRecordType.Faction
            or DashboardRecordType.PersonGroup or DashboardRecordType.Party));
        Assert.Equal(tiles.Operations, Count(cells, c => c.Type == DashboardRecordType.Operation));
        Assert.Equal(tiles.OpenCases, Count(cells, c => c.Type == DashboardRecordType.Case && !c.Done));
        Assert.Equal(1, Count(cells, c => c.Done));
        Assert.Equal(tiles.StaleRecords, Count(cells, c => c.Recency == RecencyLevel.Stale));
        Assert.Equal(tiles.Classified, Count(cells, c => c.Restricted == true));
        Assert.Equal(1, Count(cells, c => c.Type == DashboardRecordType.DrugRoute));
    }

    [Fact]
    public async Task Restricted_is_null_without_leadership()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.People.Add(Seed.Person("open", "Open", p => p.CreatedAt = _now));
            db.People.Add(Seed.Person("listed", "Listed", p => { p.CreatedAt = _now; p.SecrecyLevel = DocumentClassification.Sap; }));
            db.People.Add(Seed.Person("hidden", "Hidden", p =>
            {
                p.CreatedAt = _now;
                p.SecrecyLevel = DocumentClassification.Leadership;
                p.Classification = Classification.SecuredStateThreatening;
            }));
            db.SapGrants.Add(new SapGrant { EntityType = nameof(Person), EntityId = "listed", AgentId = "junior", GrantedAt = _now });
            db.SaveChanges();
        }
        var service = Build(ctx, _now);

        var cells = await service.GetInventoryAsync(TestScopes.Field("junior"));
        var others = await service.GetInventoryAsync(TestScopes.Field("other"));

        // restriction splits nothing
        var cell = Assert.Single(cells);
        Assert.Equal(2, cell.Count);
        Assert.Null(cell.Restricted);
        Assert.Equal(Classification.Unknown, cell.Classification);
        Assert.Equal(1, Assert.Single(others).Count);
    }

    [Fact]
    public async Task State_factions_and_exempt_records_count_as_fresh()
    {
        using var ctx = new SqliteTestContext();
        var old = _now.AddDays(-100);
        using (var db = ctx.NewContext())
        {
            db.People.Add(Seed.Person("p1", "Old", p => p.CreatedAt = old));
            db.People.Add(Seed.Person("p2", "Exempt", p => { p.CreatedAt = old; p.AgingDisabled = true; }));
            db.Factions.Add(Seed.Faction("f1", "State", f => { f.CreatedAt = old; f.IsStateFaction = true; }));
            db.Factions.Add(Seed.Faction("f2", "Exempt", f => { f.CreatedAt = old; f.AgingDisabled = true; }));
            db.SaveChanges();
        }

        var cells = await Build(ctx, _now).GetInventoryAsync(TestScopes.Board("lead"));

        Assert.Equal(1, Count(cells, c => c.Type == DashboardRecordType.Person && c.Recency == RecencyLevel.Fresh));
        Assert.Equal(1, Count(cells, c => c.Type == DashboardRecordType.Person && c.Recency == RecencyLevel.Stale));
        Assert.Equal(2, Count(cells, c => c.Type == DashboardRecordType.Faction && c.Recency == RecencyLevel.Fresh));
    }

    [Theory]
    [InlineData(StaleDays * Day, RecencyLevel.Stale)]
    [InlineData(StaleDays * Day - 1, RecencyLevel.Warning)]
    [InlineData(WarningDays * Day, RecencyLevel.Warning)]
    [InlineData(WarningDays * Day - 1, RecencyLevel.Fresh)]
    public async Task Age_bands_match_the_traffic_light_at_the_boundaries(int ageSeconds, RecencyLevel expected)
    {
        using var ctx = new SqliteTestContext();
        var reference = _now.AddSeconds(-ageSeconds);
        using (var db = ctx.NewContext())
        {
            db.People.Add(Seed.Person("p1", "Person", p => { p.CreatedAt = _now.AddDays(-200); p.ModifiedAt = reference; }));
            db.Factions.Add(Seed.Faction("f1", "Faction", f => f.CreatedAt = reference));
            db.PersonGroups.Add(Group("g1", reference));
            db.Parties.Add(PartyOf("pt1", reference));
            db.DrugRoutes.Add(Route("r1", reference));
            db.Operations.Add(OperationOf("o1", reference));
            db.Cases.Add(Seed.Case("c1", "Case", c => c.CreatedAt = reference));
            db.Taskforces.Add(Force("t1", reference));
            db.SaveChanges();
        }

        var cells = await Build(ctx, _now).GetInventoryAsync(TestScopes.Board("lead"));

        Assert.Equal(expected, RecencyAssessment.Level(WarningDays, StaleDays, reference, _now));
        Assert.Equal(8, cells.Count);
        Assert.All(cells, c => Assert.Equal(expected, c.Recency));
    }

    [Fact]
    public async Task Only_people_and_factions_carry_a_hazard()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.People.Add(Seed.Person("p1", "Rated", p => p.ThreatScore = 80));
            db.People.Add(Seed.Person("p2", "Unrated"));
            db.Factions.Add(Seed.Faction("f1", "Rated", f => f.ThreatScore = 30));
            db.PersonGroups.Add(Group("g1", _now));
            db.Parties.Add(PartyOf("pt1", _now));
            db.DrugRoutes.Add(Route("r1", _now));
            db.Operations.Add(OperationOf("o1", _now));
            db.Cases.Add(Seed.Case("c1"));
            db.Taskforces.Add(Force("t1", _now));
            db.SaveChanges();
        }
        var service = Build(ctx, _now);

        var cells = await service.GetInventoryAsync(TestScopes.Board("lead"));
        var rated = await service.GetPeopleByHazardAsync(TestScopes.Board("lead"));

        Assert.Equal(new[] { HazardLevel.No, HazardLevel.Critical },
            cells.Where(c => c.Type == DashboardRecordType.Person).Select(c => c.Hazard!.Value).Order());
        Assert.Equal(HazardLevel.Medium, Assert.Single(cells, c => c.Type == DashboardRecordType.Faction).Hazard);
        Assert.All(cells.Where(c => c.Type is not (DashboardRecordType.Person or DashboardRecordType.Faction)),
            c => Assert.Null(c.Hazard));
        Assert.Null(Assert.Single(cells, c => c.Type == DashboardRecordType.Taskforce).Classification);
        Assert.Equal(80, Assert.Single(rated).Score);
    }

    [Fact]
    public async Task Taskforces_follow_the_viewer_not_the_shared_cache()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.People.Add(Seed.Person("p1"));
            db.Taskforces.AddRange(Force("t1", _now), Force("t2", _now, classified: true));
            db.TaskforceAgents.Add(new TaskforceAgent { TaskforceId = "t1", AgentId = "member" });
            db.SaveChanges();
        }
        var service = Build(ctx, _now);
        static bool IsForce(InventoryCell c) => c.Type == DashboardRecordType.Taskforce;

        var member = await service.GetInventoryAsync(TestScopes.Field("member"));
        var other = await service.GetInventoryAsync(TestScopes.Field("other"));
        var lead = await service.GetInventoryAsync(TestScopes.Board("lead"));

        Assert.Equal(1, Count(member, IsForce));
        Assert.Equal(0, Count(other, IsForce));
        Assert.Equal(2, Count(lead, IsForce));
        Assert.Equal(1, Count(other, c => c.Type == DashboardRecordType.Person));
    }

    [Fact]
    public async Task Partners_get_no_figures()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.People.Add(Seed.Person("open"));
            db.AuditLogs.Add(Entry(_now, "partner"));
            db.SaveChanges();
        }
        var service = Build(ctx, _now);
        var partner = TestScopes.Partner(PartnerAgency.LSPD);

        Assert.Empty(await service.GetInventoryAsync(partner));
        var pulse = await service.GetPulseAsync(partner);
        Assert.True(pulse.OwnOnly);
        Assert.All(pulse.Days, d => Assert.Equal(0, d.Count));
    }

    [Fact]
    public async Task Pulse_counts_only_own_entries_without_leadership()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.People.Add(Seed.Person("open"));
            db.People.Add(Seed.Person("hidden", "Hidden", p => p.SecrecyLevel = DocumentClassification.Leadership));
            db.AuditLogs.AddRange(Entry(_now, "junior"), Entry(_now, "other"), Entry(_now, "junior", "hidden"));
            db.SaveChanges();
        }
        var service = Build(ctx, _now);

        var own = await service.GetPulseAsync(TestScopes.Field("junior"));
        var all = await service.GetPulseAsync(TestScopes.Board("lead"));

        Assert.True(own.OwnOnly);
        Assert.Equal(1, own.Days.Sum(d => d.Count));
        Assert.False(all.OwnOnly);
        Assert.Equal(3, all.Days.Sum(d => d.Count));
    }

    [Fact]
    public async Task Pulse_has_thirty_days_in_local_time()
    {
        using var ctx = new SqliteTestContext();
        // after spring change
        var now = new DateTime(2026, 3, 30, 12, 0, 0, DateTimeKind.Utc);
        static DateTime Utc(int month, int day, int hour) => new(2026, month, day, hour, 30, 0, DateTimeKind.Utc);
        using (var db = ctx.NewContext())
        {
            db.AuditLogs.AddRange(
                Entry(Utc(3, 29, 22), "lead"),
                Entry(Utc(3, 28, 23), "lead"),
                Entry(Utc(2, 28, 23), "lead"),
                Entry(Utc(2, 28, 22), "lead"));
            db.SaveChanges();
        }

        var pulse = await Build(ctx, now).GetPulseAsync(TestScopes.Board("lead"));

        Assert.Equal(30, pulse.Days.Count);
        Assert.Equal(new DateOnly(2026, 3, 1), pulse.Days[0].Day);
        Assert.Equal(new DateOnly(2026, 3, 30), pulse.Days[^1].Day);
        Assert.Equal(1, pulse.Days[0].Count);
        Assert.Equal(1, pulse.Days[^2].Count);
        Assert.Equal(1, pulse.Days[^1].Count);
        Assert.Equal(3, pulse.Days.Sum(d => d.Count));
    }
}
