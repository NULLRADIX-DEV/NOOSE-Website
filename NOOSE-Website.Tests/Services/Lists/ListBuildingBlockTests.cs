using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Services.Lists;
using NOOSE_Website.Tests.Infrastructure;

namespace NOOSE_Website.Tests.Services.Lists;

public sealed class ListBuildingBlockTests
{
    [Fact]
    public void Pattern_escapes_wildcards()
    {
        Assert.Equal("%50\\%\\_a\\\\b%", ListSearch.Pattern("50%_a\\b"));
        Assert.Null(ListSearch.Pattern("  "));
        Assert.Null(ListSearch.Pattern(null));
    }

    [Fact]
    public async Task Like_with_pattern_matches_literally()
    {
        using var ctx = new SqliteTestContext();
        await using (var seed = ctx.NewContext())
        {
            seed.People.Add(Seed.Person(name: "A%B"));
            seed.People.Add(Seed.Person(name: "AxB"));
            await seed.SaveChangesAsync();
        }

        await using var db = ctx.NewContext();
        var pattern = ListSearch.Pattern("A%B");
        var names = await db.People.Where(p => EF.Functions.Like(p.Name, pattern!, "\\"))
            .Select(p => p.Name).ToListAsync();

        Assert.Equal(["A%B"], names);
    }

    private sealed record Row(string Id, int Group);

    private static ListSortMap<Row> Map() => new ListSortMap<Row>().Add("group", r => r.Group);

    private static readonly Row[] Rows =
        [new("c", 1), new("a", 1), new("b", 1), new("z", 0)];

    [Fact]
    public void Unknown_sort_key_throws()
    {
        Assert.Throws<ArgumentException>(() =>
            Map().Apply(Rows.AsQueryable(), [new ListSort("nope", false)], r => r.Id));
    }

    [Fact]
    public void Sorts_apply_in_order_then_tie_break()
    {
        var ids = Map().Apply(Rows.AsQueryable(), [new ListSort("group", true)], r => r.Id)
            .Select(r => r.Id).ToList();

        Assert.Equal(["a", "b", "c", "z"], ids);
        Assert.True(Map().Knows("group"));
        Assert.False(Map().Knows("nope"));
    }

    [Fact]
    public async Task Page_and_total_come_from_same_query()
    {
        using var ctx = new SqliteTestContext();
        await using (var seed = ctx.NewContext())
        {
            for (var i = 0; i < 7; i++) seed.People.Add(Seed.Person(name: $"P{i}"));
            await seed.SaveChangesAsync();
        }

        await using var db = ctx.NewContext();
        var page = await db.People.OrderBy(p => p.Name)
            .ToPageAsync(new ListRequest(2, 3, [], null), CancellationToken.None);

        Assert.Single(page.Items);
        Assert.Equal(7, page.Total);
    }

    [Fact]
    public void Newest_first_key_orders_equal_values_before_the_tie_break()
    {
        var day = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var rows = new[] { new Dated("a", 1, day), new Dated("b", 1, day.AddDays(1)), new Dated("c", 1, day.AddDays(2)) };
        var map = new ListSortMap<Dated>().Add("group", r => r.Group);

        var sorted = map.Apply(rows.AsQueryable(), [new ListSort("group", false)], r => r.Id, r => r.At).Select(r => r.Id);
        var unsorted = map.Apply(rows.AsQueryable(), [], r => r.Id, r => r.At).Select(r => r.Id);

        Assert.Equal(["c", "b", "a"], sorted);
        Assert.Equal(["c", "b", "a"], unsorted);
    }

    private sealed record Dated(string Id, int Group, DateTime At);
}
