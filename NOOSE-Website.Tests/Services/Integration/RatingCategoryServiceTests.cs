using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Recruiting;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Storing, archiving and guarding the rating categories of oral applications.</summary>
public sealed class RatingCategoryServiceTests
{
    private static RatingCategoryService Build(SqliteTestContext ctx)
        => new(ctx.Factory, new MemoryCache(new MemoryCacheOptions()));

    private static ClaimsPrincipal Hrb() => ClaimsPrincipalBuilder.Agent("hrb-1").WithRank(Rank.Trainee).AsHrb().Build();

    [Fact]
    public async Task Get_without_row_returns_defaults()
    {
        using var ctx = new SqliteTestContext();

        var categories = await Build(ctx).GetAsync();

        Assert.Equal(RatingRules.Defaults.Select(c => c.Id), categories.Select(c => c.Id));
    }

    [Fact]
    public async Task Save_roundtrips_and_keeps_ids_of_archived()
    {
        using var ctx = new SqliteTestContext();
        var svc = Build(ctx);
        var list = RatingRules.Defaults
            .Select(c => c.Id == "fachwissen" ? c with { Archived = true } : c)
            .Append(new RatingCategory("", " Teamfähigkeit ", 5, false))
            .ToList();

        await svc.SaveAsync(list, Hrb());
        var stored = await Build(ctx).GetAsync();

        Assert.Equal(6, stored.Count);
        Assert.True(stored.Single(c => c.Id == "fachwissen").Archived);
        var added = stored.Single(c => c.Name == "Teamfähigkeit");
        Assert.False(string.IsNullOrWhiteSpace(added.Id));
        Assert.Equal(1, await ctx.NewContext().AuditLogs.CountAsync(a => a.EntityType == RatingCategoryService.AuditType));
    }

    [Fact]
    public async Task Save_refuses_dropping_an_existing_id()
    {
        using var ctx = new SqliteTestContext();
        var svc = Build(ctx);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => svc.SaveAsync(RatingRules.Defaults.Where(c => c.Id != "motivation").ToList(), Hrb()));
    }

    [Theory]
    [InlineData("  ")]
    [InlineData("auftreten")]
    public async Task Save_refuses_empty_or_duplicate_names(string name)
    {
        using var ctx = new SqliteTestContext();
        var list = RatingRules.Defaults.Append(new RatingCategory("", name, 5, false)).ToList();

        await Assert.ThrowsAsync<InvalidOperationException>(() => Build(ctx).SaveAsync(list, Hrb()));
    }

    [Fact]
    public async Task Save_refuses_too_long_name()
    {
        using var ctx = new SqliteTestContext();
        var list = RatingRules.Defaults.Append(new RatingCategory("", new string('x', 61), 5, false)).ToList();

        await Assert.ThrowsAsync<InvalidOperationException>(() => Build(ctx).SaveAsync(list, Hrb()));
    }

    [Fact]
    public async Task Save_refuses_all_archived()
    {
        using var ctx = new SqliteTestContext();
        var list = RatingRules.Defaults.Select(c => c with { Archived = true }).ToList();

        await Assert.ThrowsAsync<InvalidOperationException>(() => Build(ctx).SaveAsync(list, Hrb()));
    }

    [Fact]
    public async Task Save_requires_recruiting_decision()
    {
        using var ctx = new SqliteTestContext();
        var svc = Build(ctx);
        var plain = ClaimsPrincipalBuilder.Agent("a-1").WithRank(Rank.SpecialAgent).Build();
        var reader = ClaimsPrincipalBuilder.Agent("r-1").WithRank(Rank.Director).AsTeamLead().Build();
        var chief = ClaimsPrincipalBuilder.Agent("sc-1").WithRank(Rank.SectionChief).Build();

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.SaveAsync(RatingRules.Defaults, plain));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.SaveAsync(RatingRules.Defaults, reader));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.SaveAsync(RatingRules.Defaults, chief));
    }
}
