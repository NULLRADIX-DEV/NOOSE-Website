using NOOSE_Website.Data.Entities.Operations;
using NOOSE_Website.Data.Entities;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Lists;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Server-side page and export of the operation list.</summary>
public sealed class OperationListPageTests
{
    private static readonly DateTime Now = DateTime.UtcNow;

    private static OperationService Build(SqliteTestContext ctx, IMemoryCache? cache = null)
    {
        var recency = Substitute.For<IRecencyService>();
        recency.GetSettingsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new RecencySettings(30, 90, false));
        return new OperationService(ctx.Factory, Substitute.For<ICaseNumberService>(),
            Substitute.For<IProfileSuggestionService>(), Substitute.For<INotificationService>(), recency,
            cache ?? new MemoryCache(new MemoryCacheOptions()), new SapGrantService(ctx.Factory));
    }

    private static ViewerScope Leader() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("lead").WithRank(Rank.Director).Build());

    private static ViewerScope Junior() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("junior").WithRank(Rank.Trainee).Build());

    private static ViewerScope Hrb() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("hrb").WithRank(Rank.Trainee).AsHrb().Build());

    private static ViewerScope Partner() => ViewerScope.From(ClaimsPrincipalBuilder.Agent("partner").WithRank(Rank.Trainee)
        .AsPartner(PartnerAgency.Parlament, PartnerRank.Member).Build());

    private static OperationListQuery Q(int page = 0, int size = 50, string? search = null, params ListSort[] sorts)
        => new(new ListRequest(page, size, sorts, search), ArchiveFilter.Active, null, null, null);

    private static async Task Seed(SqliteTestContext ctx, params Operation[] operations)
    {
        await using var db = ctx.NewContext();
        db.Operations.AddRange(operations);
        await db.SaveChangesAsync();
    }

    private static Operation O(string id, string title, string caseNo, Action<Operation>? configure = null)
    {
        var o = new Operation { Id = id, Title = title, CaseNumber = caseNo, CreatedAt = Now.AddDays(-1) };
        configure?.Invoke(o);
        return o;
    }

    private static async Task Agents(SqliteTestContext ctx, params (string Op, string AgentId, string Codename, bool Lead, Action<Agent>? Configure)[] links)
    {
        await using var db = ctx.NewContext();
        foreach (var id in links.Select(l => l.AgentId).Distinct())
        {
            var l = links.First(x => x.AgentId == id);
            db.Users.Add(NOOSE_Website.Tests.Infrastructure.Seed.Agent(id, configure: a => { a.Codename = l.Codename; l.Configure?.Invoke(a); }));
        }
        await db.SaveChangesAsync();
        db.OperationAgents.AddRange(links.Select((l, i) => new OperationAgent { Id = $"oa{i:00}", OperationId = l.Op, AgentId = l.AgentId, IsInvestigationLead = l.Lead }));
        await db.SaveChangesAsync();
    }

    private static Operation[] Mixed() =>
    [
        O("o1", "Alpha", "FIB-OP-1", o => { o.Type = "Razzia"; o.Status = OperationStatus.Planned; o.Classification = Classification.SuspicionCase; o.CreatedAt = Now.AddDays(-100); o.Start = Now.AddDays(-50); }),
        O("o2", "Bravo", "FIB-OP-3", o => { o.Type = "Observation"; o.Status = OperationStatus.Running; o.Classification = Classification.ReviewCase; o.SecrecyLevel = DocumentClassification.Leadership; o.CreatedAt = Now.AddDays(-40); }),
        O("o3", "Charlie", "FIB-OP-2", o => { o.Status = OperationStatus.Completed; o.Classification = Classification.SecuredStateThreatening; o.Start = Now.AddDays(-5); }),
        O("o4", "Delta", "FIB-OP-5", o => { o.SecrecyLevel = DocumentClassification.Tru; o.ModifiedAt = Now.AddDays(-3); }),
        O("o5", "Echo", "FIB-OP-4", o => { o.AgingDisabled = true; o.CreatedAt = Now.AddDays(-200); o.Type = "Zugriff"; }),
        O("o6", "Foxtrot", "FIB-OP-6", o => { o.SecrecyLevel = DocumentClassification.Hrb; }),
    ];

    [Fact]
    public async Task Page_returns_only_visible_operations_and_matching_total()
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx, Mixed());
        var svc = Build(ctx);

        var leader = await svc.GetPageAsync(Q(), Leader());
        var junior = await svc.GetPageAsync(Q(), Junior());
        var hrb = await svc.GetPageAsync(Q(), Hrb());

        Assert.Equal(6, leader.Total);
        Assert.Equal(3, junior.Total);
        Assert.Equal(["o1", "o3", "o5"], junior.Items.Select(r => r.Id).Order());
        Assert.All(junior.Items, r => Assert.Equal(DocumentClassification.None, r.SecrecyLevel));
        Assert.Equal(4, hrb.Total);
        Assert.Contains(hrb.Items, r => r.Id == "o6");
        Assert.DoesNotContain(hrb.Items, r => r.Id == "o4");
        Assert.Single((await svc.GetPageAsync(Q(0, 1), Junior())).Items);
        Assert.Equal(3, (await svc.GetPageAsync(Q(0, 1), Junior())).Total);
    }

    [Fact]
    public async Task Partner_page_and_total_exclude_unshared_and_hide_agents()
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx, Mixed());
        await Agents(ctx, ("o1", "a1", "Mike", true, null));
        await using (var db = ctx.NewContext())
        {
            db.PartnerShares.Add(new PartnerShare { EntityType = nameof(Operation), EntityId = "o1", Agency = PartnerAgency.Parlament });
            db.PartnerShares.Add(new PartnerShare { EntityType = nameof(Operation), EntityId = "o2", Agency = PartnerAgency.Parlament });
            await db.SaveChangesAsync();
        }
        var svc = Build(ctx);

        var page = await svc.GetPageAsync(Q(), Partner());
        var byAgent = await svc.GetPageAsync(Q(search: "Mike"), Partner());
        var byAgentSort = await svc.GetPageAsync(Q(sorts: new ListSort("agenten", false)), Partner());

        Assert.Equal(1, page.Total);
        var row = Assert.Single(page.Items);
        Assert.Equal("o1", row.Id);
        Assert.Empty(row.Agents);
        Assert.Equal(0, byAgent.Total);
        Assert.Equal(1, byAgentSort.Total);
        Assert.Equal(1, (await svc.GetPageAsync(Q() with { Status = OperationStatus.Planned }, Partner())).Total);
        Assert.Equal(0, (await svc.GetPageAsync(Q() with { Status = OperationStatus.Completed }, Partner())).Total);
    }

    [Fact]
    public async Task Archive_filter_is_applied_before_paging()
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx, O("a", "A", "1"), O("b", "B", "2", o => o.IsArchived = true), O("c", "C", "3", o => o.IsArchived = true));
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
    public async Task Search_hits_title_case_number_type_and_agent_codename()
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx, Mixed());
        await Agents(ctx, ("o1", "a1", "Viper", false, null), ("o3", "a1", "Viper", false, null), ("o5", "a2", "Cobra", true, null));
        var svc = Build(ctx);

        Assert.Equal("o3", Assert.Single((await svc.GetPageAsync(Q(search: "harli"), Leader())).Items).Id);
        Assert.Equal("o5", Assert.Single((await svc.GetPageAsync(Q(search: "OP-4"), Leader())).Items).Id);
        Assert.Equal("o2", Assert.Single((await svc.GetPageAsync(Q(search: "observ"), Leader())).Items).Id);
        var byAgent = await svc.GetPageAsync(Q(search: "vipe"), Leader());
        Assert.Equal(["o1", "o3"], byAgent.Items.Select(r => r.Id).Order());
        Assert.Equal(2, byAgent.Total);
        Assert.Equal("o5", Assert.Single((await svc.GetPageAsync(Q(search: "cob"), Leader())).Items).Id);
    }

    [Fact]
    public async Task Agent_search_matches_real_names_only_where_today_shows_them()
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx, Mixed());
        await Agents(ctx,
            ("o1", "a1", "Viper", false, a => a.RealName = "Hans Muster"),
            ("o3", "a2", "Cobra", false, a => { a.RealName = "Otto Normal"; a.IsTeamLead = true; }),
            ("o5", "a3", "Mamba", false, a => { a.RealName = "Paul Partner"; a.Rank = null; }));
        var svc = Build(ctx);

        Assert.Equal("o1", Assert.Single((await svc.GetPageAsync(Q(search: "Muster"), Leader())).Items).Id);
        Assert.Empty((await svc.GetPageAsync(Q(search: "Muster"), Junior())).Items);
        Assert.Empty((await svc.GetPageAsync(Q(search: "Normal"), Leader())).Items);
        Assert.Empty((await svc.GetPageAsync(Q(search: "Partner"), Leader())).Items);
        Assert.Equal("o3", Assert.Single((await svc.GetPageAsync(Q(search: "Cobra"), Leader())).Items).Id);

        var supervisor = ViewerScope.From(ClaimsPrincipalBuilder.Agent("sup").WithRank(Rank.Trainee).AsTeamLead().Build());
        Assert.Empty((await svc.GetPageAsync(Q(search: "Muster"), supervisor)).Items);
        Assert.Equal("o3", Assert.Single((await svc.GetPageAsync(Q(search: "Cobra"), supervisor)).Items).Id);
        Assert.Equal(0, (await svc.GetPageAsync(Q(search: "Muster"), Partner())).Total);
    }

    [Fact]
    public async Task Real_name_search_ignores_accents()
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx, Mixed());
        await Agents(ctx, ("o1", "a1", "Viper", false, a => a.RealName = "José Ramírez"));
        var svc = Build(ctx);

        Assert.Equal("o1", Assert.Single((await svc.GetPageAsync(Q(search: "jose"), Leader())).Items).Id);
        Assert.Equal("o1", Assert.Single((await svc.GetPageAsync(Q(search: "ramirez"), Leader())).Items).Id);
    }

    [Fact]
    public async Task Real_names_come_from_the_shared_cache_within_the_ttl()
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx, Mixed());
        await Agents(ctx, ("o1", "a1", "Viper", false, a => a.RealName = "Hans Muster"));
        var svc = Build(ctx, new MemoryCache(new MemoryCacheOptions()));

        Assert.Single((await svc.GetPageAsync(Q(search: "Muster"), Leader())).Items);
        await using (var db = ctx.NewContext())
        {
            await db.Users.Where(a => a.Id == "a1").ExecuteUpdateAsync(s => s.SetProperty(a => a.RealName, "Karl Neu"));
        }
        Assert.Single((await svc.GetPageAsync(Q(search: "Muster"), Leader())).Items);
        Assert.Empty((await svc.GetPageAsync(Q(search: "Neu"), Leader())).Items);
    }

    [Fact]
    public async Task A_warm_cache_gives_no_real_name_hits_to_viewers_without_the_right()
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx, Mixed());
        await Agents(ctx, ("o1", "a1", "Viper", false, a => a.RealName = "Hans Muster"));
        var svc = Build(ctx, new MemoryCache(new MemoryCacheOptions()));

        Assert.Single((await svc.GetPageAsync(Q(search: "Muster"), Leader())).Items);
        Assert.Empty((await svc.GetPageAsync(Q(search: "Muster"), Junior())).Items);
        Assert.Equal(0, (await svc.GetPageAsync(Q(search: "Muster"), Partner())).Total);
    }

    [Fact]
    public async Task Agent_search_does_not_reach_hidden_operations()
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx, Mixed());
        await Agents(ctx, ("o2", "a1", "Viper", false, null));
        var svc = Build(ctx);

        Assert.Equal(1, (await svc.GetPageAsync(Q(search: "Viper"), Leader())).Total);
        Assert.Equal(0, (await svc.GetPageAsync(Q(search: "Viper"), Junior())).Total);
    }

    [Fact]
    public async Task Search_is_literal_for_wildcards()
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx, O("a", "100% Real", "1"), O("b", "Other", "2"), O("c", "Under_score", "3"), O("d", "UnderXscore", "4"),
            O("e", "Back\\slash", "5"));
        await Agents(ctx, ("b", "a1", "Un%der", false, null));
        var svc = Build(ctx);

        Assert.Equal(["a", "b"], (await svc.GetPageAsync(Q(search: "%"), Leader())).Items.Select(r => r.Id).Order());
        Assert.Equal("c", Assert.Single((await svc.GetPageAsync(Q(search: "_"), Leader())).Items).Id);
        Assert.Equal("e", Assert.Single((await svc.GetPageAsync(Q(search: "\\"), Leader())).Items).Id);
    }

    [Fact]
    public async Task Row_agents_are_leads_first_then_codename_with_question_mark_for_blank()
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx, O("o1", "A", "1"), O("o2", "B", "2"));
        await Agents(ctx,
            ("o1", "a1", "Zulu", false, null), ("o1", "a2", "mike", true, null), ("o1", "a3", "Alpha", false, null),
            ("o1", "a4", "  ", false, null), ("o2", "a1", "Zulu", true, null));
        var svc = Build(ctx);

        var rows = (await svc.GetPageAsync(Q(), Leader())).Items.ToDictionary(r => r.Id);
        var legacy = (await svc.GetListWithAgentsAsync(Leader())).ToDictionary(i => i.Operation.Id);

        Assert.Equal(["mike", "?", "Alpha", "Zulu"], rows["o1"].Agents.Select(a => a.Codename));
        Assert.Equal("mike (EL), ?, Alpha, Zulu", rows["o1"].AgentsText);
        Assert.Equal(["Zulu"], rows["o2"].Agents.Select(a => a.Codename));
        foreach (var id in new[] { "o1", "o2" })
        {
            Assert.Equal(legacy[id].Agents, rows[id].Agents);
        }
    }

    [Fact]
    public async Task Each_filter_narrows_like_today()
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx, Mixed());
        var svc = Build(ctx);
        var leader = Leader();

        Assert.Equal(["o2"], (await svc.GetPageAsync(Q() with { Status = OperationStatus.Running }, leader)).Items.Select(r => r.Id));
        Assert.Equal(["o2"], (await svc.GetPageAsync(Q() with { Classification = Classification.ReviewCase }, leader)).Items.Select(r => r.Id));

        var stale = await svc.GetPageAsync(Q() with { Recency = RecencyLevel.Stale }, leader);
        Assert.Equal(["o1"], stale.Items.Select(r => r.Id));
        Assert.All(stale.Items, r => Assert.Equal(RecencyLevel.Stale, r.Level));
        var warning = await svc.GetPageAsync(Q() with { Recency = RecencyLevel.Warning }, leader);
        Assert.Equal(["o2"], warning.Items.Select(r => r.Id));
        var fresh = await svc.GetPageAsync(Q() with { Recency = RecencyLevel.Fresh }, leader);
        Assert.Equal(["o3", "o4", "o5", "o6"], fresh.Items.Select(r => r.Id).Order());
        Assert.All(fresh.Items, r => Assert.Equal(RecencyLevel.Fresh, r.Level));
    }

    [Fact]
    public async Task Recency_level_matches_the_in_memory_assessment()
    {
        using var ctx = new SqliteTestContext();
        var ops = new List<Operation>();
        var i = 0;
        foreach (var days in new[] { 0, 29, 31, 89, 91, 400 })
        foreach (var exempt in new[] { false, true })
        foreach (var archived in new[] { false, true })
        {
            var n = i++;
            ops.Add(O($"r{n:00}", $"R{n}", $"C{n}", o => { o.CreatedAt = Now.AddDays(-days).AddHours(-1); o.AgingDisabled = exempt; o.IsArchived = archived; }));
        }
        await Seed(ctx, ops.ToArray());
        var svc = Build(ctx);
        var all = await svc.GetPageAsync(Q() with { Archive = ArchiveFilter.Including }, Leader());

        Assert.Equal(ops.Count, all.Total);
        foreach (var level in Enum.GetValues<RecencyLevel>())
        {
            var filtered = await svc.GetPageAsync(Q() with { Archive = ArchiveFilter.Including, Recency = level }, Leader());
            Assert.All(filtered.Items, r => Assert.Equal(level, r.Level));
            Assert.Equal(all.Items.Count(r => r.Level == level), filtered.Total);
        }
        Assert.All(all.Items, r =>
        {
            var o = ops.Single(x => x.Id == r.Id);
            Assert.Equal(RecencyAssessment.For(false, o.AgingDisabled, o.IsArchived, 30, 90, o.CreatedAt, DateTime.UtcNow), r.Level);
        });
    }

    [Fact]
    public async Task Row_carries_what_the_page_shows()
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx, Mixed());

        var page = await Build(ctx).GetPageAsync(Q(), Leader());
        var o1 = page.Items.Single(r => r.Id == "o1");
        var o3 = page.Items.Single(r => r.Id == "o3");
        var o4 = page.Items.Single(r => r.Id == "o4");

        Assert.Equal("Razzia", o1.Type);
        Assert.Equal("", o3.Type);
        Assert.Equal(DocumentClassification.Tru, o4.SecrecyLevel);
        Assert.Equal(DocumentClassification.Hrb, page.Items.Single(r => r.Id == "o6").SecrecyLevel);
        Assert.Equal(DocumentClassification.Leadership, page.Items.Single(r => r.Id == "o2").SecrecyLevel);
        Assert.Equal(DocumentClassification.None, o1.SecrecyLevel);
        Assert.Equal(Now.AddDays(-3), o4.Reference);
        Assert.Equal(Now.AddDays(-50), o1.Start);
        Assert.Null(o4.Start);
        Assert.Equal(OperationStatus.Completed, o3.Status);
        Assert.Equal(Classification.SecuredStateThreatening, o3.Classification);
        Assert.Empty(o1.Agents);
    }

    private static object Key(OperationListRow r, string key) => key switch
    {
        "aktenzeichen" => r.CaseNumber,
        "titel" => r.Title,
        "agenten" => r.Agents.Count == 0 ? "" : r.Agents[0].Codename + (r.Agents[0].IsInvestigationLead ? " (EL)" : ""),
        "typ" => r.Type,
        "status" => (int)r.Status,
        "beginn" => r.Start ?? DateTime.MinValue,
        "einstufung" => (int)r.Classification,
        "verschluss" => (int)r.SecrecyLevel,
        "aktualitaet" => (int)r.Level,
        "zuletzt" => r.Reference,
        _ => throw new ArgumentOutOfRangeException(nameof(key)),
    };

    [Theory]
    [InlineData("aktenzeichen")]
    [InlineData("titel")]
    [InlineData("agenten")]
    [InlineData("typ")]
    [InlineData("status")]
    [InlineData("beginn")]
    [InlineData("einstufung")]
    [InlineData("verschluss")]
    [InlineData("aktualitaet")]
    [InlineData("zuletzt")]
    public async Task Every_sort_key_sorts_and_unknown_key_throws(string key)
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx, Mixed());
        await Agents(ctx, ("o1", "a1", "Viper", false, null), ("o1", "a2", "Adder", true, null), ("o2", "a3", "Cobra", false, null),
            ("o3", "a1", "Viper", true, null), ("o5", "a2", "Adder", false, null));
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
        string s => string.Compare(s, (string)b!, StringComparison.OrdinalIgnoreCase),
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

        Assert.Equal(["o3", "o6", "o4", "o2", "o1", "o5"], page.Items.Select(r => r.Id));
    }

    [Fact]
    public async Task Equal_sort_values_keep_most_recently_changed_first_then_id()
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx,
            O("m-old", "Old", "1", o => { o.Type = "X"; o.CreatedAt = Now.AddDays(-20); }),
            O("z-new", "New", "2", o => { o.Type = "X"; o.CreatedAt = Now.AddDays(-30); o.ModifiedAt = Now.AddDays(-1); }),
            O("a-mid", "Mid", "3", o => { o.Type = "X"; o.CreatedAt = Now.AddDays(-10); }),
            O("b-mid", "Mid2", "4", o => { o.Type = "X"; o.CreatedAt = Now.AddDays(-10); }));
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
        await Seed(ctx, Enumerable.Range(0, 30).Select(i => O($"t{i:00}", $"Same{i}", $"C{i}", o => o.CreatedAt = at)).ToArray());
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
        await Agents(ctx, ("o1", "a1", "Viper", true, null));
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
        Assert.Equal("Viper (EL)", export.Single(r => r.Id == "o1").AgentsText);
    }

    [Fact]
    public async Task Page_rows_equal_the_legacy_list()
    {
        using var ctx = new SqliteTestContext();
        await Seed(ctx, Mixed());
        var svc = Build(ctx);

        foreach (var scope in new[] { Leader(), Junior(), Hrb() })
        {
            var legacy = (await svc.GetListAsync(scope)).Select(o => o.Id).Order().ToList();
            var page = await svc.GetPageAsync(Q(), scope);
            Assert.Equal(legacy, page.Items.Select(r => r.Id).Order().ToList());
        }
    }
}
