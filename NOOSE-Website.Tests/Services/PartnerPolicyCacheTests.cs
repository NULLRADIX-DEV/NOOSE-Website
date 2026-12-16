using System.Data.Common;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Caching.Memory;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Investigations;
using NOOSE_Website.Data.Entities.Taskforces;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Infrastructure.CurrentUser;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Services;

/// <summary>Partner release sets from memory: one query per generation, retired by every write that changes them.</summary>
public sealed class PartnerPolicyCacheTests : IDisposable
{
    private const PartnerAgency Agency = PartnerAgency.LSPD;
    private static readonly string MemberUnit = PartnerUnits.ForLegacy(Agency, PartnerRank.Member);
    private static readonly string ChiefUnit = PartnerUnits.ForLegacy(Agency, PartnerRank.Chief);

    private readonly SqliteTestContext _ctx = new();
    private readonly PartnerReleaseGeneration _generation = new();
    private readonly CountingCommandInterceptor _commands = new();
    private readonly ManualTimeProvider _clock = new(DateTimeOffset.UtcNow);
    private readonly MemoryCache _cache = new(new MemoryCacheOptions());
    private readonly DbContextOptions<AppDbContext> _writeOptions;
    private readonly IDbContextFactory<AppDbContext> _readFactory;

    public PartnerPolicyCacheTests()
    {
        var user = new AuditChain.FixedUser(new CurrentUserInfo("admin", "Admin", false, false, false));
        _writeOptions = new DbContextOptionsBuilder<AppDbContext>(AuditChain.Options(_ctx, user))
            .AddInterceptors(new PartnerReleaseInterceptor(_generation))
            .Options;
        _readFactory = new TestDbContextFactory(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_ctx.Connection)
            .AddInterceptors(_commands)
            .Options);
    }

    public void Dispose()
    {
        _cache.Dispose();
        _ctx.Dispose();
    }

    private PartnerVisibilityPolicyService Service(IDbContextFactory<AppDbContext>? factory = null)
        => new(factory ?? _readFactory, new PartnerUnitService(_ctx.Factory, new MemoryCache(new MemoryCacheOptions())),
            _cache, _generation, _clock);

    /// <summary>Write through the production save chain plus the release interceptor.</summary>
    private void Write(Action<AppDbContext> change)
    {
        using var db = new AppDbContext(_writeOptions);
        change(db);
        db.SaveChanges();
    }

    private ClaimsPrincipal Partner(string id, string unitId = "")
    {
        var unit = unitId.Length == 0 ? MemberUnit : unitId;
        Write(db => db.Users.Add(Seed.Agent(id, configure: a =>
        {
            a.PartnerAgency = Agency;
            a.PartnerUnitId = unit;
        })));
        return ClaimsPrincipalBuilder.Agent(id).AsPartnerUnit(Agency, unit).Build();
    }

    private PartnerShare Share(string type, string? agentId = null, DateTime? validUntil = null)
    {
        var share = new PartnerShare
        {
            EntityType = type, EntityId = $"{type}-1", Agency = Agency, PartnerAgentId = agentId, ValidUntil = validUntil,
        };
        Write(db => db.PartnerShares.Add(share));
        return share;
    }

    private void Restrict(string unitId, params string[] types)
        => Write(db => db.PartnerUnits.Find(unitId)!.VisibilityJson =
            JsonSerializer.Serialize(new PartnerUnitVisibility { Types = types.ToList() }));

    [Fact]
    public async Task Second_call_runs_no_query()
    {
        var partner = Partner("p1");
        Share("Person");
        var first = await Service().GetAllowedTypesAsync(partner);
        _commands.Commands.Clear();

        var second = await Service().GetAllowedTypesAsync(partner);

        Assert.Empty(_commands.Commands);
        Assert.Contains("Person", second!);
        Assert.Equal(first!.OrderBy(t => t), second!.OrderBy(t => t));
    }

    [Fact]
    public async Task Other_claims_of_the_same_account_load_again()
    {
        var partner = Partner("p1");
        Share("Person");
        await Service().GetAllowedTypesAsync(partner);
        _commands.Commands.Clear();

        var other = ClaimsPrincipalBuilder.Agent("p1").AsPartnerUnit(Agency, MemberUnit).AsTru().Build();
        await Service().GetAllowedTypesAsync(other);

        Assert.NotEmpty(_commands.Commands);
    }

    [Fact]
    public async Task New_share_is_visible_after_save()
    {
        var partner = Partner("p1");
        Assert.DoesNotContain("Faction", (await Service().GetAllowedTypesAsync(partner))!);

        Share("Faction");

        Assert.Contains("Faction", (await Service().GetAllowedTypesAsync(partner))!);
    }

    [Fact]
    public async Task Revoked_share_is_gone_after_save()
    {
        var partner = Partner("p1");
        var share = Share("Faction");
        Assert.Contains("Faction", (await Service().GetAllowedTypesAsync(partner))!);

        Write(db => db.PartnerShares.Remove(db.PartnerShares.Find(share.Id)!));

        Assert.DoesNotContain("Faction", (await Service().GetAllowedTypesAsync(partner))!);
    }

    [Fact]
    public async Task Expired_share_is_gone_within_thirty_seconds()
    {
        var partner = Partner("p1");
        Share("Faction", validUntil: _clock.GetUtcNow().UtcDateTime.AddSeconds(20));
        Assert.Contains("Faction", (await Service().GetAllowedTypesAsync(partner))!);

        // before expiry
        _clock.Advance(TimeSpan.FromSeconds(19));
        _commands.Commands.Clear();
        Assert.Contains("Faction", (await Service().GetAllowedTypesAsync(partner))!);
        Assert.Empty(_commands.Commands);

        _clock.Advance(TimeSpan.FromSeconds(2));
        Assert.DoesNotContain("Faction", (await Service().GetAllowedTypesAsync(partner))!);
    }

    [Fact]
    public async Task Entry_is_read_again_after_thirty_seconds()
    {
        var partner = Partner("p1");
        Share("Faction", validUntil: _clock.GetUtcNow().UtcDateTime.AddDays(1));
        await Service().GetAllowedTypesAsync(partner);

        _clock.Advance(TimeSpan.FromSeconds(29));
        _commands.Commands.Clear();
        await Service().GetAllowedTypesAsync(partner);
        Assert.Empty(_commands.Commands);

        _clock.Advance(TimeSpan.FromSeconds(2));
        await Service().GetAllowedTypesAsync(partner);
        Assert.NotEmpty(_commands.Commands);
    }

    [Fact]
    public async Task Expiry_service_bumps()
    {
        Share("Faction", validUntil: DateTime.UtcNow.AddHours(-1));
        var before = _generation.Value;

        Assert.Equal(1, await new PartnerShareExpiryService(_ctx.Factory, _generation).ExpireDueAsync());

        Assert.True(_generation.Value > before);
    }

    [Fact]
    public async Task Taskforce_archive_bumps()
    {
        using (var db = _ctx.NewContext())
        {
            db.Taskforces.Add(new Taskforce
            {
                Id = "tf1", CaseNumber = "FIB-TF-2026-0001", Name = "Alpha", Status = TaskforceStatus.Approved,
                Scope = TaskforceScope.CrossAgency, CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            });
            db.SaveChanges();
        }
        var service = new TaskforceService(_ctx.Factory, NSubstitute.Substitute.For<ICaseNumberService>(),
            NSubstitute.Substitute.For<INotificationService>(), _generation);
        var before = _generation.Value;

        await service.ArchiveAsync("tf1", null, ClaimsPrincipalBuilder.Agent("lead").WithRank(Rank.Director).Build());

        Assert.True(_generation.Value > before);
    }

    [Fact]
    public async Task Two_partners_never_share_an_entry()
    {
        var first = Partner("p1");
        var second = Partner("p2");
        Share("Faction", agentId: "p1");
        Share("Party", agentId: "p2");

        for (var round = 0; round < 2; round++)
        {
            var mine = await Service().GetAllowedTypesAsync(first);
            var theirs = await Service().GetAllowedTypesAsync(second);
            Assert.Contains("Faction", mine!);
            Assert.DoesNotContain("Party", mine!);
            Assert.Contains("Party", theirs!);
            Assert.DoesNotContain("Faction", theirs!);
        }
    }

    [Fact]
    public async Task Entry_of_another_agency_claim_is_not_served()
    {
        var partner = Partner("p1");
        Share("Faction");
        Assert.Contains("Faction", (await Service().GetAllowedTypesAsync(partner))!);

        var elsewhere = ClaimsPrincipalBuilder.Agent("p1").AsPartnerUnit(PartnerAgency.DoJ, MemberUnit).Build();

        Assert.DoesNotContain("Faction", (await Service().GetAllowedTypesAsync(elsewhere))!);
    }

    [Fact]
    public async Task Unit_move_changes_the_set()
    {
        Restrict(MemberUnit, "Person");
        Restrict(ChiefUnit, "Faction");
        var partner = Partner("p1", MemberUnit);
        Share("Person");
        Share("Faction");
        var before = await Service().GetAllowedTypesAsync(partner);
        Assert.Contains("Person", before!);
        Assert.DoesNotContain("Faction", before!);

        Write(db => db.Users.Find("p1")!.PartnerUnitId = ChiefUnit);

        var after = await Service().GetAllowedTypesAsync(partner);
        Assert.Contains("Faction", after!);
        Assert.DoesNotContain("Person", after!);
    }

    [Fact]
    public void Lead_flag_and_agency_changes_bump_other_account_edits_do_not()
    {
        Partner("p1");

        var before = _generation.Value;
        Write(db => db.Users.Find("p1")!.Codename = "Owl");
        Assert.Equal(before, _generation.Value);

        Write(db => db.Users.Find("p1")!.IsPartnerUnitLead = true);
        Assert.Equal(before + 1, _generation.Value);

        Write(db => db.Users.Find("p1")!.PartnerAgency = PartnerAgency.DoJ);
        Assert.Equal(before + 2, _generation.Value);
    }

    [Fact]
    public async Task Non_partner_returns_null_without_a_query()
    {
        var agent = ClaimsPrincipalBuilder.Agent("a1").WithRank(Rank.SpecialAgent).Build();

        Assert.Null(await Service().GetAllowedTypesAsync(agent));
        Assert.Empty(_commands.Commands);
    }

    [Fact]
    public async Task Load_straddling_a_bump_is_not_served_after_it()
    {
        var partner = Partner("p1");
        using var model = _ctx.NewContext();
        var unitTable = model.Model.FindEntityType(typeof(PartnerUnit))!.GetTableName()!;
        var writer = new WriteOnCommand(unitTable, () => Share("Faction"));
        var factory = new TestDbContextFactory(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_ctx.Connection)
            .AddInterceptors(writer)
            .Options);

        Assert.DoesNotContain("Faction", (await Service(factory).GetAllowedTypesAsync(partner))!);
        Assert.True(writer.Fired);

        Assert.Contains("Faction", (await Service().GetAllowedTypesAsync(partner))!);
    }

    [Fact]
    public void Commit_of_a_transaction_bumps_after_the_save()
    {
        using var db = new AppDbContext(_writeOptions);
        using var tx = db.Database.BeginTransaction();
        var before = _generation.Value;

        db.PartnerShares.Add(new PartnerShare { EntityType = "Faction", EntityId = "f1", Agency = Agency });
        db.SaveChanges();
        var saved = _generation.Value;
        tx.Commit();

        Assert.True(saved > before);
        Assert.True(_generation.Value > saved);
    }

    [Fact]
    public void Nested_save_of_an_earlier_interceptor_keeps_the_bump()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_ctx.Connection)
            .AddInterceptors(new NestedSave(), new PartnerReleaseInterceptor(_generation))
            .Options;
        var before = _generation.Value;

        using (var db = new AppDbContext(options))
        {
            db.PartnerShares.Add(new PartnerShare { EntityType = "Faction", EntityId = "f1", Agency = Agency });
            db.SaveChanges();
        }

        Assert.True(_generation.Value > before);
    }

    [Fact]
    public async Task Every_partner_table_is_covered_by_the_interceptor()
    {
        var partnerSets = typeof(AppDbContext).GetProperties()
            .Where(p => p.PropertyType.IsGenericType && p.PropertyType.GetGenericTypeDefinition() == typeof(DbSet<>))
            .Select(p => p.PropertyType.GetGenericArguments()[0])
            .Where(t => t.Name.StartsWith("Partner", StringComparison.Ordinal))
            .ToList();
        Assert.Contains(typeof(PartnerShare), partnerSets);

        // run every branch
        Write(db => db.PartnerUnits.Find(MemberUnit)!.MayCreateInvestigations = true);
        var partner = Partner("p1");
        _commands.Commands.Clear();
        await Service().GetAllowedTypesAsync(partner);
        using var model = _ctx.NewContext();
        var read = model.Model.GetEntityTypes()
            .Where(e => !e.IsOwned() && e.GetTableName() is { } table
                && _commands.Commands.Any(sql => sql.Contains($"\"{table}\"", StringComparison.Ordinal)))
            .Select(e => e.ClrType)
            .ToList();
        Assert.Contains(typeof(PartnerShare), read);
        Assert.Contains(typeof(Investigation), read);
        Assert.Contains(typeof(TaskforcePartnerAgency), read);
        Assert.Contains(typeof(Agent), read);

        Assert.All(partnerSets.Concat(read).Distinct(), t => Assert.True(PartnerReleaseInterceptor.Watches(t), t.Name));
        Assert.True(PartnerReleaseInterceptor.Watches(typeof(InvestigationParticipant)));
        Assert.True(PartnerReleaseInterceptor.Watches(typeof(TaskforceAgent)));
        Assert.True(PartnerReleaseInterceptor.Watches(typeof(Taskforce)));
    }

    /// <summary>Saves an unrelated row from inside SavedChanges, the way the audit interceptor writes its second batch.</summary>
    private sealed class NestedSave : SaveChangesInterceptor
    {
        private bool _inside;

        public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
        {
            if (!_inside && eventData.Context is { } context)
            {
                _inside = true;
                context.Set<SystemSetting>().Add(new SystemSetting { Key = "nested", Value = "x" });
                context.SaveChanges();
                _inside = false;
            }
            return base.SavedChanges(eventData, result);
        }
    }

    /// <summary>Runs a write once, just before the first command that reads the given table.</summary>
    private sealed class WriteOnCommand(string table, Action write) : DbCommandInterceptor
    {
        public bool Fired { get; private set; }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            if (!Fired && command.CommandText.Contains($"\"{table}\"", StringComparison.Ordinal))
            {
                Fired = true;
                write();
            }
            return ValueTask.FromResult(result);
        }
    }
}
