using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Errors;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services.Errors;
using NOOSE_Website.Tests.Services.Usage;

namespace NOOSE_Website.Tests.Services.Errors;

public sealed class ErrorStoreTests
{
    private const string Category = "Kategorie";
    private const string Template = "Vorlage";

    private static readonly DateTimeOffset Start = new(2026, 12, 15, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 12, 15);

    public ErrorStoreTests() => ErrorRules.TestAssembly = typeof(ErrorStoreTests).Assembly;

    private sealed class FailingFactory : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext() => throw new InvalidOperationException("Datenbank fehlt.");
    }

    [Fact]
    public void One_exception_object_counts_once()
    {
        var collector = new ErrorCollector(new TestClock(Start));
        var first = Record.Exception(() => Thrower.Own(typeof(InvalidOperationException)))!;
        collector.Record(first, null);
        collector.Record(first, null);
        collector.Record(new AggregateException(first), null);
        Assert.Equal(1, Assert.Single(collector.Snapshot()).Count);

        collector.Record(Record.Exception(() => Thrower.Own(typeof(InvalidOperationException)))!, null);
        var delta = Assert.Single(collector.Snapshot());
        Assert.Equal(2, delta.Count);
        Assert.Equal(ErrorNumber.For(first), delta.Sample.Number);
        Assert.Equal(typeof(InvalidOperationException).FullName, delta.Sample.Type);
    }

    [Fact]
    public void Ignored_errors_are_not_collected()
    {
        var collector = new ErrorCollector(new TestClock(Start));
        collector.Record(new OperationCanceledException(), null);
        collector.Record(new AggregateException(new OperationCanceledException(), new TaskCanceledException()), null);
        Assert.Empty(collector.Snapshot());
    }

    [Fact]
    public void Collector_stops_at_200_numbers()
    {
        var collector = new ErrorCollector(new TestClock(Start));
        for (var i = 0; i <= ErrorRules.MaxPending; i++)
        {
            collector.RecordLog(Category, $"{Template} {i}", null);
        }
        Assert.Equal(ErrorRules.MaxPending, collector.Snapshot().Count);

        collector.RecordLog(Category, $"{Template} 0", null);
        var known = ErrorNumber.ForLog(Category, $"{Template} 0");
        Assert.Equal(2, collector.Snapshot().Single(d => d.Sample.Number == known).Count);
    }

    [Fact]
    public async Task Pause_stops_collecting()
    {
        var collector = new ErrorCollector(new TestClock(Start));
        using (ErrorCollector.Pause())
        {
            collector.RecordLog(Category, Template, null);
            await Task.Yield();
            collector.Record(new IOException("weg"), null);
        }
        Assert.Empty(collector.Snapshot());

        collector.RecordLog(Category, Template, null);
        Assert.Single(collector.Snapshot());
    }

    [Fact]
    public void Acknowledge_keeps_what_came_in_after_the_snapshot()
    {
        var collector = new ErrorCollector(new TestClock(Start));
        collector.RecordLog(Category, Template, null);
        var first = Assert.Single(collector.Snapshot());
        collector.RecordLog(Category, Template, null);
        collector.Acknowledge(first);

        Assert.Equal(1, Assert.Single(collector.Snapshot()).Count);
    }

    [Fact]
    public void Long_values_fit_their_columns()
    {
        var collector = new ErrorCollector(new TestClock(Start));
        collector.RecordLog(new string('k', 400), new string('v', 1500), "/" + new string('s', 200));

        var sample = Assert.Single(collector.Snapshot()).Sample;
        Assert.Equal((300, 1000, 120), (sample.Place.Length, sample.Text.Length, sample.Page!.Length));
    }

    [Fact]
    public async Task Flush_adds_up_per_day()
    {
        using var ctx = new SqliteTestContext();
        var clock = new TestClock(Start);
        var collector = new ErrorCollector(clock);

        // unthrown, same number
        collector.Record(new IOException("erste"), "/personen");
        await new ErrorStore(ctx.Factory, collector, "1.0.1").FlushAsync();
        collector.Record(new IOException("erste"), "/personen");
        await new ErrorStore(ctx.Factory, collector, "1.0.2").FlushAsync();
        clock.Now = Start.AddDays(1);
        collector.Record(new IOException("zweite", new FormatException("dritte")), "/personen");
        await new ErrorStore(ctx.Factory, collector, "1.0.3").FlushAsync();
        Assert.Empty(collector.Snapshot());

        await using var db = ctx.NewContext();
        var group = await db.ErrorGroups.SingleAsync();
        Assert.Equal((Start.UtcDateTime, "1.0.1"), (group.FirstSeenUtc, group.FirstBuild));
        Assert.Equal((Start.UtcDateTime.AddDays(1), "1.0.3"), (group.LastSeenUtc, group.LastBuild));
        Assert.Equal("zweite → dritte", group.Text);
        Assert.Contains(typeof(FormatException).FullName!, group.Trace);
        Assert.Equal(ErrorStatus.Open, group.Status);

        var days = await db.ErrorDays.OrderBy(d => d.Day).ToListAsync();
        Assert.Equal([(Today, 2L), (Today.AddDays(1), 1L)], days.Select(d => (d.Day, d.Count)));
    }

    [Fact]
    public async Task Unknown_page_keeps_the_known_one()
    {
        using var ctx = new SqliteTestContext();
        var collector = new ErrorCollector(new TestClock(Start));
        var store = new ErrorStore(ctx.Factory, collector, "1.0.1");
        collector.RecordLog(Category, Template, "/personen");
        collector.RecordLog(Category, Template, null);
        Assert.Equal("/personen", Assert.Single(collector.Snapshot()).Sample.Page);
        await store.FlushAsync();
        collector.RecordLog(Category, Template, null);
        await store.FlushAsync();

        await using var db = ctx.NewContext();
        Assert.Equal("/personen", (await db.ErrorGroups.SingleAsync()).Page);
        Assert.Equal(3, (await db.ErrorDays.SingleAsync()).Count);
    }

    [Fact]
    public async Task Failed_flush_keeps_the_counts()
    {
        using var ctx = new SqliteTestContext();
        var collector = new ErrorCollector(new TestClock(Start));
        collector.RecordLog(Category, Template, null);
        var before = collector.Snapshot();

        var broken = new ErrorStore(new FailingFactory(), collector, "1.0.1");
        await Assert.ThrowsAsync<InvalidOperationException>(() => broken.FlushAsync());
        Assert.Equal(before, collector.Snapshot());

        var store = new ErrorStore(ctx.Factory, collector, "1.0.1");
        await store.FlushAsync();
        await store.FlushAsync();

        await using var db = ctx.NewContext();
        Assert.Equal(1, (await db.ErrorDays.SingleAsync()).Count);
    }

    [Theory]
    [InlineData(ErrorStatus.Done, "1.0.10", "1.0.10", ErrorStatus.Done, false)]
    [InlineData(ErrorStatus.Done, "1.0.10", "1.0.11", ErrorStatus.Open, true)]
    // numbers, not text
    [InlineData(ErrorStatus.Done, "1.0.9", "1.0.10", ErrorStatus.Open, true)]
    [InlineData(ErrorStatus.Done, "1.0.10", "1.0.9", ErrorStatus.Done, false)]
    [InlineData(ErrorStatus.Done, "1.0.10", "?", ErrorStatus.Done, false)]
    [InlineData(ErrorStatus.Ignored, "1.0.10", "1.0.11", ErrorStatus.Ignored, false)]
    public async Task Only_a_newer_build_reopens(
        ErrorStatus status, string resolvedBuild, string newBuild, ErrorStatus expected, bool returned)
    {
        using var ctx = new SqliteTestContext();
        var number = ErrorNumber.ForLog(Category, Template);
        await using (var db = ctx.NewContext())
        {
            db.ErrorGroups.Add(new ErrorGroup
            {
                Number = number, Status = status, ResolvedBuild = resolvedBuild,
                FirstSeenUtc = Start.UtcDateTime, LastSeenUtc = Start.UtcDateTime,
            });
            await db.SaveChangesAsync();
        }

        var collector = new ErrorCollector(new TestClock(Start));
        collector.RecordLog(Category, Template, null);
        await new ErrorStore(ctx.Factory, collector, newBuild).FlushAsync();

        await using var after = ctx.NewContext();
        var group = await after.ErrorGroups.SingleAsync();
        Assert.Equal((expected, returned), (group.Status, group.Returned));
        Assert.Equal(newBuild, group.LastBuild);
    }

    [Fact]
    public async Task Purge_drops_what_stopped_90_days_ago()
    {
        using var ctx = new SqliteTestContext();
        var now = Start.UtcDateTime;
        await using (var db = ctx.NewContext())
        {
            db.ErrorGroups.AddRange(
                new ErrorGroup { Number = "F-ALT22", LastSeenUtc = now.AddDays(-91) },
                new ErrorGroup { Number = "F-NEU22", LastSeenUtc = now });
            db.ErrorDays.AddRange(
                new ErrorDay { Number = "F-ALT22", Day = Today.AddDays(-91), Count = 1 },
                new ErrorDay { Number = "F-NEU22", Day = Today.AddDays(-91), Count = 1 },
                new ErrorDay { Number = "F-NEU22", Day = Today, Count = 1 });
            await db.SaveChangesAsync();
        }

        var store = new ErrorStore(ctx.Factory, new ErrorCollector(), "1.0.1");
        Assert.Equal(3, await store.PurgeAsync(now));

        await using var after = ctx.NewContext();
        Assert.Equal("F-NEU22", (await after.ErrorGroups.SingleAsync()).Number);
        var day = await after.ErrorDays.SingleAsync();
        Assert.Equal(("F-NEU22", Today), (day.Number, day.Day));
    }
}
