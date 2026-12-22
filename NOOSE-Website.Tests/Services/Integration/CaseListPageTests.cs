using NOOSE_Website.Data.Entities.Cases;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Lists;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Server-side page and export of the case list.</summary>
public sealed class CaseListPageTests
{
    private static readonly DateTime Now = DateTime.UtcNow;

    private static CaseService Build(SqliteTestContext ctx)
    {
        var recency = Substitute.For<IRecencyService>();
        recency.GetSettingsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new RecencySettings(30, 90, false));
        return new CaseService(ctx.Factory, Substitute.For<ICaseNumberService>(),
            Substitute.For<IProfileSuggestionService>(), Substitute.For<INotificationService>(), recency,
            new SapGrantService(ctx.Factory));
    }

    private static ViewerScope Leader() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("lead").WithRank(Rank.Director).Build());

    private static ViewerScope Supervisor() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("sup").WithRank(Rank.Trainee).AsTeamLead().Build());

    private static ViewerScope Junior() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("junior").WithRank(Rank.Trainee).Build());

    private static ViewerScope Hrb() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("hrb").WithRank(Rank.Trainee).AsHrb().Build());

    private static ViewerScope Partner() => ViewerScope.From(ClaimsPrincipalBuilder.Agent("partner").WithRank(Rank.Trainee)
        .AsPartner(PartnerAgency.Parlament, PartnerRank.Member).Build());

    private static CaseListQuery Q(int page = 0, int size = 50, string? search = null, params ListSort[] sorts)
        => new(new ListRequest(page, size, sorts, search), ArchiveFilter.Active, null, null, null);

    private static async Task Seed(SqliteTestContext ctx, params Case[] cases)
    {
        await using var db = ctx.NewContext();
        db.Cases.AddRange(cases);
        await db.SaveChangesAsync();
    }

    private static Case C(string id, string title, string caseNo, Action<Case>? configure = null)
        => NOOSE_Website.Tests.Infrastructure.Seed.Case(id, title, c =>
        {
            c.CaseNumber = caseNo;
            c.CreatedAt = Now.AddDays(-1);
            configure?.Invoke(c);
        });

    private static Case[] Mixed() =>
    [
        C("c1", "Alpha", "FIB-V-1", c => { c.Type = "Mord"; c.Status = CaseStatus.Open; c.Classification = Classification.SuspicionCase; c.CreatedAt = Now.AddDays(-100); }),
        C("c2", "Bravo", "FIB-V-3", c => { c.Type = "Raub"; c.Status = CaseStatus.InProcessing; c.Classification = Classification.ReviewCase; c.SecrecyLevel = DocumentClassification.Leadership; c.CreatedAt = Now.AddDays(-40); }),
        C("c3", "Charlie", "FIB-V-2", c => { c.Status = CaseStatus.Completed; c.Classification = Classification.SecuredStateThreatening; }),
        C("c4", "Delta", "FIB-V-5", c => { c.SecrecyLevel = DocumentClassification.Tru; c.ModifiedAt = Now.AddDays(-3); }),
        C("c5", "Echo", "FIB-V-4", c => { c.AgingDisabled = true; c.CreatedAt = Now.AddDays(-200); c.Type = "Betrug"; }),
        C("c6", "Foxtrot", "FIB-V-6", c => { c.SecrecyLevel = DocumentClassification.Hrb; }),
    ];

    [Fact]
    public async Task Page_returns_only_visible_cases_and_matching_total()
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx, Mixed());
        var svc = Build(ctx);

        var leader = await svc.GetPageAsync(Q(), Leader());
        var junior = await svc.GetPageAsync(Q(), Junior());
        var hrb = await svc.GetPageAsync(Q(), Hrb());

        Assert.Equal(6, leader.Total);
        Assert.Equal(3, junior.Total);
        Assert.Equal(["c1", "c3", "c5"], junior.Items.Select(r => r.Id).Order());
        Assert.All(junior.Items, r => Assert.Equal(DocumentClassification.None, r.SecrecyLevel));
        Assert.Equal(4, hrb.Total);
        Assert.Contains(hrb.Items, r => r.Id == "c6");
        Assert.DoesNotContain(hrb.Items, r => r.Id == "c4");
        Assert.Single((await svc.GetPageAsync(Q(0, 1), Junior())).Items);
        Assert.Equal(3, (await svc.GetPageAsync(Q(0, 1), Junior())).Total);
    }

    [Fact]
    public async Task Partner_page_and_total_exclude_unshared_and_ignore_nothing_else()
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx, Mixed());
        await using (var db = ctx.NewContext())
        {
            db.PartnerShares.Add(new PartnerShare { EntityType = nameof(Case), EntityId = "c1", Agency = PartnerAgency.Parlament });
            db.PartnerShares.Add(new PartnerShare { EntityType = nameof(Case), EntityId = "c2", Agency = PartnerAgency.Parlament });
            await db.SaveChangesAsync();
        }
        var svc = Build(ctx);

        var page = await svc.GetPageAsync(Q(), Partner());
        var byStatus = await svc.GetPageAsync(Q() with { Status = CaseStatus.Open }, Partner());

        Assert.Equal(1, page.Total);
        Assert.Equal("c1", Assert.Single(page.Items).Id);
        Assert.Equal(1, byStatus.Total);
        Assert.Equal(0, (await svc.GetPageAsync(Q() with { Status = CaseStatus.Completed }, Partner())).Total);
    }

    [Fact]
    public async Task Archive_filter_is_applied_before_paging()
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx, C("a", "A", "1"), C("b", "B", "2", c => c.IsArchived = true), C("c", "C", "3", c => c.IsArchived = true));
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
    public async Task Search_hits_title_case_number_and_type()
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx, Mixed());
        var svc = Build(ctx);

        Assert.Equal("c3", Assert.Single((await svc.GetPageAsync(Q(search: "harli"), Leader())).Items).Id);
        Assert.Equal("c5", Assert.Single((await svc.GetPageAsync(Q(search: "V-4"), Leader())).Items).Id);
        Assert.Equal("c2", Assert.Single((await svc.GetPageAsync(Q(search: "raub"), Leader())).Items).Id);
        Assert.DoesNotContain((await svc.GetPageAsync(Q(search: "Bravo"), Junior())).Items, r => r.Id == "c2");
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
        await Seed(ctx, C("a", "100% Real", "1"), C("b", "Other", "2"), C("c", "Under_score", "3"), C("d", "UnderXscore", "4"),
            C("e", "Back\\slash", "5"));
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

        Assert.Equal(["c2"], (await svc.GetPageAsync(Q() with { Status = CaseStatus.InProcessing }, leader)).Items.Select(r => r.Id));
        Assert.Equal(["c2"], (await svc.GetPageAsync(Q() with { Classification = Classification.ReviewCase }, leader)).Items.Select(r => r.Id));

        var stale = await svc.GetPageAsync(Q() with { Recency = RecencyLevel.Stale }, leader);
        Assert.Equal(["c1"], stale.Items.Select(r => r.Id));
        Assert.All(stale.Items, r => Assert.Equal(RecencyLevel.Stale, r.Level));
        var warning = await svc.GetPageAsync(Q() with { Recency = RecencyLevel.Warning }, leader);
        Assert.Equal(["c2"], warning.Items.Select(r => r.Id));
        var fresh = await svc.GetPageAsync(Q() with { Recency = RecencyLevel.Fresh }, leader);
        Assert.Equal(["c3", "c4", "c5", "c6"], fresh.Items.Select(r => r.Id).Order());
        Assert.All(fresh.Items, r => Assert.Equal(RecencyLevel.Fresh, r.Level));
    }

    [Fact]
    public async Task Recency_level_matches_the_in_memory_assessment()
    {
        using var ctx = new SqliteTestContext();
        var cases = new List<Case>();
        var i = 0;
        foreach (var days in new[] { 0, 29, 31, 89, 91, 400 })
        foreach (var exempt in new[] { false, true })
        foreach (var archived in new[] { false, true })
        {
            var n = i++;
            cases.Add(C($"r{n:00}", $"R{n}", $"C{n}", c => { c.CreatedAt = Now.AddDays(-days).AddHours(-1); c.AgingDisabled = exempt; c.IsArchived = archived; }));
        }
        await Seed(ctx, cases.ToArray());
        var svc = Build(ctx);
        var all = await svc.GetPageAsync(Q() with { Archive = ArchiveFilter.Including }, Leader());

        Assert.Equal(cases.Count, all.Total);
        foreach (var level in Enum.GetValues<RecencyLevel>())
        {
            var filtered = await svc.GetPageAsync(Q() with { Archive = ArchiveFilter.Including, Recency = level }, Leader());
            Assert.All(filtered.Items, r => Assert.Equal(level, r.Level));
            Assert.Equal(all.Items.Count(r => r.Level == level), filtered.Total);
        }
        Assert.All(all.Items, r =>
        {
            var c = cases.Single(x => x.Id == r.Id);
            var expected = RecencyAssessment.For(false, c.AgingDisabled, c.IsArchived, 30, 90, c.CreatedAt, DateTime.UtcNow);
            Assert.Equal(expected, r.Level);
        });
    }

    [Fact]
    public async Task Row_carries_what_the_page_shows()
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx, Mixed());

        var page = await Build(ctx).GetPageAsync(Q(), Leader());
        var c1 = page.Items.Single(r => r.Id == "c1");
        var c3 = page.Items.Single(r => r.Id == "c3");
        var c4 = page.Items.Single(r => r.Id == "c4");

        Assert.Equal("Mord", c1.Type);
        Assert.Equal("", c3.Type);
        Assert.Equal(DocumentClassification.Tru, c4.SecrecyLevel);
        Assert.Equal(DocumentClassification.Hrb, page.Items.Single(r => r.Id == "c6").SecrecyLevel);
        Assert.Equal(DocumentClassification.Leadership, page.Items.Single(r => r.Id == "c2").SecrecyLevel);
        Assert.Equal(DocumentClassification.None, c1.SecrecyLevel);
        Assert.Equal(Now.AddDays(-3), c4.Reference);
        Assert.Equal(CaseStatus.Completed, c3.Status);
        Assert.Equal(Classification.SecuredStateThreatening, c3.Classification);
    }

    private static object Key(CaseListRow r, string key) => key switch
    {
        "aktenzeichen" => r.CaseNumber,
        "titel" => r.Title,
        "typ" => r.Type,
        "status" => (int)r.Status,
        "einstufung" => (int)r.Classification,
        "verschluss" => (int)r.SecrecyLevel,
        "aktualitaet" => (int)r.Level,
        "zuletzt" => r.Reference,
        _ => throw new ArgumentOutOfRangeException(nameof(key)),
    };

    [Theory]
    [InlineData("aktenzeichen")]
    [InlineData("titel")]
    [InlineData("typ")]
    [InlineData("status")]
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

        Assert.Equal(["c3", "c6", "c4", "c2", "c1", "c5"], page.Items.Select(r => r.Id));
    }

    [Fact]
    public async Task Equal_sort_values_keep_most_recently_changed_first_then_id()
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx,
            C("m-old", "Old", "1", c => { c.Type = "X"; c.CreatedAt = Now.AddDays(-20); }),
            C("z-new", "New", "2", c => { c.Type = "X"; c.CreatedAt = Now.AddDays(-30); c.ModifiedAt = Now.AddDays(-1); }),
            C("a-mid", "Mid", "3", c => { c.Type = "X"; c.CreatedAt = Now.AddDays(-10); }),
            C("b-mid", "Mid2", "4", c => { c.Type = "X"; c.CreatedAt = Now.AddDays(-10); }));
        var svc = Build(ctx);
        var sort = new ListSort("typ", false);

        var page = await svc.GetPageAsync(Q(sorts: sort), Leader());
        var export = await svc.GetExportAsync(Q(sorts: sort), Leader());

        Assert.Equal(["z-new", "a-mid", "b-mid", "m-old"], page.Items.Select(r => r.Id));
        Assert.Equal(["z-new", "a-mid", "b-mid", "m-old"], export.Select(r => r.Id));
    }

    [Fact]
    public async Task Ties_never_repeat_across_pages()
    {
        using var ctx = new SqliteTestContext();
        var at = new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc);
        await Seed(ctx, Enumerable.Range(0, 30).Select(i => C($"t{i:00}", $"Same{i}", $"C{i}", c => c.CreatedAt = at)).ToArray());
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
        var sort = new ListSort("titel", true);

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
    public async Task Page_rows_equal_the_legacy_list()
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx, Mixed());
        var svc = Build(ctx);

        foreach (var scope in new[] { Leader(), Junior(), Hrb() })
        {
            var legacy = (await svc.GetListAsync(scope)).Select(c => c.Id).Order().ToList();
            var page = await svc.GetPageAsync(Q(), scope);
            Assert.Equal(legacy, page.Items.Select(r => r.Id).Order().ToList());
        }
    }
}
