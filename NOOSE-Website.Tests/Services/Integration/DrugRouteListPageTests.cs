using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.DrugRoutes;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Lists;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Server-side page and export of the drug route list, held against the old list pipeline.</summary>
public sealed class DrugRouteListPageTests
{
    private static readonly DateTime Now = new(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc);

    private static DrugRouteService Build(SqliteTestContext ctx)
        => new(ctx.Factory, Substitute.For<ICaseNumberService>(), Substitute.For<IPersonService>(),
            Substitute.For<IThreatScoreService>(), Substitute.For<INotificationService>(),
            Substitute.For<IDrugRoutePhotoStorageService>());

    private static ViewerScope Agent2() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("a2").WithRank(Rank.SpecialAgent).Build());

    private static ViewerScope Leader() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("lead").WithRank(Rank.Director).Build());

    private static ViewerScope Partner() => ViewerScope.From(ClaimsPrincipalBuilder.Agent("partner").WithRank(Rank.Trainee)
        .AsPartner(PartnerAgency.Parlament, PartnerRank.Member).Build());

    private static ViewerScope Supervisor() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("sup").WithRank(Rank.Director).AsTeamLead().Build());

    public static TheoryData<string, ArchiveFilter> Roles()
    {
        var data = new TheoryData<string, ArchiveFilter>();
        foreach (var role in new[] { "agent2", "leader", "partner", "supervisor" })
        foreach (var archive in new[] { ArchiveFilter.Active, ArchiveFilter.Including, ArchiveFilter.Only })
        {
            data.Add(role, archive);
        }
        return data;
    }

    private static ViewerScope ScopeOf(string role) => role switch
    {
        "agent2" => Agent2(),
        "leader" => Leader(),
        "partner" => Partner(),
        _ => Supervisor(),
    };

    private static DrugRouteListQuery Q(int page = 0, int size = 50, string? search = null,
        ArchiveFilter archive = ArchiveFilter.Active, params ListSort[] sorts)
        => new(new ListRequest(page, size, sorts, search), archive);

    private static DrugRoute R(string id, string designation, string caseNo, Action<DrugRoute>? configure = null)
    {
        var r = new DrugRoute { Id = id, Designation = designation, CaseNumber = caseNo, CreatedAt = Now.AddDays(-1) };
        configure?.Invoke(r);
        return r;
    }

    private static DrugRouteStation S(string id, string routeId, int order)
        => new() { Id = id, DrugRouteId = routeId, Location = "Ort " + id, SortOrder = order, CreatedAt = Now };

    private static DrugRoutePhoto P(string id, string routeId, bool title = false, int ageDays = 0)
        => new() { Id = id, DrugRouteId = routeId, FileNameSaved = id, CreatedAt = Now.AddDays(-ageDays), IsTitleImage = title };

    /// <summary>Open, classified, TRU, archived and orphaned routes with open, classified and deleted factions.</summary>
    private static async Task SeedMixed(SqliteTestContext ctx)
    {
        await using var db = ctx.NewContext();
        db.Factions.AddRange(
            Seed.Faction("fa", "Ballas"),
            Seed.Faction("fb", "Vagos", f => f.IsClassified = true),
            Seed.Faction("fc", "Families", f => { f.IsClassified = true; f.IsTRUClassified = true; }),
            Seed.Faction("fd", "Gone", f => f.IsDeleted = true));
        await db.SaveChangesAsync();
        db.DrugRoutes.AddRange(
            R("r1", "Nord", "FIB-DR-1", r => { r.Substance = "Koks"; r.FactionId = "fa"; r.Classification = Classification.SuspicionCase; r.CreatedAt = Now.AddDays(-10); }),
            R("r2", "Sued", "FIB-DR-3", r => { r.Substance = "koks"; r.FactionId = "fb"; r.CreatedAt = Now.AddDays(-20); r.ModifiedAt = Now.AddDays(-2); }),
            R("r3", "Ost", "FIB-DR-2", r => { r.Substance = "Koks"; r.FactionId = "fa"; r.IsClassified = true; r.CreatedAt = Now.AddDays(-30); }),
            R("r4", "West", "FIB-DR-5", r => { r.Substance = "Meth"; r.IsClassified = true; r.IsTRUClassified = true; r.CreatedAt = Now.AddDays(-40); }),
            R("r5", "Zentral", "FIB-DR-4", r => { r.IsArchived = true; r.FactionId = "fd"; r.CreatedAt = Now.AddDays(-50); }),
            R("r6", "Nebel", "FIB-DR-6", r => { r.Substance = "Koks  "; r.FactionId = "fc"; r.Classification = Classification.ReviewCase; r.CreatedAt = Now.AddDays(-60); }),
            R("r7", "Hafen", "FIB-DR-7", r => { r.Substance = "Gras"; r.CreatedAt = Now.AddDays(-70); }));
        await db.SaveChangesAsync();
        db.DrugRouteStations.AddRange(S("s1", "r1", 1), S("s2", "r1", 2), S("s3", "r2", 1), S("s4", "r2", 2), S("s5", "r3", 1),
            S("s6", "r6", 1), S("s7", "r7", 1));
        db.DrugRoutePhotos.AddRange(P("p1", "r1", true, 2), P("p2", "r1", false, 5), P("p3", "r2", true), P("p4", "r6", true),
            P("p5", "r7", true));
        db.PartnerShares.AddRange(
            new PartnerShare { EntityType = nameof(DrugRoute), EntityId = "r1", Agency = PartnerAgency.Parlament, IncludesChildren = true },
            new PartnerShare { EntityType = nameof(DrugRoute), EntityId = "r2", Agency = PartnerAgency.Parlament },
            new PartnerShare { EntityType = nameof(DrugRouteStation), EntityId = "s4", Agency = PartnerAgency.Parlament },
            new PartnerShare { EntityType = nameof(DrugRoutePhoto), EntityId = "p4", Agency = PartnerAgency.Parlament },
            new PartnerShare { EntityType = nameof(DrugRoute), EntityId = "r3", Agency = PartnerAgency.Parlament, IncludesChildren = true },
            new PartnerShare { EntityType = nameof(DrugRoute), EntityId = "r6", Agency = PartnerAgency.Parlament },
            new PartnerShare { EntityType = nameof(DrugRoute), EntityId = "r7", Agency = PartnerAgency.LSPD });
        await db.SaveChangesAsync();
    }

    private sealed record Shown(string Id, string CaseNumber, string Designation, string? Substance, string Group,
        string? FactionId, string? FactionName, int Stations, string? Title, Classification Classification,
        bool IsClassified, DocumentClassification Secrecy, DateTime Reference, bool IsArchived);

    /// <summary>What the page showed before paging: the full list, masked the way the old page did.</summary>
    private static async Task<List<Shown>> Today(DrugRouteService svc, ViewerScope scope, ArchiveFilter archive)
    {
        var routes = await svc.GetListAsync(scope, archive);
        var group = DrugRouteRules.SubstanceGroups(routes.Select(r => r.Substance));
        return routes.Select(r =>
        {
            var factionVisible = r.Faction is { } f && !scope.IsPartner
                && RecordVisibility.IsVisible(scope, f.IsClassified, f.IsTRUClassified, f.IsHRBClassified);
            return new Shown(r.Id, r.CaseNumber, r.Designation, r.Substance, group(r.Substance), r.FactionId,
                factionVisible ? r.Faction!.Name : null, r.Stations.Count, RecordAvatar.ProfileId(r.Photos),
                r.Classification, r.IsClassified, r.SecrecyLevel, r.ModifiedAt ?? r.CreatedAt, r.IsArchived);
        }).ToList();
    }

    private static Shown Show(DrugRouteListRow r) => new(r.Id, r.CaseNumber, r.Designation, r.Substance, r.Group,
        r.FactionId, r.FactionName, r.StationCount, r.TitleImagePhotoId, r.Classification, r.IsClassified, r.SecrecyLevel,
        r.Reference, r.IsArchived);

    [Theory]
    [MemberData(nameof(Roles))]
    public async Task Export_matches_the_old_list_row_for_row(string role, ArchiveFilter archive)
    {
        using var ctx = new SqliteTestContext();
        await SeedMixed(ctx);
        var svc = Build(ctx);
        var scope = ScopeOf(role);

        var today = await Today(svc, scope, archive);
        var export = (await svc.GetExportAsync(Q(archive: archive), scope)).Select(Show).ToList();
        var page = await svc.GetPageAsync(Q(archive: archive), scope);

        Assert.Equal(today, export);
        Assert.Equal(today.Count, page.Total);
        Assert.Equal(today, page.Items.Select(Show).ToList());
    }

    [Theory]
    [MemberData(nameof(Roles))]
    public async Task Chained_pages_cover_the_old_id_set_and_total(string role, ArchiveFilter archive)
    {
        using var ctx = new SqliteTestContext();
        await SeedMixed(ctx);
        var svc = Build(ctx);
        var scope = ScopeOf(role);

        var today = (await svc.GetListAsync(scope, archive)).Select(r => r.Id).ToList();
        var chained = new List<string>();
        var total = -1;
        for (var p = 0; p < 10; p++)
        {
            var page = await svc.GetPageAsync(Q(p, 2, archive: archive), scope);
            total = page.Total;
            chained.AddRange(page.Items.Select(r => r.Id));
        }

        Assert.Equal(today, chained);
        Assert.Equal(today.Count, total);
    }

    [Fact]
    public async Task Role_totals_follow_the_secrecy_and_release_rules()
    {
        using var ctx = new SqliteTestContext();
        await SeedMixed(ctx);
        var svc = Build(ctx);

        Assert.Equal(6, (await svc.GetPageAsync(Q(), Leader())).Total);
        Assert.Equal(6, (await svc.GetPageAsync(Q(), Supervisor())).Total);
        Assert.Equal(["r1", "r2", "r6", "r7"], (await svc.GetPageAsync(Q(), Agent2())).Items.Select(r => r.Id).Order().ToList());
        var partner = await svc.GetPageAsync(Q(), Partner());
        Assert.Equal(["r1", "r2", "r6"], partner.Items.Select(r => r.Id).Order().ToList());
        Assert.Equal(3, partner.Total);
    }

    [Fact]
    public async Task Faction_name_is_masked_the_way_the_page_masks_it()
    {
        using var ctx = new SqliteTestContext();
        await SeedMixed(ctx);
        var svc = Build(ctx);

        var leader = (await svc.GetPageAsync(Q(archive: ArchiveFilter.Including), Leader())).Items.ToDictionary(r => r.Id);
        var agent = (await svc.GetPageAsync(Q(archive: ArchiveFilter.Including), Agent2())).Items.ToDictionary(r => r.Id);
        var partner = (await svc.GetPageAsync(Q(), Partner())).Items.ToDictionary(r => r.Id);

        Assert.Equal("Ballas", leader["r1"].FactionName);
        Assert.Equal("Vagos", leader["r2"].FactionName);
        Assert.Null(leader["r5"].FactionName);
        Assert.Equal("fd", leader["r5"].FactionId);
        Assert.Equal("Ballas", agent["r1"].FactionName);
        Assert.Null(agent["r2"].FactionName);
        Assert.Equal("fb", agent["r2"].FactionId);
        Assert.Null(agent["r7"].FactionId);
        Assert.All(partner.Values, r => Assert.Null(r.FactionName));
        Assert.Equal("fa", partner["r1"].FactionId);
    }

    [Fact]
    public async Task Partner_counts_and_title_image_only_the_released_children()
    {
        using var ctx = new SqliteTestContext();
        await SeedMixed(ctx);

        var rows = (await Build(ctx).GetPageAsync(Q(), Partner())).Items.ToDictionary(r => r.Id);

        Assert.Equal(2, rows["r1"].StationCount);
        Assert.Equal("p1", rows["r1"].TitleImagePhotoId);
        Assert.Equal(1, rows["r2"].StationCount);
        Assert.Null(rows["r2"].TitleImagePhotoId);
        Assert.Equal(0, rows["r6"].StationCount);
        Assert.Equal("p4", rows["r6"].TitleImagePhotoId);
        var leader = (await Build(ctx).GetPageAsync(Q(), Leader())).Items.ToDictionary(r => r.Id);
        Assert.Equal(2, leader["r2"].StationCount);
        Assert.Equal("p3", leader["r2"].TitleImagePhotoId);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Whole_release_by_rule_covers_every_child_like_the_old_list(bool unitRule)
    {
        using var ctx = new SqliteTestContext();
        await SeedMixed(ctx);
        await using (var db = ctx.NewContext())
        {
            if (unitRule)
            {
                db.PartnerUnits.Add(new PartnerUnit { Id = "u1", Agency = PartnerAgency.Parlament, Name = "Einheit" });
                db.PartnerUnitReleaseRules.Add(new PartnerUnitReleaseRule
                    { PartnerUnitId = "u1", EntityType = nameof(DrugRoute), Scope = PartnerRuleScope.All, IncludesChildren = true });
                await db.SaveChangesAsync();
                db.Users.Add(new NOOSE_Website.Data.Entities.Agent
                    { Id = "partner", UserName = "partner", Codename = "partner", PartnerAgency = PartnerAgency.Parlament, PartnerUnitId = "u1" });
            }
            else
            {
                db.PartnerReleaseRules.Add(new PartnerReleaseRule
                    { Agency = PartnerAgency.Parlament, EntityType = nameof(DrugRoute), Scope = PartnerRuleScope.All, IncludesChildren = true });
            }
            await db.SaveChangesAsync();
        }
        var svc = Build(ctx);
        var scope = Partner();

        var today = await Today(svc, scope, ArchiveFilter.Including);
        var export = (await svc.GetExportAsync(Q(archive: ArchiveFilter.Including), scope)).Select(Show).ToList();

        Assert.Equal(today, export);
        Assert.Equal(5, export.Count);
        Assert.Equal(2, export.Single(r => r.Id == "r2").Stations);
        Assert.Equal("p3", export.Single(r => r.Id == "r2").Title);
    }

    public enum Gap { RuleWithoutChildren, ShareForOtherAccount, UnitShare }

    [Theory]
    [InlineData(Gap.RuleWithoutChildren, 0)]
    [InlineData(Gap.ShareForOtherAccount, 0)]
    [InlineData(Gap.UnitShare, 2)]
    public async Task Partner_child_release_gaps_match_the_old_list(Gap gap, int expectedStations)
    {
        using var ctx = new SqliteTestContext();
        await using (var db = ctx.NewContext())
        {
            db.DrugRoutes.Add(R("g1", "Lücke", "FIB-DR-9", r => r.CreatedAt = Now.AddDays(-1)));
            await db.SaveChangesAsync();
            db.DrugRouteStations.AddRange(S("gs1", "g1", 1), S("gs2", "g1", 2));
            db.DrugRoutePhotos.Add(P("gp1", "g1", true));
            switch (gap)
            {
                case Gap.RuleWithoutChildren:
                    db.PartnerReleaseRules.Add(new PartnerReleaseRule
                        { Agency = PartnerAgency.Parlament, EntityType = nameof(DrugRoute), Scope = PartnerRuleScope.All, IncludesChildren = false });
                    break;
                case Gap.ShareForOtherAccount:
                    db.PartnerReleaseRules.Add(new PartnerReleaseRule
                        { Agency = PartnerAgency.Parlament, EntityType = nameof(DrugRoute), Scope = PartnerRuleScope.All, IncludesChildren = false });
                    db.PartnerShares.Add(new PartnerShare
                        { EntityType = nameof(DrugRoute), EntityId = "g1", Agency = PartnerAgency.Parlament, PartnerAgentId = "other", IncludesChildren = true });
                    break;
                default:
                    db.PartnerUnits.Add(new PartnerUnit { Id = "u1", Agency = PartnerAgency.Parlament, Name = "Einheit" });
                    await db.SaveChangesAsync();
                    db.PartnerUnitShares.Add(new PartnerUnitShare
                        { EntityType = nameof(DrugRoute), EntityId = "g1", PartnerUnitId = "u1", IncludesChildren = true });
                    db.Users.Add(new NOOSE_Website.Data.Entities.Agent
                        { Id = "partner", UserName = "partner", Codename = "partner", PartnerAgency = PartnerAgency.Parlament, PartnerUnitId = "u1" });
                    break;
            }
            await db.SaveChangesAsync();
        }
        var svc = Build(ctx);
        var scope = Partner();

        var today = await Today(svc, scope, ArchiveFilter.Including);
        var export = (await svc.GetExportAsync(Q(archive: ArchiveFilter.Including), scope)).Select(Show).ToList();

        Assert.Equal(today, export);
        var row = Assert.Single(export);
        Assert.Equal(expectedStations, row.Stations);
        Assert.Equal(expectedStations == 0 ? null : "gp1", row.Title);
    }

    [Fact]
    public async Task Search_hits_designation_number_substance_and_visible_faction()
    {
        using var ctx = new SqliteTestContext();
        await SeedMixed(ctx);
        var svc = Build(ctx);

        Assert.Equal(["r7"], (await svc.GetPageAsync(Q(search: "afen"), Agent2())).Items.Select(r => r.Id));
        Assert.Equal(["r7"], (await svc.GetPageAsync(Q(search: "DR-7"), Agent2())).Items.Select(r => r.Id));
        Assert.Equal(["r7"], (await svc.GetPageAsync(Q(search: "gras"), Agent2())).Items.Select(r => r.Id));
        Assert.Equal(["r1"], (await svc.GetPageAsync(Q(search: "ballas"), Agent2())).Items.Select(r => r.Id));
        Assert.Equal(["r2"], (await svc.GetPageAsync(Q(search: "vagos"), Leader())).Items.Select(r => r.Id));
        Assert.Equal(0, (await svc.GetPageAsync(Q(search: "vagos"), Agent2())).Total);
        Assert.Equal(0, (await svc.GetPageAsync(Q(search: "ballas"), Partner())).Total);
    }

    [Fact]
    public async Task Search_matches_what_the_old_quick_filter_matched()
    {
        using var ctx = new SqliteTestContext();
        await SeedMixed(ctx);
        var svc = Build(ctx);

        foreach (var scope in new[] { Agent2(), Leader(), Partner() })
        foreach (var text in new[] { "o", "ks", "FIB", "all", "gras", "zzz" })
        {
            var expected = (await Today(svc, scope, ArchiveFilter.Including))
                .Where(r => r.Designation.Contains(text, StringComparison.OrdinalIgnoreCase)
                    || r.CaseNumber.Contains(text, StringComparison.OrdinalIgnoreCase)
                    || (r.Substance?.Contains(text, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (r.FactionName?.Contains(text, StringComparison.OrdinalIgnoreCase) ?? false))
                .Select(r => r.Id).ToList();

            var page = await svc.GetPageAsync(Q(search: text, archive: ArchiveFilter.Including), scope);

            Assert.Equal(expected, page.Items.Select(r => r.Id).ToList());
            Assert.Equal(expected.Count, page.Total);
        }
    }

    [Fact]
    public async Task Search_is_literal_for_wildcards()
    {
        using var ctx = new SqliteTestContext();
        await using (var db = ctx.NewContext())
        {
            db.DrugRoutes.AddRange(R("a", "100% Real", "1"), R("b", "Other", "2"), R("c", "Under_score", "3"),
                R("d", "UnderXscore", "4"), R("e", @"Back\slash", "5"));
            await db.SaveChangesAsync();
        }
        var svc = Build(ctx);

        Assert.Equal("a", Assert.Single((await svc.GetPageAsync(Q(search: "%"), Leader())).Items).Id);
        Assert.Equal("c", Assert.Single((await svc.GetPageAsync(Q(search: "_"), Leader())).Items).Id);
        Assert.Equal("e", Assert.Single((await svc.GetPageAsync(Q(search: @"\"), Leader())).Items).Id);
    }

    [Fact]
    public async Task Group_heading_is_the_most_used_spelling_of_the_whole_visible_list()
    {
        using var ctx = new SqliteTestContext();
        await SeedMixed(ctx);

        var onePage = await Build(ctx).GetPageAsync(Q(1, 1, sorts: new ListSort("aktenzeichen", false)), Leader());

        Assert.Equal("FIB-DR-2", Assert.Single(onePage.Items).CaseNumber);
        Assert.Equal("Koks", onePage.Items[0].Group);
        var rows = (await Build(ctx).GetExportAsync(Q(), Leader())).ToDictionary(r => r.Id);
        Assert.Equal("Koks", rows["r2"].Group);
        Assert.Equal("Koks", rows["r6"].Group);
        Assert.Equal("Meth", rows["r4"].Group);
    }

    private static object Key(DrugRouteListRow r, string key) => key switch
    {
        "bezeichnung" => r.Designation,
        "aktenzeichen" => r.CaseNumber,
        "substanz" => r.Substance ?? "",
        "fraktion" => r.FactionName ?? "",
        "stationen" => r.StationCount,
        "einstufung" => (int)r.Classification,
        "verschluss" => r.IsClassified,
        "zuletzt" => r.Reference,
        _ => throw new ArgumentOutOfRangeException(nameof(key)),
    };

    private static int Compare(object? a, object? b) => a switch
    {
        string s => string.CompareOrdinal(s, (string)b!),
        int i => i.CompareTo((int)b!),
        bool x => x.CompareTo((bool)b!),
        DateTime d => d.CompareTo((DateTime)b!),
        _ => 0,
    };

    [Theory]
    [InlineData("bezeichnung")]
    [InlineData("aktenzeichen")]
    [InlineData("substanz")]
    [InlineData("fraktion")]
    [InlineData("stationen")]
    [InlineData("einstufung")]
    [InlineData("verschluss")]
    [InlineData("zuletzt")]
    public async Task Every_sort_key_sorts_and_unknown_key_throws(string key)
    {
        using var ctx = new SqliteTestContext();
        await SeedMixed(ctx);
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

    [Fact]
    public async Task Faction_sort_orders_by_the_name_the_viewer_sees()
    {
        using var ctx = new SqliteTestContext();
        await SeedMixed(ctx);

        var asc = (await Build(ctx).GetPageAsync(Q(sorts: new ListSort("fraktion", false)), Agent2())).Items;

        Assert.Equal("r1", asc[^1].Id);
        Assert.All(asc.Take(asc.Count - 1), r => Assert.Null(r.FactionName));
    }

    [Fact]
    public async Task Default_order_is_most_recently_changed_first()
    {
        using var ctx = new SqliteTestContext();
        await SeedMixed(ctx);

        var page = await Build(ctx).GetPageAsync(Q(), Leader());

        Assert.Equal(["r2", "r1", "r3", "r4", "r6", "r7"], page.Items.Select(r => r.Id));
    }

    [Fact]
    public async Task Equal_sort_values_keep_most_recently_changed_first()
    {
        using var ctx = new SqliteTestContext();
        await using (var db = ctx.NewContext())
        {
            db.DrugRoutes.AddRange(
                R("m-old", "Old", "1", r => { r.Substance = "Koks"; r.CreatedAt = Now.AddDays(-20); }),
                R("z-new", "New", "2", r => { r.Substance = "Koks"; r.CreatedAt = Now.AddDays(-30); r.ModifiedAt = Now.AddDays(-1); }),
                R("a-mid", "Mid", "3", r => { r.Substance = "Koks"; r.CreatedAt = Now.AddDays(-10); }));
            await db.SaveChangesAsync();
        }
        var svc = Build(ctx);
        var sort = new ListSort("substanz", true);

        var page = await svc.GetPageAsync(Q(sorts: sort), Leader());
        var export = await svc.GetExportAsync(Q(sorts: sort), Leader());

        Assert.Equal(["z-new", "a-mid", "m-old"], page.Items.Select(r => r.Id));
        Assert.Equal(["z-new", "a-mid", "m-old"], export.Select(r => r.Id));
    }

    [Fact]
    public async Task Ties_never_repeat_across_pages()
    {
        using var ctx = new SqliteTestContext();
        var at = new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc);
        await using (var db = ctx.NewContext())
        {
            db.DrugRoutes.AddRange(Enumerable.Range(0, 30).Select(i => R($"t{i:00}", $"Same{i}", $"C{i}", r => r.CreatedAt = at)));
            await db.SaveChangesAsync();
        }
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
    public async Task Row_carries_what_the_page_shows()
    {
        using var ctx = new SqliteTestContext();
        await SeedMixed(ctx);

        var rows = (await Build(ctx).GetPageAsync(Q(archive: ArchiveFilter.Including), Leader())).Items.ToDictionary(r => r.Id);

        Assert.Equal("p1", rows["r1"].TitleImagePhotoId);
        Assert.Equal(DocumentClassification.Leadership, rows["r3"].SecrecyLevel);
        Assert.Equal(DocumentClassification.Tru, rows["r4"].SecrecyLevel);
        Assert.True(rows["r5"].IsArchived);
        Assert.Equal(Classification.SuspicionCase, rows["r1"].Classification);
        Assert.Equal(Now.AddDays(-2), rows["r2"].Reference);
        Assert.Equal(DrugRouteRules.NoSubstance, rows["r5"].Group);
    }

    [Fact]
    public async Task Export_returns_all_filtered_rows_in_page_order()
    {
        using var ctx = new SqliteTestContext();
        await SeedMixed(ctx);
        var svc = Build(ctx);
        var sort = new ListSort("bezeichnung", true);

        var export = await svc.GetExportAsync(Q(0, 2, sorts: sort), Agent2());
        var chained = new List<string>();
        for (var page = 0; page < 3; page++)
        {
            chained.AddRange((await svc.GetPageAsync(Q(page, 2, sorts: sort), Agent2())).Items.Select(r => r.Id));
        }

        Assert.Equal(4, export.Count);
        Assert.Equal(chained, export.Select(r => r.Id));
    }
}
