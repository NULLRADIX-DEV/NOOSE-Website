using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;
using NOOSE_Website.Tests.Infrastructure;
using NSubstitute;

namespace NOOSE_Website.Tests.Services;

/// <summary>The nightly threat sweep keeps its result and no longer collects every entity in one change tracker.</summary>
public sealed class ThreatScoreSweepTests
{
    /// <summary>Factory that records the most entities any context tracked when it saved.</summary>
    private sealed class TrackingFactory(SqliteTestContext ctx) : IDbContextFactory<AppDbContext>
    {
        public int MaxTrackedOnSave { get; private set; }

        public AppDbContext CreateDbContext()
        {
            var db = ctx.NewContext();
            db.SavingChanges += (sender, _) =>
            {
                var tracked = ((DbContext)sender!).ChangeTracker.Entries().Count();
                lock (this)
                {
                    MaxTrackedOnSave = Math.Max(MaxTrackedOnSave, tracked);
                }
            };
            return db;
        }
    }

    private static IThreatScoreConfigService Config()
    {
        var c = Substitute.For<IThreatScoreConfigService>();
        c.GetAsync(Arg.Any<CancellationToken>()).Returns(ThreatScoreConfiguration.Default());
        return c;
    }

    private static void SeedMany(SqliteTestContext ctx)
    {
        using var db = ctx.NewContext();
        var classes = new[] { Classification.Unknown, Classification.SuspicionCase, Classification.SecuredStateThreatening };
        for (var i = 0; i < 12; i++)
        {
            var cls = classes[i % classes.Length];
            db.Factions.Add(Seed.Faction(id: $"f{i}", name: $"F{i}", configure: f => f.Classification = cls));
            db.People.Add(Seed.Person(id: $"p{i}", name: $"P{i}", configure: p => p.Classification = cls));
        }
        db.SaveChanges();
    }

    [Fact]
    public async Task Threat_sweep_clears_the_change_tracker()
    {
        using var ctx = new SqliteTestContext();
        SeedMany(ctx);
        var factory = new TrackingFactory(ctx);
        var svc = new ThreatScoreService(factory, Config(), Substitute.For<INotificationService>());

        var factions = await svc.NewCalculateAllAsync().WaitAsync(TimeSpan.FromSeconds(60));
        var people = await svc.NewCalculateAllPeopleScoresAsync().WaitAsync(TimeSpan.FromSeconds(60));

        Assert.Equal(12, factions);
        Assert.Equal(12, people);
        Assert.True(factory.MaxTrackedOnSave <= 1, $"tracked {factory.MaxTrackedOnSave} entities at a save");
    }

    [Fact]
    public async Task Threat_sweep_result_equals_before()
    {
        using var swept = new SqliteTestContext();
        using var single = new SqliteTestContext();
        SeedMany(swept);
        SeedMany(single);
        var sweepSvc = new ThreatScoreService(swept.Factory, Config(), Substitute.For<INotificationService>());
        var singleSvc = new ThreatScoreService(single.Factory, Config(), Substitute.For<INotificationService>());

        await sweepSvc.NewCalculateAllAsync().WaitAsync(TimeSpan.FromSeconds(60));
        await sweepSvc.NewCalculateAllPeopleScoresAsync().WaitAsync(TimeSpan.FromSeconds(60));
        for (var i = 0; i < 12; i++)
        {
            await singleSvc.NewCalculateAsync($"f{i}").WaitAsync(TimeSpan.FromSeconds(30));
            await singleSvc.NewCalculatePersonScoreAsync($"p{i}").WaitAsync(TimeSpan.FromSeconds(30));
        }

        using var a = swept.NewContext();
        using var b = single.NewContext();
        Assert.Equal(
            b.Factions.OrderBy(f => f.Id).Select(f => new { f.Id, f.ThreatScore, f.ThreatConfidence }).ToList(),
            a.Factions.OrderBy(f => f.Id).Select(f => new { f.Id, f.ThreatScore, f.ThreatConfidence }).ToList());
        Assert.Equal(
            b.People.OrderBy(p => p.Id).Select(p => new { p.Id, p.ThreatScore, p.ThreatConfidence }).ToList(),
            a.People.OrderBy(p => p.Id).Select(p => new { p.Id, p.ThreatScore, p.ThreatConfidence }).ToList());
        Assert.Equal(b.ThreatScoreHistory.Count(), a.ThreatScoreHistory.Count());
        Assert.Contains(a.Factions, f => f.ThreatScore > 0);
    }
}
