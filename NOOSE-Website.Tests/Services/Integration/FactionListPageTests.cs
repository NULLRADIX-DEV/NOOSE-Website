using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Lists;
using NOOSE_Website.Services.Public;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Server-side page and export of the faction list.</summary>
public sealed class FactionListPageTests
{
    private static readonly DateTime Now = DateTime.UtcNow;

    private static FactionService Build(SqliteTestContext ctx)
    {
        var recency = Substitute.For<IRecencyService>();
        recency.GetSettingsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new RecencySettings(30, 90, false));
        return new FactionService(ctx.Factory, Substitute.For<ICaseNumberService>(),
            Substitute.For<IProfileSuggestionService>(), Substitute.For<IPersonService>(),
            Substitute.For<IFactionPhotoStorageService>(), Substitute.For<IThreatScoreService>(),
            Substitute.For<INotificationService>(), Substitute.For<IPublicFactionProfileService>(), recency, Substitute.For<IDrugRouteService>(),
            new SapGrantService(ctx.Factory));
    }

    private static ViewerScope Leader() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("lead").WithRank(Rank.Director).Build());

    private static ViewerScope Supervisor() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("sup").WithRank(Rank.Trainee).AsTeamLead().Build());

    private static ViewerScope Junior() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("junior").WithRank(Rank.Trainee).Build());

    private static ViewerScope Partner() => ViewerScope.From(ClaimsPrincipalBuilder.Agent("partner").WithRank(Rank.Trainee)
        .AsPartner(PartnerAgency.Parlament, PartnerRank.Member).Build());

    private static FactionListQuery Q(int page = 0, int size = 50, string? search = null, params ListSort[] sorts)
        => new(new ListRequest(page, size, sorts, search), ArchiveFilter.Active, null, null, false);

    private static async Task Seed(SqliteTestContext ctx, params Faction[] factions)
    {
        await using var db = ctx.NewContext();
        db.Factions.AddRange(factions);
        await db.SaveChangesAsync();
    }

    private static Faction F(string id, string name, string caseNo, Action<Faction>? configure = null)
        => NOOSE_Website.Tests.Infrastructure.Seed.Faction(id, name, f =>
        {
            f.CaseNumber = caseNo;
            f.CreatedAt = Now.AddDays(-1);
            configure?.Invoke(f);
        });

    private static Faction[] Mixed() =>
    [
        F("f1", "Alpha", "FIB-F-1", f => { f.Kind = "Gang"; f.Classification = Classification.SuspicionCase; f.ThreatScore = 40; f.CreatedAt = Now.AddDays(-100); }),
        F("f2", "Bravo", "FIB-F-3", f => { f.Kind = "Konzern"; f.Classification = Classification.ReviewCase; f.SecrecyLevel = DocumentClassification.Leadership; f.ThreatScore = 90; f.IsBadFaction = true; f.CreatedAt = Now.AddDays(-40); }),
        F("f3", "Charlie", "FIB-F-2", f => { f.Classification = Classification.SecuredStateThreatening; f.IsStateFaction = true; f.ThreatScore = 70; f.CreatedAt = Now.AddDays(-200); }),
        F("f4", "Delta", "FIB-F-5", f => { f.SecrecyLevel = DocumentClassification.Tru; f.ThreatScore = 10; f.ModifiedAt = Now.AddDays(-3); f.IsBadFaction = true; }),
        F("f5", "Echo", "FIB-F-4", f => { f.AgingDisabled = true; f.Kind = "Mafia"; f.CreatedAt = Now.AddDays(-200); }),
    ];

    [Fact]
    public async Task Page_returns_only_visible_factions_and_matching_total()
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
        Assert.Single((await svc.GetPageAsync(Q(0, 1), Junior())).Items);
    }

    [Fact]
    public async Task Partner_page_and_total_exclude_unshared()
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx, Mixed());
        await using (var db = ctx.NewContext())
        {
            db.PartnerShares.Add(new PartnerShare { EntityType = nameof(Faction), EntityId = "f1", Agency = PartnerAgency.Parlament });
            db.PartnerShares.Add(new PartnerShare { EntityType = nameof(Faction), EntityId = "f2", Agency = PartnerAgency.Parlament });
            await db.SaveChangesAsync();
        }
        var svc = Build(ctx);

        var page = await svc.GetPageAsync(Q(), Partner());
        var filtered = await svc.GetPageAsync(Q() with { BadFactionsOnly = true }, Partner());

        Assert.Equal(1, page.Total);
        Assert.Equal("f1", Assert.Single(page.Items).Id);
        Assert.Equal(0, filtered.Total);
    }

    [Fact]
    public async Task Archive_filter_is_applied_before_paging()
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx, F("a", "A", "1"), F("b", "B", "2", f => f.IsArchived = true), F("c", "C", "3", f => f.IsArchived = true));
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
    public async Task Search_hits_name_case_number_and_kind()
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx, Mixed());
        var svc = Build(ctx);

        Assert.Equal("f3", Assert.Single((await svc.GetPageAsync(Q(search: "harli"), Leader())).Items).Id);
        Assert.Equal("f5", Assert.Single((await svc.GetPageAsync(Q(search: "F-4"), Leader())).Items).Id);
        Assert.Equal("f2", Assert.Single((await svc.GetPageAsync(Q(search: "konz"), Leader())).Items).Id);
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
        await Seed(ctx, F("a", "100% Real", "1"), F("b", "Other", "2"), F("c", "Under_score", "3"), F("d", "UnderXscore", "4"),
            F("e", "Back\\slash", "5"));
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
        Assert.Equal(["f2"], cls.Items.Select(r => r.Id));

        var bad = await svc.GetPageAsync(Q() with { BadFactionsOnly = true }, leader);
        Assert.Equal(["f2", "f4"], bad.Items.Select(r => r.Id).Order());

        var stale = await svc.GetPageAsync(Q() with { Recency = RecencyLevel.Stale }, leader);
        Assert.Equal(["f1"], stale.Items.Select(r => r.Id));
        Assert.All(stale.Items, r => Assert.Equal(RecencyLevel.Stale, r.Level));
        var warning = await svc.GetPageAsync(Q() with { Recency = RecencyLevel.Warning }, leader);
        Assert.Equal(["f2"], warning.Items.Select(r => r.Id));
        Assert.All(warning.Items, r => Assert.Equal(RecencyLevel.Warning, r.Level));
        var fresh = await svc.GetPageAsync(Q() with { Recency = RecencyLevel.Fresh }, leader);
        Assert.Equal(["f3", "f4", "f5"], fresh.Items.Select(r => r.Id).Order());
        Assert.All(fresh.Items, r => Assert.Equal(RecencyLevel.Fresh, r.Level));
    }

    [Fact]
    public async Task Row_carries_what_the_page_shows()
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx, Mixed());
        await using (var db = ctx.NewContext())
        {
            db.Set<FactionPhoto>().AddRange(
                new FactionPhoto { Id = "ph1", FactionId = "f1", FileNameSaved = "a", CreatedAt = Now },
                new FactionPhoto { Id = "ph2", FactionId = "f1", FileNameSaved = "b", CreatedAt = Now, IsTitleImage = true });
            await db.SaveChangesAsync();
        }

        var page = await Build(ctx).GetPageAsync(Q(), Leader());
        var f1 = page.Items.Single(r => r.Id == "f1");
        var f2 = page.Items.Single(r => r.Id == "f2");
        var f3 = page.Items.Single(r => r.Id == "f3");
        var f4 = page.Items.Single(r => r.Id == "f4");

        Assert.Equal("ph2", f1.TitleImagePhotoId);
        Assert.Null(f2.TitleImagePhotoId);
        Assert.Equal("—", f3.Kind);
        Assert.Null(f3.ThreatScore);
        Assert.Equal(HazardLevelLogic.From(70), f3.Hazard);
        Assert.Equal(DocumentClassification.Leadership, f2.SecrecyLevel);
        Assert.Equal(DocumentClassification.Tru, f4.SecrecyLevel);
        Assert.Equal(RecencyLevel.Warning, f2.Level);
        Assert.Equal(FactionRecencyFacet.Members, f1.OldestFacet);
    }

    [Fact]
    public async Task MemberCount_counts_only_visible_people()
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx, F("fa", "Alpha", "1"), F("fb", "Bravo", "2"));
        await using (var db = ctx.NewContext())
        {
            db.People.AddRange(
                NOOSE_Website.Tests.Infrastructure.Seed.Person("pa", "Open"),
                NOOSE_Website.Tests.Infrastructure.Seed.Person("pb", "Open2"),
                NOOSE_Website.Tests.Infrastructure.Seed.Person("pc", "Secret", p => p.SecrecyLevel = DocumentClassification.Leadership),
                NOOSE_Website.Tests.Infrastructure.Seed.Person("pd", "Gone", p => { p.IsDeleted = true; }));
            await db.SaveChangesAsync();
            db.FactionMembers.AddRange(
                new FactionMember { Id = "m1", FactionId = "fa", PersonId = "pa" },
                new FactionMember { Id = "m2", FactionId = "fa", PersonId = "pc" },
                new FactionMember { Id = "m3", FactionId = "fa", PersonId = "pd" },
                new FactionMember { Id = "m4", FactionId = "fb", PersonId = "pb" });
            await db.SaveChangesAsync();
        }
        var svc = Build(ctx);

        var leader = (await svc.GetPageAsync(Q(), Leader())).Items.ToDictionary(r => r.Id, r => r.MemberCount);
        var junior = (await svc.GetPageAsync(Q(), Junior())).Items.ToDictionary(r => r.Id, r => r.MemberCount);

        Assert.Equal(2, leader["fa"]);
        Assert.Equal(1, junior["fa"]);
        Assert.Equal(1, leader["fb"]);
        var byMembers = await svc.GetPageAsync(Q(sorts: new ListSort("mitglieder", true)), Leader());
        Assert.Equal(["fa", "fb"], byMembers.Items.Select(r => r.Id));
    }

    [Fact]
    public async Task Partner_member_count_is_zero()
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx, F("fa", "Alpha", "1"));
        await using (var db = ctx.NewContext())
        {
            db.People.Add(NOOSE_Website.Tests.Infrastructure.Seed.Person("pa", "Open"));
            db.PartnerShares.Add(new PartnerShare { EntityType = nameof(Faction), EntityId = "fa", Agency = PartnerAgency.Parlament });
            db.PartnerShares.Add(new PartnerShare { EntityType = nameof(Person), EntityId = "pa", Agency = PartnerAgency.Parlament });
            await db.SaveChangesAsync();
            db.FactionMembers.Add(new FactionMember { Id = "m1", FactionId = "fa", PersonId = "pa" });
            await db.SaveChangesAsync();
        }

        var page = await Build(ctx).GetPageAsync(Q(), Partner());

        Assert.Equal(0, Assert.Single(page.Items).MemberCount);
    }

    public static IEnumerable<object?[]> StampMatrix()
    {
        var created = new DateTime(2026, 1, 10, 0, 0, 0, DateTimeKind.Utc);
        DateTime?[] options = [null, created.AddDays(-5), created.AddDays(5), created.AddDays(30)];
        foreach (var m in options)
        foreach (var s in options)
        foreach (var a in options)
        foreach (var d in options)
        {
            yield return new object?[] { m, s, a, d };
        }
    }

    [Fact]
    public async Task Recency_parity_with_FactionRecency()
    {
        using var ctx = new SqliteTestContext();
        var created = new DateTime(2026, 1, 10, 0, 0, 0, DateTimeKind.Utc);
        var rows = StampMatrix().Select((x, i) => F($"r{i:000}", $"R{i}", $"C{i}", f =>
        {
            f.CreatedAt = created;
            f.MembersRefreshedAt = x[0] as DateTime?;
            f.StockRefreshedAt = x[1] as DateTime?;
            f.ActivitiesRefreshedAt = x[2] as DateTime?;
            f.DocsRefreshedAt = x[3] as DateTime?;
        })).ToArray();
        await Seed(ctx, rows);
        var svc = Build(ctx);

        foreach (var scope in new[] { Leader(), Partner() })
        {
            if (scope.IsPartner)
            {
                await using var db = ctx.NewContext();
                db.PartnerShares.AddRange(rows.Select(r => new PartnerShare { EntityType = nameof(Faction), EntityId = r.Id, Agency = PartnerAgency.Parlament }));
                await db.SaveChangesAsync();
            }
            var includeDocs = !scope.IsPartner;
            var expected = rows.ToDictionary(r => r.Id, r => (FactionRecency.Reference(r, includeDocs), FactionRecency.Oldest(r, includeDocs)));
            var got = await svc.GetPageAsync(Q(0, 200, sorts: new ListSort("aeltesterstand", false)), scope);

            Assert.Equal(rows.Length, got.Total);
            Assert.All(got.Items, r => Assert.Equal(expected[r.Id], (r.Reference, r.OldestFacet)));
            var keys = got.Items.Select(r => r.Reference).ToList();
            Assert.Equal(keys.Order().ToList(), keys);
            var page2 = await svc.GetPageAsync(Q(1, 200, sorts: new ListSort("aeltesterstand", false)), scope);
            Assert.Equal(rows.Length, got.Items.Count + page2.Items.Count);
            Assert.True(got.Items[^1].Reference <= page2.Items[0].Reference);
        }
    }

    private static object Key(FactionListRow r, string key) => key switch
    {
        "aktenzeichen" => r.CaseNumber,
        "name" => r.Name,
        "art" => r.Kind,
        "mitglieder" => r.MemberCount,
        "einstufung" => (int)r.Classification,
        "gefaehrdung" => r.ThreatScore ?? -1,
        "verschluss" => (int)r.SecrecyLevel,
        "aktualitaet" => (int)r.Level,
        "aeltesterstand" => r.Reference,
        _ => throw new ArgumentOutOfRangeException(nameof(key)),
    };

    [Theory]
    [InlineData("aktenzeichen")]
    [InlineData("name")]
    [InlineData("art")]
    [InlineData("mitglieder")]
    [InlineData("einstufung")]
    [InlineData("gefaehrdung")]
    [InlineData("verschluss")]
    [InlineData("aktualitaet")]
    [InlineData("aeltesterstand")]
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
            var ordered = (desc ? keys.OrderByDescending(k => k, Comparer<object>.Create(Compare)) : keys.OrderBy(k => k, Comparer<object>.Create(Compare))).ToList();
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
    public async Task Default_order_is_most_recently_changed_first()
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx, Mixed());

        var page = await Build(ctx).GetPageAsync(Q(), Leader());

        Assert.Equal(["f4", "f2", "f1", "f3", "f5"], page.Items.Select(r => r.Id));
    }

    [Fact]
    public async Task Ties_never_repeat_across_pages()
    {
        using var ctx = new SqliteTestContext();
        var at = new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc);
        await Seed(ctx, Enumerable.Range(0, 30).Select(i => F($"t{i:00}", $"Same{i}", $"C{i}", f => f.CreatedAt = at)).ToArray());
        var svc = Build(ctx);

        var ids = new List<string>();
        for (var page = 0; page < 5; page++)
        {
            ids.AddRange((await svc.GetPageAsync(Q(page, 7, sorts: new ListSort("aeltesterstand", true)), Leader())).Items.Select(r => r.Id));
        }

        Assert.Equal(30, ids.Count);
        Assert.Equal(30, ids.Distinct().Count());
    }

    [Fact]
    public async Task Equal_sort_values_keep_most_recently_changed_first()
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx,
            F("m-old", "Old", "1", f => { f.ThreatScore = 50; f.CreatedAt = Now.AddDays(-20); }),
            F("z-new", "New", "2", f => { f.ThreatScore = 50; f.CreatedAt = Now.AddDays(-30); f.ModifiedAt = Now.AddDays(-1); }),
            F("a-mid", "Mid", "3", f => { f.ThreatScore = 50; f.CreatedAt = Now.AddDays(-10); }));
        var svc = Build(ctx);
        var sort = new ListSort("gefaehrdung", true);

        var page = await svc.GetPageAsync(Q(sorts: sort), Leader());
        var export = await svc.GetExportAsync(Q(sorts: sort), Leader());

        Assert.Equal(["z-new", "a-mid", "m-old"], page.Items.Select(r => r.Id));
        Assert.Equal(["z-new", "a-mid", "m-old"], export.Select(r => r.Id));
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
}
