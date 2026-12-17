using System.Globalization;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Lists;
using NOOSE_Website.Tests.Infrastructure;

namespace NOOSE_Website.Tests.Services.Lists;

public sealed class ComputedColumnsParityTests
{
    private static readonly DateTime Now = new(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task Splice_feeds_the_argument_into_the_shape()
    {
        using var ctx = new SqliteTestContext();
        await using var db = ctx.Factory.CreateDbContext();
        db.People.Add(Seed.Person(configure: x => x.Name = "abc"));
        await db.SaveChangesAsync();

        var shape = ComputedColumns.Splice<Person, int, string>((p, n) => p.Name + n, p => p.Name.Length);
        var rows = await db.People.Select(shape).ToListAsync();

        Assert.Equal(["abc3"], rows);
    }

    [Fact]
    public async Task Splice_rebinds_nested_lambdas_and_a_twice_used_argument()
    {
        using var ctx = new SqliteTestContext();
        await using var db = ctx.Factory.CreateDbContext();
        db.People.AddRange(Seed.Person("p1", configure: x => x.Name = "same"), Seed.Person("p2", configure: x => x.Name = "same"),
            Seed.Person("p3", configure: x => x.Name = "other"));
        await db.SaveChangesAsync();

        var shape = ComputedColumns.Splice<Person, int, int>((p, n) => n + n, p => db.People.Count(q => q.Name == p.Name));
        var rows = await db.People.OrderBy(p => p.Id).Select(shape).ToListAsync();

        Assert.Equal([4, 4, 2], rows);
    }

    [Fact]
    public async Task Recency_level_matches_assessment_for_every_case()
    {
        const int warn = 14, stale = 30;
        var ages = new[] { 0, warn - 1, warn, stale - 1, stale, stale + 5 };
        using var ctx = new SqliteTestContext();
        var seeded = new List<(string Id, int Age, bool Exempt, bool Archived)>();
        await using (var db = ctx.Factory.CreateDbContext())
        {
            foreach (var age in ages)
            foreach (var exempt in new[] { false, true })
            foreach (var archived in new[] { false, true })
            {
                var p = Seed.Person(configure: x =>
                {
                    x.ModifiedAt = Now.AddDays(-age);
                    x.AgingDisabled = exempt;
                    x.IsArchived = archived;
                });
                seeded.Add((p.Id, age, exempt, archived));
                db.People.Add(p);
            }

            await db.SaveChangesAsync();
        }

        foreach (var typeExempt in new[] { false, true })
        {
            var cutoffs = RecencyCutoffs.From(new RecencySettings(warn, stale, false), typeExempt, Now);
            var level = ComputedColumns.RecencyLevelOf<Person>(
                cutoffs, p => p.ModifiedAt ?? p.CreatedAt, p => p.AgingDisabled, p => p.IsArchived);
            await using var db = ctx.Factory.CreateDbContext();
            var rows = await db.People.IgnoreQueryFilters().Select(Project(level)).ToListAsync();

            Assert.Equal(seeded.Count, rows.Count);
            foreach (var (id, age, exempt, archived) in seeded)
            {
                var expected = RecencyAssessment.For(typeExempt, exempt, archived, warn, stale, Now.AddDays(-age), Now);
                Assert.Equal(expected, rows.Single(r => r.Id == id).Level);
            }
        }
    }

    [Fact]
    public async Task Life_status_rank_orders_like_display_names()
    {
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("de-DE");
        try
        {
            using var ctx = new SqliteTestContext();
            var seeded = new List<(string Id, LifeStatus Status, DateTime? Until)>();
            await using (var db = ctx.Factory.CreateDbContext())
            {
                foreach (var status in Enum.GetValues<LifeStatus>())
                foreach (var until in new DateTime?[] { null, Now.AddHours(-1), Now.AddHours(1) })
                {
                    var p = Seed.Person(configure: x => { x.LifeStatus = status; x.DeadUntil = until; });
                    seeded.Add((p.Id, status, until));
                    db.People.Add(p);
                }

                await db.SaveChangesAsync();
            }

            var rank = ComputedColumns.LifeStatusRank<Person>(p => p.LifeStatus, p => p.DeadUntil, Now);
            await using var read = ctx.Factory.CreateDbContext();
            var rows = (await read.People.IgnoreQueryFilters().Select(Project(rank)).ToListAsync())
                .ToDictionary(r => r.Id, r => r.Level);

            var expected = seeded
                .OrderBy(s => LifeStatusDisplay.Name(LifeStatusLogic.Effective(s.Status, s.Until, Now)),
                    StringComparer.CurrentCulture)
                .Select(s => LifeStatusDisplay.Name(LifeStatusLogic.Effective(s.Status, s.Until, Now)))
                .ToList();
            var bySql = seeded
                .OrderBy(s => rows[s.Id])
                .Select(s => LifeStatusDisplay.Name(LifeStatusLogic.Effective(s.Status, s.Until, Now)))
                .ToList();

            Assert.Equal(expected, bySql);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    private static Expression<Func<Person, Row<TValue>>> Project<TValue>(Expression<Func<Person, TValue>> value)
    {
        var p = Expression.Parameter(typeof(Person), "p");
        var body = Expression.New(
            typeof(Row<TValue>).GetConstructors()[0],
            Expression.Property(p, nameof(Person.Id)),
            ReplacingExpressionVisitor.Replace(value.Parameters[0], p, value.Body));
        return Expression.Lambda<Func<Person, Row<TValue>>>(body, p);
    }

    private sealed record Row<TValue>(string Id, TValue Level);
}
