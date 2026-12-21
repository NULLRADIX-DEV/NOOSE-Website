using Microsoft.Extensions.Caching.Memory;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Models.Navigation;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Board or table and the board's grouping are kept per agent.</summary>
public sealed class PersonnelViewPreferenceTests
{
    private static NavPreferencesService Service(SqliteTestContext ctx)
        => new(ctx.Factory, new MemoryCache(new MemoryCacheOptions()));

    [Fact]
    public async Task The_choice_survives_and_starts_with_the_board_by_rank()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.Users.Add(Seed.Agent("a1"));
            db.SaveChanges();
        }

        var fresh = await Service(ctx).GetAsync("a1");
        Assert.Null(fresh.PersonnelView);
        Assert.Equal(PersonnelBoardGrouping.Rank, PersonnelBoard.ParseGrouping(fresh.PersonnelGrouping));

        await Service(ctx).SetPersonnelViewAsync("a1", true, PersonnelBoardGrouping.Department);

        var stored = await Service(ctx).GetAsync("a1");
        Assert.Equal(NavPreferences.PersonnelListView, stored.PersonnelView);
        Assert.Equal(PersonnelBoardGrouping.Department, PersonnelBoard.ParseGrouping(stored.PersonnelGrouping));

        await Service(ctx).SetPersonnelViewAsync("a1", false, PersonnelBoardGrouping.Division);
        Assert.Null((await Service(ctx).GetAsync("a1")).PersonnelView);
    }

    [Fact]
    public async Task In_the_demo_the_choice_stays_with_the_connection()
    {
        using var ctx = new SqliteTestContext();
        var visitor = Service(ctx);

        await visitor.SetPersonnelViewAsync(DemoIdentity.AgentId, true, PersonnelBoardGrouping.Division);

        Assert.Equal(NavPreferences.PersonnelListView, (await visitor.GetAsync(DemoIdentity.AgentId)).PersonnelView);
        Assert.Null((await Service(ctx).GetAsync(DemoIdentity.AgentId)).PersonnelView);
    }
}
