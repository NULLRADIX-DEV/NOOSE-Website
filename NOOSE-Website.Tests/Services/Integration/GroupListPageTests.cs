using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Groups;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Lists;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Server-side page and export of the person group list.</summary>
public sealed class GroupListPageTests
{
    private static readonly DateTime Now = DateTime.UtcNow;

    private static PersonGroupService Build(SqliteTestContext ctx, bool agingDisabled = false)
    {
        var recency = Substitute.For<IRecencyService>();
        recency.GetSettingsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new RecencySettings(30, 90, agingDisabled));
        return new PersonGroupService(ctx.Factory, Substitute.For<ICaseNumberService>(),
            Substitute.For<IPersonService>(), Substitute.For<IThreatScoreService>(),
            Substitute.For<INotificationService>(), Substitute.For<IPersonGroupPhotoStorageService>(), recency,
            new SapGrantService(ctx.Factory));
    }

    private static ViewerScope Leader() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("lead").WithRank(Rank.Director).Build());

    private static ViewerScope Junior() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("junior").WithRank(Rank.Trainee).Build());

    private static ViewerScope Partner() => ViewerScope.From(ClaimsPrincipalBuilder.Agent("partner").WithRank(Rank.Trainee)
        .AsPartner(PartnerAgency.Parlament, PartnerRank.Member).Build());

    private static ViewerScope Supervisor() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("sup").WithRank(Rank.Trainee).AsTeamLead().Build());

    private static GroupListQuery Q(int page = 0, int size = 50, string? search = null, params ListSort[] sorts)
        => new(new ListRequest(page, size, sorts, search), ArchiveFilter.Active, null);

    private static async Task Seed(SqliteTestContext ctx, params PersonGroup[] groups)
    {
        await using var db = ctx.NewContext();
        db.PersonGroups.AddRange(groups);
        await db.SaveChangesAsync();
    }

    private static PersonGroup G(string id, string name, string caseNo, Action<PersonGroup>? configure = null)
    {
        var g = new PersonGroup { Id = id, Name = name, CaseNumber = caseNo, CreatedAt = Now.AddDays(-1) };
        configure?.Invoke(g);
        return g;
    }

    private static PersonGroup[] Mixed() =>
    [
        G("g1", "Alpha", "FIB-G-1", g => { g.Kind = GroupsKind.Grouping; g.Classification = Classification.SuspicionCase; g.CreatedAt = Now.AddDays(-100); }),
        G("g2", "Bravo", "FIB-G-3", g => { g.Kind = GroupsKind.Personality; g.Classification = Classification.ReviewCase; g.SecrecyLevel = DocumentClassification.Leadership; g.CreatedAt = Now.AddDays(-40); }),
        G("g3", "Charlie", "FIB-G-2", g => { g.Kind = GroupsKind.Grouping; g.Classification = Classification.SecuredStateThreatening; g.CreatedAt = Now.AddDays(-200); g.ModifiedAt = Now.AddDays(-5); }),
        G("g4", "Delta", "FIB-G-5", g => { g.Kind = GroupsKind.Personality; g.SecrecyLevel = DocumentClassification.Tru; g.ModifiedAt = Now.AddDays(-3); }),
        G("g5", "Echo", "FIB-G-4", g => { g.AgingDisabled = true; g.CreatedAt = Now.AddDays(-200); }),
    ];

    [Fact]
    public async Task Page_returns_only_visible_groups_and_matching_total()
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx, Mixed());
        var svc = Build(ctx);

        var leader = await svc.GetPageAsync(Q(), Leader());
        var junior = await svc.GetPageAsync(Q(), Junior());
        var supervisor = await svc.GetPageAsync(Q(), Supervisor());

        Assert.Equal(5, leader.Total);
        Assert.Equal(3, junior.Total);
        Assert.Equal(5, supervisor.Total);
        Assert.All(junior.Items, r => Assert.Equal(DocumentClassification.None, r.SecrecyLevel));
        Assert.Equal(junior.Total, junior.Items.Count);
        var firstPage = await svc.GetPageAsync(Q(0, 1), Junior());
        Assert.Single(firstPage.Items);
        Assert.Equal(3, firstPage.Total);
    }

    [Fact]
    public async Task Partner_page_and_total_exclude_unshared()
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx, Mixed());
        await using (var db = ctx.NewContext())
        {
            db.PartnerShares.Add(new PartnerShare { EntityType = nameof(PersonGroup), EntityId = "g1", Agency = PartnerAgency.Parlament });
            db.PartnerShares.Add(new PartnerShare { EntityType = nameof(PersonGroup), EntityId = "g2", Agency = PartnerAgency.Parlament });
            await db.SaveChangesAsync();
        }
        var svc = Build(ctx);

        var page = await svc.GetPageAsync(Q(), Partner());
        var kind = await svc.GetPageAsync(Q() with { Kind = GroupsKind.Grouping }, Partner());

        Assert.Equal(1, page.Total);
        Assert.Equal("g1", Assert.Single(page.Items).Id);
        Assert.Equal(1, kind.Total);
    }

    [Fact]
    public async Task Archive_filter_is_applied_before_paging()
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx, G("a", "A", "1"), G("b", "B", "2", g => g.IsArchived = true), G("c", "C", "3", g => g.IsArchived = true));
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
    public async Task Kind_filter_narrows_rows_and_total()
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx, Mixed());
        var svc = Build(ctx);

        var grouping = await svc.GetPageAsync(Q() with { Kind = GroupsKind.Grouping }, Leader());
        var personality = await svc.GetPageAsync(Q(0, 1) with { Kind = GroupsKind.Personality }, Leader());
        var juniorPersonality = await svc.GetPageAsync(Q() with { Kind = GroupsKind.Personality }, Junior());

        Assert.Equal(["g1", "g3", "g5"], grouping.Items.Select(r => r.Id).Order());
        Assert.All(grouping.Items, r => Assert.Equal(GroupsKind.Grouping, r.Kind));
        Assert.Equal(2, personality.Total);
        Assert.Single(personality.Items);
        Assert.Equal(0, juniorPersonality.Total);
    }

    [Fact]
    public async Task Search_hits_name_and_case_number()
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx, Mixed());
        var svc = Build(ctx);

        Assert.Equal("g3", Assert.Single((await svc.GetPageAsync(Q(search: "harli"), Leader())).Items).Id);
        Assert.Equal("g5", Assert.Single((await svc.GetPageAsync(Q(search: "G-4"), Leader())).Items).Id);
    }

    [Fact]
    public async Task Search_is_literal_for_wildcards()
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx, G("a", "100% Real", "1"), G("b", "Other", "2"), G("c", "Under_score", "3"), G("d", "UnderXscore", "4"),
            G("e", @"Back\slash", "5"));
        var svc = Build(ctx);

        Assert.Equal("a", Assert.Single((await svc.GetPageAsync(Q(search: "%"), Leader())).Items).Id);
        Assert.Equal("c", Assert.Single((await svc.GetPageAsync(Q(search: "_"), Leader())).Items).Id);
        Assert.Equal("e", Assert.Single((await svc.GetPageAsync(Q(search: @"\"), Leader())).Items).Id);
    }

    [Fact]
    public async Task Row_carries_what_the_page_shows()
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx, Mixed());
        await using (var db = ctx.NewContext())
        {
            db.Set<PersonGroupPhoto>().AddRange(
                new PersonGroupPhoto { Id = "ph1", PersonGroupId = "g1", FileNameSaved = "a", CreatedAt = Now },
                new PersonGroupPhoto { Id = "ph2", PersonGroupId = "g1", FileNameSaved = "b", CreatedAt = Now, IsTitleImage = true });
            await db.SaveChangesAsync();
        }

        var page = await Build(ctx).GetPageAsync(Q(), Leader());
        var g1 = page.Items.Single(r => r.Id == "g1");
        var g2 = page.Items.Single(r => r.Id == "g2");
        var g3 = page.Items.Single(r => r.Id == "g3");
        var g4 = page.Items.Single(r => r.Id == "g4");

        Assert.Equal("ph2", g1.TitleImagePhotoId);
        Assert.Null(g2.TitleImagePhotoId);
        Assert.Equal(GroupsKind.Personality, g2.Kind);
        Assert.Equal(DocumentClassification.Leadership, g2.SecrecyLevel);
        Assert.Equal(DocumentClassification.Tru, g4.SecrecyLevel);
        Assert.Equal(DocumentClassification.None, g1.SecrecyLevel);
        Assert.Equal(RecencyLevel.Warning, g2.Level);
        Assert.Equal(g3.Reference, Now.AddDays(-5), TimeSpan.FromSeconds(1));
        Assert.Equal(Classification.SecuredStateThreatening, g3.Classification);
    }

    [Fact]
    public async Task MemberCount_counts_only_visible_people()
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx, G("ga", "Alpha", "1"), G("gb", "Bravo", "2"));
        await using (var db = ctx.NewContext())
        {
            db.People.AddRange(
                NOOSE_Website.Tests.Infrastructure.Seed.Person("pa", "Open"),
                NOOSE_Website.Tests.Infrastructure.Seed.Person("pb", "Open2"),
                NOOSE_Website.Tests.Infrastructure.Seed.Person("pc", "Secret", p => p.SecrecyLevel = DocumentClassification.Leadership),
                NOOSE_Website.Tests.Infrastructure.Seed.Person("pd", "Gone", p => { p.IsDeleted = true; }));
            await db.SaveChangesAsync();
            db.PersonGroupMembers.AddRange(
                new PersonGroupMember { Id = "m1", PersonGroupId = "ga", PersonId = "pa" },
                new PersonGroupMember { Id = "m2", PersonGroupId = "ga", PersonId = "pc" },
                new PersonGroupMember { Id = "m3", PersonGroupId = "ga", PersonId = "pd" },
                new PersonGroupMember { Id = "m5", PersonGroupId = "ga", PersonId = "pb", IsDeleted = true },
                new PersonGroupMember { Id = "m4", PersonGroupId = "gb", PersonId = "pb" });
            await db.SaveChangesAsync();
        }
        var svc = Build(ctx);

        var leader = (await svc.GetPageAsync(Q(), Leader())).Items.ToDictionary(r => r.Id, r => r.MemberCount);
        var junior = (await svc.GetPageAsync(Q(), Junior())).Items.ToDictionary(r => r.Id, r => r.MemberCount);

        Assert.Equal(2, leader["ga"]);
        Assert.Equal(1, junior["ga"]);
        Assert.Equal(1, leader["gb"]);
        var byMembers = await svc.GetPageAsync(Q(sorts: new ListSort("mitglieder", true)), Leader());
        Assert.Equal(["ga", "gb"], byMembers.Items.Select(r => r.Id));
    }

    [Fact]
    public async Task MemberCount_matches_the_list_service_count()
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx, G("ga", "Alpha", "1"));
        await using (var db = ctx.NewContext())
        {
            db.People.AddRange(
                NOOSE_Website.Tests.Infrastructure.Seed.Person("pa", "Open"),
                NOOSE_Website.Tests.Infrastructure.Seed.Person("pc", "Secret", p => p.SecrecyLevel = DocumentClassification.Leadership),
                NOOSE_Website.Tests.Infrastructure.Seed.Person("pd", "Gone", p => p.IsDeleted = true));
            await db.SaveChangesAsync();
            db.PersonGroupMembers.AddRange(
                new PersonGroupMember { Id = "m1", PersonGroupId = "ga", PersonId = "pa" },
                new PersonGroupMember { Id = "m2", PersonGroupId = "ga", PersonId = "pc" },
                new PersonGroupMember { Id = "m3", PersonGroupId = "ga", PersonId = "pd" });
            await db.SaveChangesAsync();
        }
        var svc = Build(ctx);

        foreach (var scope in new[] { Leader(), Junior() })
        {
            var mayClassified = scope.MayClassifiedRead;
            var today = (await svc.GetListAsync(scope)).Single().Members
                .Count(m => m.Person is not null && (mayClassified || !m.Person.IsRestricted));
            Assert.Equal(today, (await svc.GetPageAsync(Q(), scope)).Items.Single().MemberCount);
        }
    }

    [Fact]
    public async Task Partner_member_count_is_zero()
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx, G("ga", "Alpha", "1"), G("other", "Zulu", "2", g => g.ModifiedAt = Now));
        await using (var db = ctx.NewContext())
        {
            db.People.Add(NOOSE_Website.Tests.Infrastructure.Seed.Person("pa", "Open"));
            db.PartnerShares.Add(new PartnerShare { EntityType = nameof(PersonGroup), EntityId = "ga", Agency = PartnerAgency.Parlament });
            db.PartnerShares.Add(new PartnerShare { EntityType = nameof(PersonGroup), EntityId = "other", Agency = PartnerAgency.Parlament });
            db.PartnerShares.Add(new PartnerShare { EntityType = nameof(Person), EntityId = "pa", Agency = PartnerAgency.Parlament });
            await db.SaveChangesAsync();
            db.PersonGroupMembers.Add(new PersonGroupMember { Id = "m1", PersonGroupId = "ga", PersonId = "pa" });
            await db.SaveChangesAsync();
        }

        var page = await Build(ctx).GetPageAsync(Q(), Partner());

        Assert.Equal(["other", "ga"], page.Items.Select(r => r.Id));
        Assert.All(page.Items, r => Assert.Equal(0, r.MemberCount));
        var byMembers = await Build(ctx).GetPageAsync(Q(sorts: new ListSort("mitglieder", true)), Partner());
        Assert.Equal(page.Items.Select(r => r.Id), byMembers.Items.Select(r => r.Id));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Level_matches_RecencyAssessment_for_every_row(bool settingsOff)
    {
        using var ctx = new SqliteTestContext();
        var days = new[] { 0, 29, 31, 89, 91, 400 };
        var rows = new List<PersonGroup>();
        foreach (var d in days)
        foreach (var off in new[] { false, true })
        foreach (var archived in new[] { false, true })
        {
            var id = $"r-{d}-{off}-{archived}";
            rows.Add(G(id, id, id, g => { g.CreatedAt = Now.AddDays(-d); g.AgingDisabled = off; g.IsArchived = archived; }));
        }
        await Seed(ctx, rows.ToArray());

        var page = await Build(ctx, settingsOff).GetPageAsync(Q(0, 200) with { Archive = ArchiveFilter.Including }, Leader());

        Assert.Equal(rows.Count, page.Total);
        var byId = rows.ToDictionary(r => r.Id);
        Assert.All(page.Items, r =>
        {
            var g = byId[r.Id];
            Assert.Equal(RecencyAssessment.For(settingsOff, g.AgingDisabled, g.IsArchived, 30, 90, g.CreatedAt, DateTime.UtcNow), r.Level);
        });
    }

    private static object Key(GroupListRow r, string key) => key switch
    {
        "aktenzeichen" => r.CaseNumber,
        "name" => r.Name,
        "kategorie" => (int)r.Kind,
        "mitglieder" => r.MemberCount,
        "einstufung" => (int)r.Classification,
        "verschluss" => (int)r.SecrecyLevel,
        "aktualitaet" => (int)r.Level,
        "zuletzt" => r.Reference,
        _ => throw new ArgumentOutOfRangeException(nameof(key)),
    };

    [Theory]
    [InlineData("aktenzeichen")]
    [InlineData("name")]
    [InlineData("kategorie")]
    [InlineData("mitglieder")]
    [InlineData("einstufung")]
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

        Assert.Equal(["g4", "g3", "g2", "g1", "g5"], page.Items.Select(r => r.Id));
    }

    [Fact]
    public async Task Ties_never_repeat_across_pages()
    {
        using var ctx = new SqliteTestContext();
        var at = new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc);
        await Seed(ctx, Enumerable.Range(0, 30).Select(i => G($"t{i:00}", $"Same{i}", $"C{i}", g => g.CreatedAt = at)).ToArray());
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
    public async Task Equal_sort_values_keep_most_recently_changed_first()
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx,
            G("m-old", "Old", "1", g => { g.Kind = GroupsKind.Personality; g.CreatedAt = Now.AddDays(-20); }),
            G("z-new", "New", "2", g => { g.Kind = GroupsKind.Personality; g.CreatedAt = Now.AddDays(-30); g.ModifiedAt = Now.AddDays(-1); }),
            G("a-mid", "Mid", "3", g => { g.Kind = GroupsKind.Personality; g.CreatedAt = Now.AddDays(-10); }));
        var svc = Build(ctx);
        var sort = new ListSort("kategorie", true);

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
