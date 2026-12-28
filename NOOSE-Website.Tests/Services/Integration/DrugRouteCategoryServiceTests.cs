using System.Security.Claims;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.DrugRoutes;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.DrugRoutes;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Lists;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Categories of routes: who keeps them, what removing one does, and how the list groups and filters.</summary>
public sealed class DrugRouteCategoryServiceTests
{
    private static ClaimsPrincipal Leader() => ClaimsPrincipalBuilder.Agent("lead").WithRank(Rank.Director).WithCodename("Adler").Build();

    private static ClaimsPrincipal Who(string who) => who switch
    {
        "agent" => ClaimsPrincipalBuilder.Agent(who).WithRank(Rank.SpecialAgent).Build(),
        "supervision" => ClaimsPrincipalBuilder.Agent(who).WithRank(Rank.Trainee).AsTeamLead().Build(),
        "demo" => ClaimsPrincipalBuilder.Agent(who).AsDemo().WithRank(Rank.Director).Build(),
        "partner" => ClaimsPrincipalBuilder.Agent(who).WithRank(Rank.Trainee).AsPartner(PartnerAgency.Parlament, PartnerRank.Member).Build(),
        _ => Leader(),
    };

    private static DrugRouteCategoryService Keeper(SqliteTestContext ctx) => new(ctx.Factory);

    private static DrugRouteService Routes(SqliteTestContext ctx)
        => new(ctx.Factory, new CaseNumberService(), Substitute.For<IPersonService>(), Substitute.For<IThreatScoreService>(),
            Substitute.For<INotificationService>(), Substitute.For<IDrugRoutePhotoStorageService>(), new SapGrantService(ctx.Factory));

    /// <summary>Two categories, routes in both, one without, one archived, one the others may not see.</summary>
    private static void SeedAll(SqliteTestContext ctx)
    {
        using var db = ctx.NewContext();
        db.DrugRouteCategories.AddRange(
            new DrugRouteCategory { Id = "k-geld", Name = "Schwarzgeld", Sorting = 0 },
            new DrugRouteCategory { Id = "k-drogen", Name = "Drogen", Sorting = 1 },
            new DrugRouteCategory { Id = "k-leer", Name = "Waffen", Sorting = 2 });
        db.SaveChanges();
        db.DrugRoutes.AddRange(
            Route("r1", "Nord", "k-drogen", r => r.Substance = "Meth"),
            Route("r2", "Alt", "k-drogen", r => r.Substance = "Koks"),
            Route("r3", "Wäsche", "k-geld"),
            Route("r4", "Offen", null),
            Route("r5", "Archiv", "k-drogen", r => r.IsArchived = true),
            Route("r6", "Geheim", "k-drogen", r => r.SecrecyLevel = DocumentClassification.Leadership),
            Route("r7", "Weg", "k-drogen", r => r.IsDeleted = true));
        db.PartnerShares.Add(new PartnerShare { EntityType = nameof(DrugRoute), EntityId = "r3", Agency = PartnerAgency.Parlament });
        db.SaveChanges();
    }

    private static DrugRoute Route(string id, string name, string? category, Action<DrugRoute>? configure = null)
    {
        var route = new DrugRoute
        {
            Id = id,
            Designation = name,
            CaseNumber = $"FIB-DR-{id}",
            CategoryId = category,
            CreatedAt = new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc),
        };
        configure?.Invoke(route);
        return route;
    }

    private static string? CategoryOf(SqliteTestContext ctx, string id)
    {
        using var db = ctx.NewContext();
        return db.DrugRoutes.IgnoreQueryFilters().Single(r => r.Id == id).CategoryId;
    }

    [Theory]
    [InlineData("agent")]
    [InlineData("supervision")]
    [InlineData("demo")]
    [InlineData("partner")]
    public async Task Only_the_leadership_keeps_the_list(string who)
    {
        using var ctx = new SqliteTestContext();
        SeedAll(ctx);
        var svc = Keeper(ctx);
        var actor = Who(who);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.AddAsync("Neu", actor));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.RenameAsync("k-geld", "Neu", actor));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.MoveAsync("k-geld", 1, actor));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.RemoveAsync("k-geld", null, actor));

        using var db = ctx.NewContext();
        Assert.Equal(new[] { "Schwarzgeld", "Drogen", "Waffen" }, db.DrugRouteCategories.OrderBy(c => c.Sorting).Select(c => c.Name));
    }

    [Theory]
    [InlineData("leader", "Schwarzgeld 1, Drogen 3 1, Waffen 0", 1)]
    [InlineData("agent", "Schwarzgeld 1, Drogen 2 1, Waffen 0", 1)]
    [InlineData("supervision", "Schwarzgeld 1, Drogen 3 1, Waffen 0", 1)]
    [InlineData("partner", "Schwarzgeld 1", 0)]
    public async Task Counts_hold_only_what_the_viewer_sees(string who, string expected, int without)
    {
        using var ctx = new SqliteTestContext();
        SeedAll(ctx);

        var list = await Keeper(ctx).GetAsync(ViewerScope.From(Who(who)));

        Assert.Equal(expected, string.Join(", ", list.Categories.Select(c => $"{c.Name} {c.Routes}{(c.Archived > 0 ? $" {c.Archived}" : "")}")));
        Assert.Equal(without, list.Without);
    }

    [Fact]
    public async Task Added_ones_stand_last_and_moving_swaps_neighbours()
    {
        using var ctx = new SqliteTestContext();
        SeedAll(ctx);
        var svc = Keeper(ctx);

        var id = await svc.AddAsync("  Gestohlene   Fahrzeuge ", Leader());
        await svc.MoveAsync(id, -1, Leader());
        await svc.MoveAsync("k-geld", -1, Leader());
        await svc.RenameAsync("k-drogen", "Betäubungsmittel", Leader());

        var list = await svc.GetAsync(ViewerScope.From(Leader()));
        Assert.Equal(new[] { "Schwarzgeld", "Betäubungsmittel", "Gestohlene Fahrzeuge", "Waffen" }, list.Categories.Select(c => c.Name));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("drogen")]
    [InlineData("Ohne Kategorie")]
    [InlineData("Ein Name, der mit mehr als vierzig Zeichen viel zu lang ist")]
    public async Task A_name_that_says_nothing_or_stands_already_is_refused(string name)
    {
        using var ctx = new SqliteTestContext();
        SeedAll(ctx);

        await Assert.ThrowsAsync<InvalidOperationException>(() => Keeper(ctx).AddAsync(name, Leader()));
    }

    [Fact]
    public async Task Removing_a_used_category_moves_every_route_with_a_note()
    {
        using var ctx = new SqliteTestContext();
        SeedAll(ctx);

        await Keeper(ctx).RemoveAsync("k-drogen", "k-geld", Leader());

        Assert.All(new[] { "r1", "r2", "r5", "r6", "r7" }, id => Assert.Equal("k-geld", CategoryOf(ctx, id)));
        using var db = ctx.NewContext();
        Assert.DoesNotContain(db.DrugRouteCategories, c => c.Id == "k-drogen");
        Assert.Equal(new[] { 0, 1 }, db.DrugRouteCategories.OrderBy(c => c.Sorting).Select(c => c.Sorting));
        // nobody worked on the routes
        Assert.Null(db.DrugRoutes.Single(r => r.Id == "r1").ModifiedAt);
        var note = db.AuditLogs.Single(a => a.EntityType == nameof(DrugRoute) && a.EntityId == "r1");
        var change = Assert.Single(AuditDisplay.Parse(note.ChangesJson, entityType: nameof(DrugRoute)));
        Assert.Equal(("Kategorie", "Drogen", "Schwarzgeld"), (change.Field, change.Alt, change.New));
    }

    [Fact]
    public async Task Without_a_target_the_routes_stay_without_a_category()
    {
        using var ctx = new SqliteTestContext();
        SeedAll(ctx);

        await Keeper(ctx).RemoveAsync("k-drogen", null, Leader());

        Assert.Null(CategoryOf(ctx, "r1"));
        Assert.Equal("k-geld", CategoryOf(ctx, "r3"));
    }

    [Theory]
    [InlineData("k-drogen")]
    [InlineData("gibt-es-nicht")]
    public async Task An_impossible_target_removes_nothing(string target)
    {
        using var ctx = new SqliteTestContext();
        SeedAll(ctx);

        await Assert.ThrowsAsync<InvalidOperationException>(() => Keeper(ctx).RemoveAsync("k-drogen", target, Leader()));

        Assert.Equal("k-drogen", CategoryOf(ctx, "r1"));
    }

    // ---- on the route ----

    [Fact]
    public async Task An_agent_sets_the_category_of_a_route_and_the_record_names_it()
    {
        using var ctx = new SqliteTestContext();
        SeedAll(ctx);
        var svc = Routes(ctx);

        var result = await svc.PatchFieldAsync("r4", new FieldPatch<DrugRouteField>(DrugRouteField.Category, null, "k-leer"), null, Who("agent"));

        Assert.Empty(result.Conflicts);
        var head = await svc.GetHeadAsync("r4", ViewerScope.From(Who("agent")));
        Assert.Equal("Waffen", head!.Category!.Name);
        using var db = ctx.NewContext();
        var changes = db.AuditLogs.Where(a => a.EntityId == "r4").ToList()
            .SelectMany(a => AuditDisplay.Parse(a.ChangesJson, entityType: a.EntityType)).ToList();
        Assert.Contains(changes, c => c is { Field: "Kategorie", New: "Waffen" });
    }

    [Fact]
    public async Task An_unknown_category_is_refused()
    {
        using var ctx = new SqliteTestContext();
        SeedAll(ctx);

        await Assert.ThrowsAsync<InvalidOperationException>(() => Routes(ctx).PatchFieldAsync("r4",
            new FieldPatch<DrugRouteField>(DrugRouteField.Category, null, "weg"), null, Leader()));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Routes(ctx).CreateAsync(
            new DrugRouteInput { Designation = "Neu", CategoryId = "weg" }, Leader()));
    }

    [Theory]
    [InlineData("supervision")]
    [InlineData("demo")]
    [InlineData("partner")]
    public async Task Who_only_reads_sets_no_category(string who)
    {
        using var ctx = new SqliteTestContext();
        SeedAll(ctx);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Routes(ctx).PatchFieldAsync("r3",
            new FieldPatch<DrugRouteField>(DrugRouteField.Category, "k-geld", null), null, Who(who)));

        Assert.Equal("k-geld", CategoryOf(ctx, "r3"));
    }

    // ---- in the list ----

    private static DrugRouteListQuery Query(string? category = null, string? search = null)
        => new DrugRouteListFilter(Category: category).Query(DrugRouteListOrders.FirstRequest() with { Search = search ?? string.Empty });

    [Fact]
    public async Task The_list_stands_in_the_order_of_the_categories_and_ends_with_none()
    {
        using var ctx = new SqliteTestContext();
        SeedAll(ctx);

        var page = await Routes(ctx).GetPageAsync(Query(), ViewerScope.From(Who("agent")));

        Assert.Equal(new[] { "r3", "r2", "r1", "r4" }, page.Items.Select(r => r.Id));
        Assert.Equal(new[] { "Schwarzgeld", "Drogen", "Drogen", DrugRouteCategoryRules.NoCategory },
            page.Items.Select(r => RouteRows.Heading(r, DrugRouteListOrders.CategoryKey)));
    }

    [Theory]
    [InlineData("k-drogen", null, "r2,r1")]
    [InlineData("k-leer", null, "")]
    [InlineData(DrugRouteCategoryRules.NoneKey, null, "r4")]
    [InlineData(null, "schwarzg", "r3")]
    public async Task The_list_filters_and_finds_by_category(string? category, string? search, string expected)
    {
        using var ctx = new SqliteTestContext();
        SeedAll(ctx);

        var page = await Routes(ctx).GetPageAsync(Query(category, search), ViewerScope.From(Who("agent")));

        Assert.Equal(expected, string.Join(",", page.Items.Select(r => r.Id)));
        Assert.Equal(expected.Length == 0 ? 0 : expected.Split(',').Length, page.Total);
    }

    [Fact]
    public void The_side_list_offers_each_category_and_those_without_one()
    {
        var list = new DrugRouteCategoryList([new("a", "Drogen", 3, 0), new("b", "Waffen", 0, 0)], 2);

        Assert.Equal(new[] { "Alle Routen", "Drogen", "Waffen", DrugRouteCategoryRules.NoCategory, "Das Archiv" },
            DrugRouteListPresets.For(false, list).Select(p => p.Label));
        Assert.Equal(new[] { "Alle Routen", "Das Archiv" }, DrugRouteListPresets.For(false, DrugRouteCategoryList.Empty).Select(p => p.Label));
        var counts = DrugRouteListPresets.Counts(list).ToDictionary(c => c.Key, c => c.Value);
        Assert.All(DrugRouteListPresets.For(false, list).Skip(1).Take(3), p => Assert.True(counts.ContainsKey(p.Key)));
    }
}
