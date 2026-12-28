using System.Runtime.CompilerServices;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using NOOSE_Website.Data.Entities.Cases;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Lists;
using NOOSE_Website.Services.Prefetch;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace NOOSE_Website.Tests.Services;

/// <summary>Warming a list's first page: the service's own visibility, no log rows, errors swallowed.</summary>
public sealed class ListFirstPagePrefetcherTests
{
    private static readonly ClaimsPrincipal Partner = ClaimsPrincipalBuilder.Agent("partner").WithRank(Rank.Trainee)
        .AsPartner(PartnerAgency.Parlament, PartnerRank.Member).Build();

    private static readonly ClaimsPrincipal Agent = ClaimsPrincipalBuilder.Agent("agent").WithRank(Rank.SpecialAgent).Build();

    private static readonly ClaimsPrincipal Leader = ClaimsPrincipalBuilder.Agent("lead").WithRank(Rank.Director).Build();

    private static PrefetchCache NewCache()
        => new(new PartnerReleaseGeneration(), new ManualTimeProvider(DateTimeOffset.UtcNow));

    private static CaseService Cases(SqliteTestContext ctx)
    {
        var recency = Substitute.For<IRecencyService>();
        recency.GetSettingsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new RecencySettings(30, 90, false));
        return new CaseService(ctx.Factory, Substitute.For<ICaseNumberService>(),
            Substitute.For<IProfileSuggestionService>(), Substitute.For<INotificationService>(), recency,
            new SapGrantService(ctx.Factory));
    }

    private static IRouteAccessService OpenAll()
    {
        var access = Substitute.For<IRouteAccessService>();
        access.OpenableAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<IEnumerable<string?>>(), Arg.Any<CancellationToken>())
            .Returns(ci => (IReadOnlySet<string>)ci.Arg<IEnumerable<string?>>().OfType<string>().ToHashSet());
        return access;
    }

    private static ListFirstPagePrefetcher Build(ICaseService cases, IRouteAccessService? access = null)
        => new(Substitute.For<IPersonService>(), Substitute.For<IFactionService>(), cases,
            Substitute.For<IOperationService>(), Substitute.For<IPersonGroupService>(), Substitute.For<IPartyService>(),
            access ?? OpenAll(), NullLogger<ListFirstPagePrefetcher>.Instance);

    private static string CasesKey => ListFirstPagePrefetcher.KeyFor(ListFirstPagePrefetcher.Cases,
        ListFirstPagePrefetcher.CasesQuery());

    private static async Task SeedAsync(SqliteTestContext ctx)
    {
        await using var db = ctx.NewContext();
        db.Cases.AddRange(
            Seed.Case("shared", "Geteilt", c => c.CaseNumber = "FIB-V-1"),
            Seed.Case("open", "Offen", c => c.CaseNumber = "FIB-V-2"),
            Seed.Case("vs", "Verschluss", c => { c.CaseNumber = "FIB-V-3"; c.SecrecyLevel = DocumentClassification.Leadership; }));
        db.PartnerShares.Add(new PartnerShare { EntityType = nameof(Case), EntityId = "shared", Agency = PartnerAgency.Parlament });
        await db.SaveChangesAsync();
    }

    private static async Task<ListPage<CaseListRow>> TakeAsync(PrefetchCache cache, ClaimsPrincipal user)
    {
        Assert.True(cache.TryTake<ListPage<CaseListRow>>(CasesKey, ViewerScope.From(user), out var page));
        return await page;
    }

    [Theory]
    [InlineData("/personen", true)]
    [InlineData("/fraktionen", true)]
    [InlineData("/vorgaenge", true)]
    [InlineData("/operationen", true)]
    [InlineData("/personengruppen", true)]
    [InlineData("/parteien", true)]
    [InlineData("/personen?archiv=Only", false)]
    [InlineData("/vorgaenge?q=raub", false)]
    [InlineData("/personen/", false)]
    [InlineData("/personen/abc", false)]
    [InlineData("/Personen", false)]
    [InlineData("/drogenrouten", false)]
    [InlineData("/admin", false)]
    [InlineData("", false)]
    public void Matches_only_list_routes_without_query(string path, bool expected)
        => Assert.Equal(expected, Build(Substitute.For<ICaseService>()).Matches(path));

    [Fact]
    public async Task Warm_applies_viewer_visibility()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx);
        var prefetcher = Build(Cases(ctx));
        var cache = NewCache();

        await prefetcher.WarmAsync(ListFirstPagePrefetcher.Cases, Agent, cache, CancellationToken.None);
        var agent = await TakeAsync(cache, Agent);

        Assert.DoesNotContain(agent.Items, r => r.Id == "vs");
        Assert.Equal(2, agent.Total);

        await prefetcher.WarmAsync(ListFirstPagePrefetcher.Cases, Partner, cache, CancellationToken.None);
        var partner = await TakeAsync(cache, Partner);
        Assert.Equal("shared", Assert.Single(partner.Items).Id);
        Assert.Equal(1, partner.Total);
    }

    [Fact]
    public async Task Warmed_page_is_not_handed_to_another_viewer()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx);
        var cache = NewCache();

        await Build(Cases(ctx)).WarmAsync(ListFirstPagePrefetcher.Cases, Leader, cache, CancellationToken.None);

        Assert.False(cache.TryTake<ListPage<CaseListRow>>(CasesKey, ViewerScope.From(Agent), out _));
    }

    [Fact]
    public async Task Warm_writes_no_access_log_row()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx);
        var cache = NewCache();

        await Build(Cases(ctx)).WarmAsync(ListFirstPagePrefetcher.Cases, Leader, cache, CancellationToken.None);
        await TakeAsync(cache, Leader);

        await using var db = ctx.NewContext();
        Assert.Equal(0, await db.AccessLogs.CountAsync());
        Assert.Equal(0, await db.AuditLogs.CountAsync());
    }

    [Fact]
    public async Task Warm_error_is_swallowed_and_the_page_loads_normally()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx);
        var broken = Substitute.For<ICaseService>();
        broken.GetPageAsync(Arg.Any<CaseListQuery>(), Arg.Any<ViewerScope>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("db down"));
        var cache = NewCache();
        var scope = ViewerScope.From(Leader);

        await Build(broken).WarmAsync(ListFirstPagePrefetcher.Cases, Leader, cache, CancellationToken.None);
        var page = await cache.TakeOrLoadAsync(CasesKey, scope,
            ct => Cases(ctx).GetPageAsync(ListFirstPagePrefetcher.CasesQuery(), scope, ct), CancellationToken.None);

        Assert.Equal(0, cache.Count);
        Assert.Equal(3, page.Total);
    }

    [Fact]
    public async Task Synchronous_service_error_is_swallowed()
    {
        var broken = Substitute.For<ICaseService>();
        broken.GetPageAsync(Arg.Any<CaseListQuery>(), Arg.Any<ViewerScope>(), Arg.Any<CancellationToken>())
            .Throws(new InvalidOperationException("boom"));
        var cache = NewCache();

        await Build(broken).WarmAsync(ListFirstPagePrefetcher.Cases, Leader, cache, CancellationToken.None);

        Assert.Equal(0, cache.Count);
    }

    [Fact]
    public async Task Consumed_page_equals_a_fresh_load()
    {
        using var ctx = new SqliteTestContext();
        await SeedAsync(ctx);
        var cache = NewCache();

        await Build(Cases(ctx)).WarmAsync(ListFirstPagePrefetcher.Cases, Leader, cache, CancellationToken.None);
        var warmed = await TakeAsync(cache, Leader);
        var fresh = await Cases(ctx).GetPageAsync(ListFirstPagePrefetcher.CasesQuery(), ViewerScope.From(Leader));

        Assert.Equal(JsonSerializer.Serialize(fresh), JsonSerializer.Serialize(warmed));
    }

    [Fact]
    public async Task Route_the_viewer_may_not_open_is_not_warmed()
    {
        var cases = Substitute.For<ICaseService>();
        var closed = Substitute.For<IRouteAccessService>();
        closed.OpenableAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<IEnumerable<string?>>(), Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>());
        var cache = NewCache();

        await Build(cases, closed).WarmAsync(ListFirstPagePrefetcher.Cases, Partner, cache, CancellationToken.None);

        Assert.Equal(0, cache.Count);
        await cases.DidNotReceiveWithAnyArgs().GetPageAsync(default!, default, default);
    }

    [Fact]
    public async Task Path_with_a_query_is_not_warmed()
    {
        var cases = Substitute.For<ICaseService>();
        var cache = NewCache();

        await Build(cases).WarmAsync("/vorgaenge?archiv=Only", Leader, cache, CancellationToken.None);

        Assert.Equal(0, cache.Count);
        await cases.DidNotReceiveWithAnyArgs().GetPageAsync(default!, default, default);
    }

    [Theory]
    [InlineData(ListFirstPagePrefetcher.People)]
    [InlineData(ListFirstPagePrefetcher.Factions)]
    [InlineData(ListFirstPagePrefetcher.Cases)]
    [InlineData(ListFirstPagePrefetcher.Operations)]
    [InlineData(ListFirstPagePrefetcher.Groups)]
    [InlineData(ListFirstPagePrefetcher.Parties)]
    public void Every_default_query_has_a_key(string route)
    {
        var key = route switch
        {
            ListFirstPagePrefetcher.People => ListFirstPagePrefetcher.KeyFor(route, ListFirstPagePrefetcher.PeopleQuery(Leader)),
            ListFirstPagePrefetcher.Factions => ListFirstPagePrefetcher.KeyFor(route, ListFirstPagePrefetcher.FactionsQuery()),
            ListFirstPagePrefetcher.Cases => ListFirstPagePrefetcher.KeyFor(route, ListFirstPagePrefetcher.CasesQuery()),
            ListFirstPagePrefetcher.Operations => ListFirstPagePrefetcher.KeyFor(route, ListFirstPagePrefetcher.OperationsQuery()),
            ListFirstPagePrefetcher.Groups => ListFirstPagePrefetcher.KeyFor(route, ListFirstPagePrefetcher.GroupsQuery()),
            _ => ListFirstPagePrefetcher.KeyFor(route, ListFirstPagePrefetcher.PartiesQuery()),
        };

        Assert.StartsWith(route + "\n{", key);
        // the rebuilt lists load fifty
        var rebuilt = route != ListFirstPagePrefetcher.Cases;
        Assert.Contains(rebuilt ? "\"PageSize\":50" : "\"PageSize\":25", key);
        Assert.Contains("\"Archive\":0", key);
    }

    [Fact]
    public void A_list_opened_with_other_state_has_another_key()
    {
        var route = ListFirstPagePrefetcher.Cases;
        var start = ListFirstPagePrefetcher.CasesQuery();
        var request = start.Request;

        Assert.Equal(ListFirstPagePrefetcher.KeyFor(route, start),
            ListFirstPagePrefetcher.KeyFor(route, start with { Request = request with { Sorts = request.Sorts.ToList() } }));
        Assert.NotEqual(ListFirstPagePrefetcher.KeyFor(route, start),
            ListFirstPagePrefetcher.KeyFor(route, start with { Archive = ArchiveFilter.Including }));
        Assert.NotEqual(ListFirstPagePrefetcher.KeyFor(route, start),
            ListFirstPagePrefetcher.KeyFor(route, start with { Status = CaseStatus.Open }));
        Assert.NotEqual(ListFirstPagePrefetcher.KeyFor(route, start),
            ListFirstPagePrefetcher.KeyFor(route, start with { Request = request with { Search = "raub" } }));
        Assert.NotEqual(ListFirstPagePrefetcher.KeyFor(route, start),
            ListFirstPagePrefetcher.KeyFor(route, start with { Request = request with { Sorts = [new ListSort("titel", false)] } }));
        Assert.NotEqual(ListFirstPagePrefetcher.KeyFor(route, start),
            ListFirstPagePrefetcher.KeyFor(route, start with { Request = request with { PageSize = 50 } }));
    }

    [Fact]
    public void Default_queries_follow_the_grid_markup()
    {
        foreach (var (file, text) in ListPages())
        {
            Assert.Contains("RowsPerPage=\"ListDefaults.RowsPerPage\"", text);
            Assert.DoesNotContain("InitialDirection=", text, StringComparison.Ordinal);
        }
        Assert.Equal(new[] { new ListSort("zuletzt", true) }, ListFirstPagePrefetcher.PeopleQuery(Leader).Request.Sorts);
        Assert.Equal(new[] { new ListSort("gefaehrdung", true) }, ListFirstPagePrefetcher.FactionsQuery().Request.Sorts);
        Assert.Empty(ListFirstPagePrefetcher.CasesQuery().Request.Sorts);
        Assert.Equal(ListDefaults.RowsPerPage, ListFirstPagePrefetcher.FirstPageSize);
        Assert.Equal("lead", ListFirstPagePrefetcher.PeopleQuery(Leader).ActingAgentId);
    }

    [Fact]
    public void List_pages_take_the_warmed_first_page()
    {
        foreach (var (file, text) in ListPages())
        {
            Assert.True(text.Contains("Prefetch.TakeOrLoadAsync(", StringComparison.Ordinal), file);
            Assert.True(text.Contains("_loader.LoadedOnce ? null : ListFirstPagePrefetcher.KeyFor(", StringComparison.Ordinal), file);
        }
    }

    [Fact]
    public void The_organisation_lists_take_the_warmed_first_page_of_their_default_view()
    {
        var frame = File.ReadAllText(Path.Combine(SourceRoot(), "Components", "Organisations", "Nr", "OrgListPage.razor"));
        Assert.Contains("Prefetch.TakeOrLoadAsync(", frame);
        Assert.Contains("_fresh ? Kind.PrefetchKey(filter, request) : null", frame);
        foreach (var (folder, page, route) in new[]
                 {
                     ("Factions", "FactionsList", "Factions"), ("Groups", "GroupsList", "Groups"), ("Parties", "PartiesList", "Parties"),
                 })
        {
            var text = File.ReadAllText(Path.Combine(SourceRoot(), "Components", "Pages", folder, page + ".razor"));
            Assert.Contains($"ListFirstPagePrefetcher.KeyFor(ListFirstPagePrefetcher.{route}, filter.Query(request))", text);
        }
        Assert.Equal(ListFirstPagePrefetcher.KeyFor(ListFirstPagePrefetcher.Groups, ListFirstPagePrefetcher.GroupsQuery()),
            ListFirstPagePrefetcher.KeyFor(ListFirstPagePrefetcher.Groups,
                new GroupListFilter().Query(OrgListOrders.FirstRequest())));
        Assert.Equal(ListFirstPagePrefetcher.KeyFor(ListFirstPagePrefetcher.Parties, ListFirstPagePrefetcher.PartiesQuery()),
            ListFirstPagePrefetcher.KeyFor(ListFirstPagePrefetcher.Parties,
                new PartyListFilter().Query(OrgListOrders.FirstRequest())));
        Assert.Equal(ListFirstPagePrefetcher.KeyFor(ListFirstPagePrefetcher.Factions, ListFirstPagePrefetcher.FactionsQuery()),
            ListFirstPagePrefetcher.KeyFor(ListFirstPagePrefetcher.Factions,
                new FactionListFilter().Query(FactionListOrders.FirstRequest())));
    }

    [Fact]
    public void The_people_list_takes_the_warmed_first_page_of_its_default_view()
    {
        var text = File.ReadAllText(Path.Combine(SourceRoot(), "Components", "Pages", "People", "PeopleList.razor"));

        Assert.Contains("Prefetch.TakeOrLoadAsync(", text);
        Assert.Contains("_fresh ? ListFirstPagePrefetcher.KeyFor(ListFirstPagePrefetcher.People, query) : null", text);

        // what the page builds on a bare address, with the request the list sends
        var opened = new PersonListFilter().Query(
            new ListRequest(0, RowPaging.PageSize, PersonListOrders.Sorts(PersonListOrders.Default), string.Empty), "lead");
        Assert.Equal(ListFirstPagePrefetcher.KeyFor(ListFirstPagePrefetcher.People, opened),
            ListFirstPagePrefetcher.KeyFor(ListFirstPagePrefetcher.People, ListFirstPagePrefetcher.PeopleQuery(Leader)));
    }

    [Fact]
    public void Prefetch_script_obeys_the_guards()
    {
        var root = SourceRoot();
        var script = File.ReadAllText(Path.Combine(root, "wwwroot", "js", "vorladen.js"));
        var host = File.ReadAllText(Path.Combine(root, "Components", "Layout", "PrefetchHost.razor"));
        var layout = File.ReadAllText(Path.Combine(root, "Components", "Layout", "MainLayout.razor"));

        Assert.Contains("const DELAY_MS = 80;", script);
        Assert.Contains("const REPEAT_MS = 8000;", script);
        Assert.Contains("'pointerenter'", script);
        Assert.Contains("'pointerleave'", script);
        Assert.Contains("'focusin'", script);
        Assert.Contains("e.pointerType !== 'mouse'", script);
        Assert.Contains("saveData", script);
        Assert.Contains("a[href^=\"/\"]", script);
        Assert.Contains("'WarmAsync'", script);
        Assert.DoesNotContain("?v=", script);
        Assert.Contains("ModuleImports.Vorladen", host);
        Assert.Contains("IsDemo()", host);
        Assert.Contains("[JSInvokable]", host);
        Assert.Contains("PrefetchCache.IsPlainPath(", host);
        Assert.Contains("Cache.TryBeginWarm(", host);
        Assert.Contains("_ = WarmQuietlyAsync(", host);
        Assert.DoesNotContain("await prefetcher.WarmAsync(path!", host);
        Assert.Contains("<PrefetchHost />", layout);
    }

    [Fact]
    public void Prefetched_entries_clear_before_the_router_renders()
    {
        var routes = File.ReadAllText(Path.Combine(SourceRoot(), "Components", "Routes.razor"));
        var members = RazorCode.SplitMembers(routes);

        // parent subscribes first
        var init = Assert.Single(members, m => RazorCode.MemberName(m) == "OnInitialized");
        Assert.Contains("Nav.LocationChanged += OnLocationChanged", init);
        var changed = Assert.Single(members, m => RazorCode.MemberName(m) == "OnLocationChanged");
        Assert.Contains("Prefetch.Navigating(e.IsNavigationIntercepted)", changed);
        var dispose = Assert.Single(members, m => RazorCode.MemberName(m) == "Dispose");
        Assert.Contains("Nav.LocationChanged -= OnLocationChanged", dispose);
        Assert.Contains("@implements IDisposable", routes);
    }

    /// <summary>A location changing handler costs every link click one more server round trip.</summary>
    [Fact]
    public void Only_the_test_page_one_dialog_and_the_editor_guard_may_hold_a_navigation()
    {
        var root = SourceRoot();
        string[] allowed =
        [
            // only on editor pages
            Path.Combine("Components", "Common", "Nr", "UnsavedGuard.razor"),
            // only while open
            Path.Combine("Components", "Pages", "Operations", "Shared", "OperationEvidenceDialog.razor"),
            Path.Combine("Components", "Pages", "Tests", "TestTake.razor"),
        ];
        string[] folders = ["Components", "Infrastructure", "Navigation", "Services"];
        var holders = folders
            .SelectMany(f => Directory.EnumerateFiles(Path.Combine(root, f), "*.*", SearchOption.AllDirectories))
            .Where(f => f.EndsWith(".razor", StringComparison.Ordinal) || f.EndsWith(".cs", StringComparison.Ordinal))
            .Where(f =>
            {
                var text = File.ReadAllText(f);
                return text.Contains("RegisterLocationChangingHandler", StringComparison.Ordinal)
                    || text.Contains("<NavigationLock", StringComparison.Ordinal);
            })
            .Select(f => Path.GetRelativePath(root, f))
            .Order(StringComparer.Ordinal)
            .ToList();

        Assert.Equal(allowed, holders);
    }

    private static string SourceRoot([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website"));

    private static IReadOnlyList<(string File, string Text)> ListPages()
    {
        var pages = Path.Combine(SourceRoot(), "Components", "Pages");
        string[] files = [Path.Combine("Cases", "CasesList.razor")];
        return files.Select(f => (Path.GetFileName(f), File.ReadAllText(Path.Combine(pages, f)))).ToList();
    }
}
