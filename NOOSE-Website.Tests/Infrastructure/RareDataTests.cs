using System.Security.Claims;
using Microsoft.Extensions.Caching.Memory;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>The generation-keyed cache for rarely changed lists, and the services that sit on it.</summary>
public sealed class RareDataTests
{
    /// <summary>A cache of its own, so tests never share generations.</summary>
    public static RareData Fresh() => new(new MemoryCache(new MemoryCacheOptions()));

    private static ClaimsPrincipal Leader() => ClaimsPrincipalBuilder.Agent("lead").WithRank(Rank.Director).Build();

    private static CustomFieldDefinitionInput Input(string name, string entityType = "Person", bool active = true, int order = 0)
        => new() { Name = name, EntityType = entityType, FieldType = CustomFieldType.Text, Order = order, IsActive = active };

    // cache itself

    [Fact]
    public async Task Second_read_does_not_load_again()
    {
        var rare = Fresh();
        var loads = 0;
        Task<string> Load(CancellationToken _) { loads++; return Task.FromResult("v"); }

        await rare.GetAsync("a", Load);
        await rare.GetAsync("a", Load);

        Assert.Equal(1, loads);
    }

    [Fact]
    public async Task Retire_makes_the_next_read_load_again()
    {
        var rare = Fresh();
        var loads = 0;
        Task<string> Load(CancellationToken _) { loads++; return Task.FromResult("v" + loads); }

        await rare.GetAsync("a", Load);
        rare.Retire("a");
        var second = await rare.GetAsync("a", Load);

        Assert.Equal(2, loads);
        Assert.Equal("v2", second);
    }

    [Fact]
    public async Task Retiring_one_area_leaves_the_other_alone()
    {
        var rare = Fresh();
        var loads = 0;
        Task<string> Load(CancellationToken _) { loads++; return Task.FromResult("v"); }

        await rare.GetAsync("a", Load);
        await rare.GetAsync("b", Load);
        rare.Retire("a");
        await rare.GetAsync("b", Load);

        Assert.Equal(2, loads);
    }

    [Fact]
    public async Task Concurrent_first_reads_load_once()
    {
        var rare = Fresh();
        var loads = 0;
        async Task<string> Load(CancellationToken _)
        {
            Interlocked.Increment(ref loads);
            await Task.Delay(50);
            return "v";
        }

        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => rare.GetAsync("a", Load)));

        Assert.Equal(1, loads);
        Assert.All(results, r => Assert.Equal("v", r));
    }

    [Fact]
    public async Task Generation_counter_survives_memory_pressure()
    {
        var memory = new MemoryCache(new MemoryCacheOptions());
        var rare = new RareData(memory);
        var loads = 0;
        Task<string> Load(CancellationToken _) { loads++; return Task.FromResult("v" + loads); }

        rare.Retire("a");
        rare.Retire("a");
        await rare.GetAsync("a", Load);

        memory.Compact(1.0);

        Assert.Equal(2, rare.Generation("a"));
        // old entry gone
        var after = await rare.GetAsync("a", Load);
        Assert.Equal("v2", after);
        Assert.Equal(2, rare.Generation("a"));
    }

    [Fact]
    public async Task A_load_that_straddles_a_retire_is_not_served_afterwards()
    {
        var rare = Fresh();
        var gate = new TaskCompletionSource();
        var loads = 0;
        async Task<string> Load(CancellationToken _)
        {
            var n = Interlocked.Increment(ref loads);
            if (n == 1)
            {
                await gate.Task;
            }
            return "v" + n;
        }

        var slow = rare.GetAsync("a", Load);
        rare.Retire("a");
        gate.SetResult();
        await slow;

        var next = await rare.GetAsync("a", Load);

        Assert.Equal("v2", next);
    }

    [Fact]
    public async Task Parts_share_the_area_generation()
    {
        var rare = Fresh();
        var loads = 0;
        Task<string> Load(CancellationToken _) { loads++; return Task.FromResult("v" + loads); }

        await rare.GetAsync("a", "x", Load);
        await rare.GetAsync("a", "y", Load);
        await rare.GetAsync("a", "x", Load);
        await rare.GetAsync("a", "y", Load);
        Assert.Equal(2, loads);

        rare.Retire("a");
        await rare.GetAsync("a", "x", Load);
        await rare.GetAsync("a", "y", Load);

        Assert.Equal(4, loads);
    }

    // tags

    [Fact]
    public async Task Tag_list_reflects_a_rename_at_once()
    {
        using var ctx = new SqliteTestContext();
        var svc = new TagService(ctx.Factory, Fresh());
        var tag = await svc.CreateAsync("Alt", null, Leader());
        Assert.Equal("Alt", Assert.Single(await svc.GetAllAsync()).Name);

        await svc.RefreshAsync(tag.Id, "Neu", null, Leader());

        Assert.Equal("Neu", Assert.Single(await svc.GetAllAsync()).Name);
    }

    [Fact]
    public async Task Tag_list_reflects_create_and_delete_at_once()
    {
        using var ctx = new SqliteTestContext();
        var svc = new TagService(ctx.Factory, Fresh());
        Assert.Empty(await svc.GetAllAsync());

        var tag = await svc.CreateAsync("Eins", null, Leader());
        Assert.Single(await svc.GetAllAsync());

        await svc.DeleteAsync(tag.Id, Leader());
        Assert.Empty(await svc.GetAllAsync());
    }

    [Fact]
    public async Task Tag_list_reflects_assignment_changes_to_usage_not_to_names()
    {
        using var ctx = new SqliteTestContext();
        var svc = new TagService(ctx.Factory, Fresh());
        var tag = await svc.CreateAsync("Hafen", null, Leader());
        Assert.Equal(0, Assert.Single(await svc.GetWithUsageAsync(TestScopes.Leader)).Count);

        await svc.SetAsync("Person", "p1", [tag.Id], Leader());

        // usage read live
        var usage = Assert.Single(await svc.GetWithUsageAsync(TestScopes.Leader));
        Assert.Equal(1, usage.Count);
        Assert.Equal("Hafen", Assert.Single(await svc.GetAllAsync()).Name);

        await svc.SetAsync("Person", "p1", [], Leader());
        Assert.Equal(0, Assert.Single(await svc.GetWithUsageAsync(TestScopes.Leader)).Count);
    }

    [Fact]
    public async Task A_caller_cannot_change_the_cached_list()
    {
        using var ctx = new SqliteTestContext();
        var svc = new TagService(ctx.Factory, Fresh());
        await svc.CreateAsync("Eins", "Primary", Leader());
        await svc.CreateAsync("Zwei", null, Leader());

        var first = await svc.GetAllAsync();
        first[0].Name = "Veraendert";
        first[0].Colour = "Error";
        first.Clear();

        var second = await svc.GetAllAsync();
        Assert.Equal(["Eins", "Zwei"], second.Select(t => t.Name).ToArray());
        Assert.Equal("Primary", second[0].Colour);
    }

    // custom fields

    [Fact]
    public async Task Custom_field_list_reflects_create_refresh_delete_at_once()
    {
        using var ctx = new SqliteTestContext();
        var svc = new CustomFieldDefinitionService(ctx.Factory, Fresh());
        Assert.Empty(await svc.GetAllAsync());

        var created = await svc.CreateAsync(Input("Deckname"), Leader());
        Assert.Equal("Deckname", Assert.Single(await svc.GetAllAsync()).Name);
        Assert.Single(await svc.GetForTypeAsync("Person", onlyActive: true));

        await svc.RefreshAsync(created.Id, Input("Alias"), Leader());
        Assert.Equal("Alias", Assert.Single(await svc.GetAllAsync()).Name);
        Assert.Equal("Alias", Assert.Single(await svc.GetForTypeAsync("Person", onlyActive: false)).Name);

        await svc.DeleteAsync(created.Id, Leader());
        Assert.Empty(await svc.GetAllAsync());
        Assert.Empty(await svc.GetForTypeAsync("Person", onlyActive: false));
    }

    [Fact]
    public async Task Inactive_filter_is_applied_after_the_cache()
    {
        using var ctx = new SqliteTestContext();
        var svc = new CustomFieldDefinitionService(ctx.Factory, Fresh());
        await svc.CreateAsync(Input("Aktiv"), Leader());
        await svc.CreateAsync(Input("Ruhend", active: false), Leader());
        await svc.CreateAsync(Input("Fremd", entityType: "Case"), Leader());

        var onlyActive = await svc.GetForTypeAsync("Person", onlyActive: true);
        var all = await svc.GetForTypeAsync("Person", onlyActive: false);

        Assert.Equal(["Aktiv"], onlyActive.Select(d => d.Name).ToArray());
        Assert.Equal(["Aktiv", "Ruhend"], all.Select(d => d.Name).ToArray());
    }

    [Fact]
    public async Task A_caller_cannot_change_the_cached_custom_fields()
    {
        using var ctx = new SqliteTestContext();
        var svc = new CustomFieldDefinitionService(ctx.Factory, Fresh());
        await svc.CreateAsync(Input("Eins"), Leader());

        var first = await svc.GetAllAsync();
        first[0].Name = "Veraendert";
        first.Clear();
        var forType = await svc.GetForTypeAsync("Person", onlyActive: true);
        forType[0].IsActive = false;

        Assert.Equal("Eins", Assert.Single(await svc.GetAllAsync()).Name);
        Assert.True(Assert.Single(await svc.GetForTypeAsync("Person", onlyActive: true)).IsActive);
    }

    [Fact]
    public async Task A_value_the_keep_check_refuses_is_not_cached()
    {
        var rare = Fresh();
        var loads = 0;
        Task<string> Load(CancellationToken _) => Task.FromResult($"v{++loads}");

        await rare.GetAsync(RareData.Areas.Tags, "p", Load, _ => false);
        await rare.GetAsync(RareData.Areas.Tags, "p", Load, _ => false);
        Assert.Equal(2, loads);

        await rare.GetAsync(RareData.Areas.Tags, "p", Load, _ => true);
        await rare.GetAsync(RareData.Areas.Tags, "p", Load, _ => true);
        Assert.Equal(3, loads);
    }
}
