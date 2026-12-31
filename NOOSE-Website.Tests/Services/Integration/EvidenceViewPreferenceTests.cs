using Microsoft.Extensions.Caching.Memory;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Models.Navigation;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Room or list of the evidence store is kept per agent.</summary>
public sealed class EvidenceViewPreferenceTests
{
    private static NavPreferencesService Service(SqliteTestContext ctx)
        => new(ctx.Factory, new MemoryCache(new MemoryCacheOptions()));

    [Fact]
    public async Task The_choice_survives_and_starts_with_the_room()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.Users.AddRange(Seed.Agent("a1"), Seed.Agent("a2"));
            db.SaveChanges();
        }
        Assert.Null((await Service(ctx).GetAsync("a1")).EvidenceView);

        await Service(ctx).SetEvidenceViewAsync("a1", asList: true);

        Assert.Equal(NavPreferences.EvidenceListView, (await Service(ctx).GetAsync("a1")).EvidenceView);
        Assert.Null((await Service(ctx).GetAsync("a2")).EvidenceView);

        await Service(ctx).SetEvidenceViewAsync("a1", asList: false);
        Assert.Null((await Service(ctx).GetAsync("a1")).EvidenceView);
    }

    [Fact]
    public async Task In_the_demo_the_choice_stays_with_the_connection()
    {
        using var ctx = new SqliteTestContext();
        var visitor = Service(ctx);

        await visitor.SetEvidenceViewAsync(DemoIdentity.AgentId, asList: true);

        Assert.Equal(NavPreferences.EvidenceListView, (await visitor.GetAsync(DemoIdentity.AgentId)).EvidenceView);
        Assert.Null((await Service(ctx).GetAsync(DemoIdentity.AgentId)).EvidenceView);
    }
}
