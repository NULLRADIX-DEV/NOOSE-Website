using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.People;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Lists;
using NOOSE_Website.Services.Public;
using NSubstitute;
using NOOSE_Website.Tests.Infrastructure;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Server-side page and export of the people list.</summary>
public sealed class PersonListPageTests
{
    private static readonly DateTime Now = DateTime.UtcNow;

    private static PersonService Build(SqliteTestContext ctx)
    {
        var recency = Substitute.For<IRecencyService>();
        recency.GetSettingsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new RecencySettings(30, 90, false));
        var threat = Substitute.For<IThreatScoreService>();
        return new PersonService(ctx.Factory, Substitute.For<IFileStorageService>(),
            Substitute.For<IProfileSuggestionService>(), Substitute.For<ICaseNumberService>(),
            threat, Substitute.For<INotificationService>(),
            Substitute.For<IPublicWantedService>(), recency, new InlineThreatScoreQueue(threat), new SapGrantService(ctx.Factory));
    }

    private static ViewerScope Leader() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("lead").WithRank(Rank.Director).Build());

    private static ViewerScope Supervisor() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("sup").WithRank(Rank.Trainee).AsTeamLead().Build());

    private static ViewerScope Junior() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("junior").WithRank(Rank.Trainee).Build());

    private static PersonListQuery Q(int page = 0, int size = 50, string? search = null, params ListSort[] sorts)
        => new(new ListRequest(page, size, sorts, search), ArchiveFilter.Active, null, null, null, null);

    private static async Task Seed(SqliteTestContext ctx, params Person[] people)
    {
        await using var db = ctx.NewContext();
        db.People.AddRange(people);
        await db.SaveChangesAsync();
    }

    private static Person P(string id, string name, string caseNo, Action<Person>? configure = null)
        => NOOSE_Website.Tests.Infrastructure.Seed.Person(id, name, p =>
        {
            p.CaseNumber = caseNo;
            p.CreatedAt = Now.AddDays(-1);
            configure?.Invoke(p);
        });

    private static Person[] Mixed() =>
    [
        P("p1", "Alpha", "FIB-P-1", p => { p.Classification = Classification.SuspicionCase; p.ThreatScore = 40; p.CreatedAt = Now.AddDays(-100);
            p.Aliases.Add(new PersonAlias { Id = "a1", PersonId = "p1", AliasName = "Zed" }); }),
        P("p2", "Bravo", "FIB-P-3", p => { p.Classification = Classification.ReviewCase; p.SecrecyLevel = DocumentClassification.Leadership; p.ThreatScore = 90; p.CreatedAt = Now.AddDays(-40);
            p.LifeStatus = LifeStatus.Dead; p.DeadUntil = Now.AddDays(5); p.KeeperId = "me";
            p.Aliases.Add(new PersonAlias { Id = "a2", PersonId = "p2", AliasName = "Mo" });
            p.Aliases.Add(new PersonAlias { Id = "a3", PersonId = "p2", AliasName = "Ab" }); }),
        P("p3", "Charlie", "FIB-P-2", p => { p.Classification = Classification.SecuredStateThreatening; p.LifeStatus = LifeStatus.Fugitive; p.DeputyId = "me"; }),
        P("p4", "Delta", "FIB-P-5", p => { p.SecrecyLevel = DocumentClassification.Tru; p.ThreatScore = 10; p.LifeStatus = LifeStatus.Dead; p.DeadUntil = Now.AddDays(-1);
            p.ModifiedAt = Now.AddDays(-3); }),
        P("p5", "Echo", "FIB-P-4", p => { p.AgingDisabled = true; p.CreatedAt = Now.AddDays(-200); p.KeeperId = "other"; }),
    ];

    [Fact]
    public async Task Page_returns_only_visible_people_and_matching_total()
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx, Mixed());
        var svc = Build(ctx);

        var leader = await svc.GetPageAsync(Q(), Leader());
        var junior = await svc.GetPageAsync(Q(), Junior());

        Assert.Equal(5, leader.Total);
        Assert.Equal(3, junior.Total);
        Assert.All(junior.Items, r => Assert.Equal(DocumentClassification.None, r.SecrecyLevel));
        Assert.Equal(junior.Total, junior.Items.Count);
    }

    [Fact]
    public async Task Partner_page_and_total_exclude_unshared()
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx, Mixed());
        await using (var db = ctx.NewContext())
        {
            db.PartnerShares.Add(new PartnerShare { EntityType = nameof(Person), EntityId = "p1", Agency = PartnerAgency.Parlament });
            db.PartnerShares.Add(new PartnerShare { EntityType = nameof(Person), EntityId = "p2", Agency = PartnerAgency.Parlament });
            await db.SaveChangesAsync();
        }
        var scope = ViewerScope.From(ClaimsPrincipalBuilder.Agent("partner").WithRank(Rank.Trainee)
            .AsPartner(PartnerAgency.Parlament, PartnerRank.Member).Build());

        var page = await Build(ctx).GetPageAsync(Q(), scope);

        Assert.Equal(1, page.Total);
        Assert.Equal("p1", Assert.Single(page.Items).Id);
    }

    [Fact]
    public async Task Search_finds_places_and_the_words_of_the_look()
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx, P("a", "A", "1", p => p.Look = """{"bart":"voll"}"""),
            P("b", "B", "2", p =>
            {
                p.Look = """{"maske":"haube"}""";
                p.Locations.Add(new PersonLocation { Id = "l1", PersonId = "b", Text = "Elysian Island" });
            }));
        var svc = Build(ctx);

        Assert.Equal("a", Assert.Single((await svc.GetPageAsync(Q(search: "Vollbart"), Leader())).Items).Id);
        Assert.Equal("b", Assert.Single((await svc.GetPageAsync(Q(search: "Elysian"), Leader())).Items).Id);
        // a key name is no word
        Assert.Empty((await svc.GetPageAsync(Q(search: "maske"), Leader())).Items);
    }

    [Fact]
    public async Task Global_search_finds_the_words_of_the_look()
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx, P("a", "Alpha", "1", p => p.Look = """{"bart":"voll"}"""), P("b", "Bravo", "2"));

        var results = await SearchTestHost.NewService(ctx).SearchAsync(new SearchCriteria { Text = "Vollbart" },
            ClaimsPrincipalBuilder.Agent("lead").WithRank(Rank.Director).Build());

        var people = Assert.Single(results.Groups, g => g.Category == nameof(Person));
        Assert.Equal("a", Assert.Single(people.Hit).TargetId);
    }

    [Fact]
    public async Task A_search_under_all_records_reaches_the_archive_and_other_presets_keep_narrowing()
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx, P("a", "Otto Alt", "1", p => { p.IsArchived = true; p.KeeperId = "lead"; }),
            P("b", "Otto Neu", "2", p => p.KeeperId = "lead"));
        var svc = Build(ctx);
        var mine = PersonListPresets.For(false).Single(p => p.Key == "meine").Filter;

        async Task<string[]> Ids(PersonListFilter filter, string search)
        {
            var query = filter.Query(new ListRequest(0, 50, [], search), "lead");
            var page = await svc.GetPageAsync(query, Leader());
            var export = await svc.GetExportAsync(query, Leader());
            Assert.Equal(page.Items.Select(r => r.Id).Order(), export.Select(r => r.Id).Order());
            return page.Items.Select(r => r.Id).Order().ToArray();
        }

        Assert.Equal(new[] { "a", "b" }, await Ids(new PersonListFilter(), "Otto"));
        Assert.Equal(new[] { "b" }, await Ids(mine, "Otto"));
        Assert.Equal(new[] { "b" }, await Ids(new PersonListFilter(), ""));
    }

    [Fact]
    public async Task Archive_filter_is_applied_before_paging()
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx, P("a", "A", "1"), P("b", "B", "2", p => p.IsArchived = true), P("c", "C", "3", p => p.IsArchived = true));
        var svc = Build(ctx);

        var active = await svc.GetPageAsync(Q(), Leader());
        var only = await svc.GetPageAsync(Q() with { Archive = ArchiveFilter.Only, Request = new ListRequest(0, 1, [], null) }, Leader());
        var all = await svc.GetPageAsync(Q() with { Archive = ArchiveFilter.Including }, Leader());

        Assert.Equal(1, active.Total);
        Assert.Equal(2, only.Total);
        Assert.Single(only.Items);
        Assert.Equal(3, all.Total);
    }

    [Fact]
    public async Task Search_hits_name_case_number_and_alias()
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx, Mixed());
        var svc = Build(ctx);

        Assert.Equal("p3", Assert.Single((await svc.GetPageAsync(Q(search: "harli"), Leader())).Items).Id);
        Assert.Equal("p5", Assert.Single((await svc.GetPageAsync(Q(search: "P-4"), Leader())).Items).Id);
        var byAlias = await svc.GetPageAsync(Q(search: "zed"), Leader());
        Assert.Equal("p1", Assert.Single(byAlias.Items).Id);
        Assert.Equal(["Zed"], byAlias.Items[0].Aliases);
    }

    [Fact]
    public async Task Supervisor_sees_the_leadership_total_and_may_export()
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx, Mixed());
        var svc = Build(ctx);

        var leader = await svc.GetPageAsync(Q(), Leader());
        var supervisor = await svc.GetPageAsync(Q(), Supervisor());
        var export = await svc.GetExportAsync(Q(), Supervisor());

        Assert.Equal(leader.Total, supervisor.Total);
        Assert.Equal(leader.Total, export.Count);
    }

    [Fact]
    public async Task Search_is_literal_for_wildcards()
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx, P("a", "100% Real", "1"), P("b", "Other", "2"), P("c", "Under_score", "3"), P("d", "UnderXscore", "4"),
            P("e", "Back\\slash", "5"));
        var svc = Build(ctx);

        Assert.Equal("a", Assert.Single((await svc.GetPageAsync(Q(search: "%"), Leader())).Items).Id);
        Assert.Equal("c", Assert.Single((await svc.GetPageAsync(Q(search: "_"), Leader())).Items).Id);
        Assert.Equal("e", Assert.Single((await svc.GetPageAsync(Q(search: "\\"), Leader())).Items).Id);
    }

    [Fact]
    public async Task Each_filter_narrows_like_today()
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx, Mixed());
        var svc = Build(ctx);
        var leader = Leader();

        var cls = await svc.GetPageAsync(Q() with { Classification = Classification.ReviewCase }, leader);
        Assert.Equal(["p2"], cls.Items.Select(r => r.Id));

        var stale = await svc.GetPageAsync(Q() with { Recency = RecencyLevel.Stale }, leader);
        Assert.Equal(["p1"], stale.Items.Select(r => r.Id));
        Assert.All(stale.Items, r => Assert.Equal(RecencyLevel.Stale, r.Recency));
        var warning = await svc.GetPageAsync(Q() with { Recency = RecencyLevel.Warning }, leader);
        Assert.Equal(["p2"], warning.Items.Select(r => r.Id));
        Assert.All(warning.Items, r => Assert.Equal(RecencyLevel.Warning, r.Recency));
        var fresh = await svc.GetPageAsync(Q() with { Recency = RecencyLevel.Fresh }, leader);
        Assert.Equal(["p3", "p4", "p5"], fresh.Items.Select(r => r.Id).Order());
        Assert.All(fresh.Items, r => Assert.Equal(RecencyLevel.Fresh, r.Recency));

        var mine = await svc.GetPageAsync(Q() with { Keeper = KeeperFilter.Mine, ActingAgentId = "me" }, leader);
        Assert.Equal(["p2", "p3"], mine.Items.Select(r => r.Id).Order());
        var nobody = await svc.GetPageAsync(Q() with { Keeper = KeeperFilter.Mine }, leader);
        Assert.Equal(0, nobody.Total);
        var unkept = await svc.GetPageAsync(Q() with { Keeper = KeeperFilter.Unkept }, leader);
        Assert.Equal(["p1", "p3", "p4"], unkept.Items.Select(r => r.Id).Order());
    }

    [Fact]
    public async Task Row_carries_what_the_page_shows()
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx, Mixed());

        var page = await Build(ctx).GetPageAsync(Q(), Leader());
        var p2 = page.Items.Single(r => r.Id == "p2");
        var p4 = page.Items.Single(r => r.Id == "p4");

        Assert.Equal(["Ab", "Mo"], p2.Aliases);
        Assert.Equal(LifeStatus.Dead, p2.EffectiveLifeStatus);
        Assert.Equal(DocumentClassification.Leadership, p2.SecrecyLevel);
        Assert.Equal(RecencyLevel.Warning, p2.Recency);
        Assert.Equal(LifeStatus.Alive, p4.EffectiveLifeStatus);
        Assert.Equal(LifeStatus.Dead, p4.LifeStatus);
        Assert.Equal(DocumentClassification.Tru, p4.SecrecyLevel);
        Assert.Equal(p4.Reference, Now.AddDays(-3), TimeSpan.FromSeconds(1));
    }

    private static object Key(PersonListRow r, string key) => key switch
    {
        "aktenzeichen" => r.CaseNumber,
        "name" => r.Name,
        "aliase" => r.Aliases.Count == 0 ? "" : r.Aliases.Min(StringComparer.Ordinal)!,
        "lebensstatus" => LifeStatusDisplay.Name(r.EffectiveLifeStatus),
        "einstufung" => (int)r.Classification,
        "gefaehrdung" => r.ThreatScore ?? -1,
        "verschluss" => (int)r.SecrecyLevel,
        "aktualitaet" => (int)r.Recency,
        "zuletzt" => r.Reference,
        _ => throw new ArgumentOutOfRangeException(nameof(key)),
    };

    [Theory]
    [InlineData("aktenzeichen")]
    [InlineData("name")]
    [InlineData("aliase")]
    [InlineData("lebensstatus")]
    [InlineData("einstufung")]
    [InlineData("gefaehrdung")]
    [InlineData("verschluss")]
    [InlineData("aktualitaet")]
    [InlineData("zuletzt")]
    public async Task Every_sort_key_sorts_and_unknown_key_throws(string key)
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx, Mixed());
        var svc = Build(ctx);
        var all = (await svc.GetPageAsync(Q(), Leader())).Items;

        foreach (var desc in new[] { false, true })
        {
            var got = (await svc.GetPageAsync(Q(sorts: new ListSort(key, desc)), Leader())).Items;
            var keys = got.Select(r => Key(r, key)).ToList();
            var ordered = key == "lebensstatus"
                ? (desc ? keys.OrderByDescending(k => (string)k, StringComparer.CurrentCulture) : keys.OrderBy(k => (string)k, StringComparer.CurrentCulture)).ToList()
                : (desc ? keys.OrderByDescending(k => k, Comparer<object>.Create(Compare)) : keys.OrderBy(k => k, Comparer<object>.Create(Compare))).ToList();
            Assert.Equal(ordered, keys);
            Assert.Equal(all.Count, got.Count);
        }

        await Assert.ThrowsAsync<ArgumentException>(() => svc.GetPageAsync(Q(sorts: new ListSort("nope", false)), Leader()));
    }

    private static int Compare(object? a, object? b) => a switch
    {
        string s => string.CompareOrdinal(s, (string)b!),
        int i => i.CompareTo((int)b!),
        bool x => x.CompareTo((bool)b!),
        DateTime d => d.CompareTo((DateTime)b!),
        _ => 0,
    };

    [Fact]
    public async Task Default_order_is_threat_descending()
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx, Mixed());

        var page = await Build(ctx).GetPageAsync(Q(), Leader());

        Assert.Equal([90, 40, 10], page.Items.Where(r => r.ThreatScore is not null).Select(r => r.ThreatScore!.Value));
    }

    [Fact]
    public async Task Ties_never_repeat_across_pages()
    {
        using var ctx = new SqliteTestContext();
        var at = new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc);
        await Seed(ctx, Enumerable.Range(0, 30).Select(i => P($"t{i:00}", $"Same{i}", $"C{i}", p => p.CreatedAt = at)).ToArray());
        var svc = Build(ctx);

        var ids = new List<string>();
        for (var page = 0; page < 5; page++)
        {
            ids.AddRange((await svc.GetPageAsync(Q(page, 7, sorts: new ListSort("zuletzt", true)), Leader())).Items.Select(r => r.Id));
        }

        Assert.Equal(30, ids.Count);
        Assert.Equal(30, ids.Distinct().Count());
    }

    [Fact]
    public async Task Export_returns_all_filtered_rows_in_page_order()
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx, Mixed());
        var svc = Build(ctx);
        var sort = new ListSort("name", true);

        var export = await svc.GetExportAsync(Q(0, 2, sorts: sort), Junior());
        var chained = new List<string>();
        for (var page = 0; page < 3; page++)
        {
            chained.AddRange((await svc.GetPageAsync(Q(page, 2, sorts: sort), Junior())).Items.Select(r => r.Id));
        }

        Assert.Equal(3, export.Count);
        Assert.Equal(chained, export.Select(r => r.Id));
    }

    [Fact]
    public async Task Equal_sort_values_keep_most_recently_changed_first()
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx,
            P("m-old", "Old", "1", p => { p.ThreatScore = 50; p.CreatedAt = Now.AddDays(-20); }),
            P("z-new", "New", "2", p => { p.ThreatScore = 50; p.CreatedAt = Now.AddDays(-30); p.ModifiedAt = Now.AddDays(-1); }),
            P("a-mid", "Mid", "3", p => { p.ThreatScore = 50; p.CreatedAt = Now.AddDays(-10); }));
        var svc = Build(ctx);

        var page = await svc.GetPageAsync(Q(), Leader());
        var export = await svc.GetExportAsync(Q(), Leader());

        Assert.Equal(["z-new", "a-mid", "m-old"], page.Items.Select(r => r.Id));
        Assert.Equal(["z-new", "a-mid", "m-old"], export.Select(r => r.Id));
    }

    [Fact]
    public async Task Partner_keeper_filter_is_ignored()
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx, P("k", "Kept", "1", p => p.KeeperId = "x"), P("u", "Unkept", "2"));
        await using (var db = ctx.NewContext())
        {
            db.PartnerShares.Add(new PartnerShare { EntityType = nameof(Person), EntityId = "k", Agency = PartnerAgency.Parlament });
            db.PartnerShares.Add(new PartnerShare { EntityType = nameof(Person), EntityId = "u", Agency = PartnerAgency.Parlament });
            await db.SaveChangesAsync();
        }
        var scope = ViewerScope.From(ClaimsPrincipalBuilder.Agent("partner").WithRank(Rank.Trainee)
            .AsPartner(PartnerAgency.Parlament, PartnerRank.Member).Build());
        var svc = Build(ctx);

        var without = await svc.GetPageAsync(Q(), scope);
        var unkept = await svc.GetPageAsync(Q() with { Keeper = KeeperFilter.Unkept }, scope);

        Assert.Equal(2, without.Total);
        Assert.Equal(without.Total, unkept.Total);
    }
}
