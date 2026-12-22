using Microsoft.AspNetCore.Components;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data.Entities.Usage;
using NOOSE_Website.Infrastructure.Usage;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Navigation;
using NOOSE_Website.Models.Statistics;
using NOOSE_Website.Services.Statistics;
using NOOSE_Website.Services.Usage;

namespace NOOSE_Website.Tests.Services.Usage;

public sealed class LoadTimeTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 15, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 12, 15);

    [Route("/personen")]
    private sealed class ListPage : ComponentBase;

    [Route("/personen/neu")]
    [Route("/personen/{Id:guid}")]
    [Route("/personen/{Id:guid}/bearbeiten")]
    private sealed class DetailPage : ComponentBase;

    private sealed class NoRoute : ComponentBase;

    private static LoadTimeSample Sample(int readyMs, string key = "/personen/{Id}", string build = "1.0.10",
        int queries = 4, int dbMs = 20, int? firstMs = 100)
        => new(LoadTimeKind.Page, key, build, readyMs, firstMs, queries, dbMs);

    [Theory]
    [InlineData(0, 0)]
    [InlineData(49, 0)]
    [InlineData(50, 1)]
    [InlineData(999, 11)]
    [InlineData(1000, 12)]
    [InlineData(19999, 24)]
    public void Band_of_a_time_is_its_lower_bound(int ms, int band)
    {
        Assert.Equal(band, LoadTimeRules.BandOf(ms));
        Assert.True(LoadTimeRules.Bands[band] <= ms && ms < LoadTimeRules.UpperOf(band));
    }

    [Fact]
    public void Percentile_interpolates_inside_the_band()
    {
        // band 1000-1250
        var counts = new Dictionary<int, long> { [12] = 10 };
        Assert.Equal(1125, LoadTimeRules.Percentile(counts, 0.5));
        Assert.Equal(1225, LoadTimeRules.Percentile(counts, 0.9));
        Assert.Null(LoadTimeRules.Percentile(new Dictionary<int, long>(), 0.5));

        var split = new Dictionary<int, long> { [3] = 9, [20] = 1 };
        Assert.True(LoadTimeRules.Percentile(split, 0.5) < 150);
        Assert.True(LoadTimeRules.Percentile(split, 0.95) >= 5000);
    }

    [Theory]
    [InlineData("historie", true)]
    [InlineData("chat-2", true)]
    [InlineData("Historie", false)]
    [InlineData("a/b", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Only_plain_slugs_count(string? slug, bool ok) => Assert.Equal(ok, LoadTimeRules.IsSlug(slug));

    [Fact]
    public void A_counted_account_is_signed_in_and_did_not_opt_out()
    {
        System.Security.Claims.ClaimsPrincipal agent = ClaimsPrincipalBuilder.Agent("a1").WithRank(Rank.SpecialAgent);
        Assert.True(LoadTimeRules.IsCounted(agent, new NavPreferences()));
        Assert.False(LoadTimeRules.IsCounted(agent, new NavPreferences { UsageStatsOptOut = true }));
        Assert.False(LoadTimeRules.IsCounted(null, new NavPreferences()));
    }

    [Theory]
    [InlineData("personen/7f3c1a52-0000-4000-8000-000000000001", "/personen/{Id}")]
    [InlineData("personen/7f3c1a52-0000-4000-8000-000000000001/bearbeiten?tab=x", "/personen/{Id}/bearbeiten")]
    [InlineData("personen/neu", "/personen/neu")]
    [InlineData("Personen/NEU", "/personen/neu")]
    public void Template_names_the_route_never_the_id(string path, string expected)
        => Assert.Equal(expected, LoadTimeKeys.Template(typeof(DetailPage), path));

    [Fact]
    public void Template_of_a_page_without_route_is_null()
    {
        Assert.Null(LoadTimeKeys.Template(typeof(NoRoute), "x"));
        Assert.Null(LoadTimeKeys.Template(null, "x"));
        Assert.Equal("/personen", LoadTimeKeys.Template(typeof(ListPage), "personen?q=abc"));
        Assert.Equal("/personen/{Id} · historie", LoadTimeKeys.Section("/personen/{Id}", "historie"));
    }

    [Fact]
    public void Collector_sums_per_band_and_drops_implausible_samples()
    {
        var collector = new LoadTimeCollector(new TestClock(Start));
        collector.Add(Sample(1100));
        collector.Add(Sample(1200, firstMs: 5000));
        collector.Add(Sample(-1));
        collector.Add(Sample(LoadTimeRules.MaxMs + 1));
        collector.Add(Sample(100, key: ""));
        collector.Add(Sample(100, key: new string('x', LoadTimeRules.MaxKeyLength + 1)));

        var delta = Assert.Single(collector.Snapshot());
        Assert.Equal((Today, 12, 2L, 2300L), (delta.Day, delta.Band, delta.Count, delta.ReadyMs));
        // capped at ready
        Assert.Equal(100 + 1200, delta.FirstMs);
        Assert.Equal((8L, 40L), (delta.Queries, delta.DbMs));

        collector.Acknowledge(delta);
        Assert.Empty(collector.Snapshot());
    }

    [Fact]
    public void Acknowledge_keeps_what_came_in_after_the_snapshot()
    {
        var collector = new LoadTimeCollector(new TestClock(Start));
        collector.Add(Sample(1100));
        var first = Assert.Single(collector.Snapshot());
        collector.Add(Sample(1100));
        collector.Acknowledge(first);

        var rest = Assert.Single(collector.Snapshot());
        Assert.Equal(1, rest.Count);
    }

    [Fact]
    public async Task Store_adds_up_flushes_and_purges_old_rows()
    {
        using var ctx = new SqliteTestContext();
        var collector = new LoadTimeCollector(new TestClock(Start));
        var store = new LoadTimeStore(ctx.Factory, collector);
        collector.Add(Sample(1100));
        await store.FlushAsync();
        collector.Add(Sample(1150));
        await store.FlushAsync();
        await store.FlushAsync();

        await using (var db = ctx.NewContext())
        {
            var row = await db.LoadTimeDays.SingleAsync();
            Assert.Equal((2L, 2250L, 8L), (row.Count, row.ReadyMsSum, row.QueriesSum));
            db.LoadTimeDays.Add(new LoadTimeDay
            {
                Day = Today.AddDays(-LoadTimeRules.RetentionDays), Kind = LoadTimeKind.Page, Key = "/alt", Build = "1",
                Band = 0, Count = 1,
            });
            await db.SaveChangesAsync();
        }

        Assert.Equal(1, await store.PurgeAsync(Start.UtcDateTime));
        await using var after = ctx.NewContext();
        Assert.Equal("/personen/{Id}", (await after.LoadTimeDays.SingleAsync()).Key);
    }

    [Fact]
    public void Meter_counts_commands_since_a_mark_once()
    {
        var meter = new LoadTimeMeter();
        meter.Add(TimeSpan.FromMilliseconds(5));
        meter.Mark(1);
        meter.Add(TimeSpan.FromMilliseconds(10));
        meter.Add(TimeSpan.FromMilliseconds(20));

        Assert.Equal((2, 30), meter.Since(1));
        Assert.Null(meter.Since(1));
        Assert.Null(meter.Since(99));
    }

    [Fact]
    public void Meter_forgets_old_marks()
    {
        var meter = new LoadTimeMeter();
        for (var i = 0; i < 40; i++)
        {
            meter.Mark(i);
        }
        Assert.Null(meter.Since(0));
        Assert.NotNull(meter.Since(39));
    }

    [Fact]
    public async Task Only_an_admin_may_read_the_timings()
    {
        using var ctx = new SqliteTestContext();
        var service = new LoadTimeStatisticsService(ctx.Factory);
        var scope = new StatisticsScope(default, StatisticsRange.Days30);

        await service.GetAsync(ClaimsPrincipalBuilder.Agent("ad").WithRank(Rank.Trainee).AsAdmin(), scope, null, null);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.GetAsync(ClaimsPrincipalBuilder.Agent("d").WithRank(Rank.Director), scope, null, null));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.GetAsync(ClaimsPrincipalBuilder.Agent("s").WithRank(Rank.Trainee).AsTeamLead(), scope, null, null));
    }

    [Fact]
    public void Summary_compares_two_builds_per_page()
    {
        LoadTimeCell Cell(string build, int band, long count, string key = "/personen/{Id}")
            => new(LoadTimeKind.Page, key, build, band, Today, count, count * LoadTimeRules.Bands[band], 0, count * 10, 0);

        var cells = new List<LoadTimeCell>
        {
            Cell("1.0.10", 14, 10),
            Cell("1.0.20", 9, 10),
            Cell("1.0.20", 9, 4, "/fraktionen/{Id}"),
        };

        var all = LoadTimeStatisticsService.Summarize(Today, Today, Today, cells, null, null);
        Assert.Equal(["1.0.20", "1.0.10"], all.Builds.Select(b => b.Build));
        Assert.Equal(20, all.Rows.Single(r => r.Key == "/personen/{Id}").Figures.Count);

        var compared = LoadTimeStatisticsService.Summarize(Today, Today, Today, cells, "1.0.20", "1.0.10");
        var person = compared.Rows.Single(r => r.Key == "/personen/{Id}");
        Assert.True(person.Figures.MedianMs < person.Compare!.MedianMs);
        Assert.Equal(10.0, person.Figures.AvgQueries);
        // absent before
        Assert.Equal(0, compared.Rows.Single(r => r.Key == "/fraktionen/{Id}").Compare!.Count);
        Assert.Equal(14, compared.Totals[LoadTimeKind.Page].Figures.Count);
    }
}
