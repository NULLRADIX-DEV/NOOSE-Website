using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Models.Abstractions;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;
using NOOSE_Website.Tests.Infrastructure;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>The read gate of the nine record types and its SQL translation.</summary>
public class RecordVisibilityTests
{
    private static ClearanceScope Plain() => ClearanceScope.From(ClaimsPrincipalBuilder.Agent("me").WithRank(Rank.SpecialAgent));
    private static ClearanceScope Tru() => ClearanceScope.From(ClaimsPrincipalBuilder.Agent("me").WithRank(Rank.SpecialAgent).AsTru());
    private static ClearanceScope Hrb() => ClearanceScope.From(ClaimsPrincipalBuilder.Agent("me").WithRank(Rank.SpecialAgent).AsHrb());
    private static ClearanceScope Board() => ClearanceScope.From(ClaimsPrincipalBuilder.Agent("lead").WithRank(Rank.AssistantDirector));

    private static readonly DocumentClassification[] AllLevels = Enum.GetValues<DocumentClassification>();

    // ---- in-memory twin agrees with the query ----

    [Fact]
    public async Task CanSee_agrees_with_OnlyVisible_for_every_level()
    {
        using var ctx = new SqliteTestContext();
        await using (var db = ctx.NewContext())
        {
            foreach (var level in AllLevels)
            {
                db.People.Add(Seed.Person($"p{(int)level}", configure: p => p.SecrecyLevel = level));
            }
            await db.SaveChangesAsync();
        }

        foreach (var scope in new[] { Plain(), Tru(), Hrb(), Board(), default(ClearanceScope) })
        {
            await using var db = ctx.NewContext();
            var fromQuery = await db.People.OnlyVisible(db, scope).Select(p => p.Id).OrderBy(x => x).ToListAsync();
            var fromMemory = (await db.People.Select(p => new { p.Id, p.SecrecyLevel }).ToListAsync())
                .Where(p => scope.CanSee(p.SecrecyLevel))
                .Select(p => p.Id).OrderBy(x => x).ToList();

            Assert.Equal(fromMemory, fromQuery);
        }
    }

    // ---- the gate itself ----

    [Fact]
    public async Task Plain_agent_sees_open_and_fap_only()
    {
        using var ctx = new SqliteTestContext();
        await using (var db = ctx.NewContext())
        {
            db.People.Add(Seed.Person("open"));
            db.People.Add(Seed.Person("fap", configure: p => p.SecrecyLevel = DocumentClassification.Fap));
            db.People.Add(Seed.Person("lead", configure: p => p.SecrecyLevel = DocumentClassification.Leadership));
            db.People.Add(Seed.Person("tru", configure: p => p.SecrecyLevel = DocumentClassification.Tru));
            await db.SaveChangesAsync();
        }

        await using var read = ctx.NewContext();
        var ids = await read.People.OnlyVisible(read, Plain()).Select(p => p.Id).OrderBy(x => x).ToArrayAsync();

        Assert.Equal(new[] { "fap", "open" }, ids);
    }

    [Fact]
    public async Task Tru_agent_gains_the_tru_tier_but_not_leadership_or_hrb()
    {
        using var ctx = new SqliteTestContext();
        await using (var db = ctx.NewContext())
        {
            db.People.Add(Seed.Person("open"));
            db.People.Add(Seed.Person("lead", configure: p => p.SecrecyLevel = DocumentClassification.Leadership));
            db.People.Add(Seed.Person("tru", configure: p => p.SecrecyLevel = DocumentClassification.Tru));
            db.People.Add(Seed.Person("hrb", configure: p => p.SecrecyLevel = DocumentClassification.Hrb));
            await db.SaveChangesAsync();
        }

        await using var read = ctx.NewContext();
        var ids = await read.People.OnlyVisible(read, Tru()).Select(p => p.Id).OrderBy(x => x).ToArrayAsync();

        Assert.Equal(new[] { "open", "tru" }, ids);
    }

    [Fact]
    public async Task Hrb_agent_gains_the_hrb_tier_only()
    {
        using var ctx = new SqliteTestContext();
        await using (var db = ctx.NewContext())
        {
            db.Factions.Add(Seed.Faction("open"));
            db.Factions.Add(Seed.Faction("tru", configure: f => f.SecrecyLevel = DocumentClassification.Tru));
            db.Factions.Add(Seed.Faction("hrb", configure: f => f.SecrecyLevel = DocumentClassification.Hrb));
            await db.SaveChangesAsync();
        }

        await using var read = ctx.NewContext();
        var ids = await read.Factions.OnlyVisible(read, Hrb()).Select(f => f.Id).OrderBy(x => x).ToArrayAsync();

        Assert.Equal(new[] { "hrb", "open" }, ids);
    }

    [Fact]
    public async Task Board_sees_every_tier()
    {
        using var ctx = new SqliteTestContext();
        await using (var db = ctx.NewContext())
        {
            foreach (var level in AllLevels)
            {
                db.People.Add(Seed.Person($"p{(int)level}", configure: p => p.SecrecyLevel = level));
            }
            await db.SaveChangesAsync();
        }

        await using var read = ctx.NewContext();
        Assert.Equal(AllLevels.Length, await read.People.OnlyVisible(read, Board()).CountAsync());
    }

    [Fact]
    public async Task A_bare_scope_sees_only_open()
    {
        using var ctx = new SqliteTestContext();
        await using (var db = ctx.NewContext())
        {
            db.People.Add(Seed.Person("open"));
            db.People.Add(Seed.Person("fap", configure: p => p.SecrecyLevel = DocumentClassification.Fap));
            await db.SaveChangesAsync();
        }

        await using var read = ctx.NewContext();
        Assert.Equal(new[] { "open" }, await read.People.OnlyVisible(read, new ViewerScope(true, true, "me", null)).Select(p => p.Id).ToArrayAsync());
    }

    [Fact]
    public async Task OnlyUnrestricted_and_OnlyChannelSafe_pick_their_levels()
    {
        using var ctx = new SqliteTestContext();
        await using (var db = ctx.NewContext())
        {
            foreach (var level in AllLevels)
            {
                db.Cases.Add(Seed.Case($"c{(int)level}", configure: c => c.SecrecyLevel = level));
            }
            await db.SaveChangesAsync();
        }

        await using var read = ctx.NewContext();
        Assert.Equal(new[] { "c0" }, await read.Cases.OnlyUnrestricted().Select(c => c.Id).ToArrayAsync());
        Assert.Equal(new[] { "c0", "c4" }, await read.Cases.OnlyChannelSafe().Select(c => c.Id).OrderBy(x => x).ToArrayAsync());
    }

    [Fact]
    public async Task SapMembership_returns_only_the_viewers_listed_ids()
    {
        using var ctx = new SqliteTestContext();
        await using (var db = ctx.NewContext())
        {
            db.SapGrants.Add(new SapGrant { EntityType = "Person", EntityId = "a", AgentId = "me" });
            db.SapGrants.Add(new SapGrant { EntityType = "Person", EntityId = "b", AgentId = "other" });
            db.SapGrants.Add(new SapGrant { EntityType = "Faction", EntityId = "c", AgentId = "me" });
            await db.SaveChangesAsync();
        }

        await using var read = ctx.NewContext();
        var listed = await RecordVisibility.SapMembershipAsync(read, "Person", ["a", "b", "c"], "me");

        Assert.Equal(new[] { "a" }, listed.ToArray());
        Assert.Empty(await RecordVisibility.SapMembershipAsync(read, "Person", ["a"], null));
    }

    // ---- translated, not client-evaluated ----

    [Fact]
    public void The_predicate_reaches_SQL_rather_than_being_evaluated_in_memory()
    {
        using var ctx = new SqliteTestContext();
        using var db = ctx.NewContext();

        var sql = db.People.OnlyVisible(db, Plain()).ToQueryString();

        // column, not memory
        Assert.Contains("Freigabe", sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("SapFreigaben", sql, StringComparison.OrdinalIgnoreCase);
    }

    // ---- every classifiable entity really implements the marker ----

    [Fact]
    public void All_nine_record_types_carry_the_marker_interface()
    {
        var marked = typeof(AppDbContext).Assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(IClassifiableRecord).IsAssignableFrom(t))
            .Select(t => t.Name)
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(new[]
        {
            "Case", "Document", "DrugRoute", "Faction", "LibraryFile", "Operation", "Party", "Person", "PersonGroup",
        }, marked);
    }
}
