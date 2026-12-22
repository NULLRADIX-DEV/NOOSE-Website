using NOOSE_Website.Data.Entities.Activities;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.Groups;
using NOOSE_Website.Models.Activities;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Lists;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Server-side page and export of the activity list.</summary>
public sealed class AgentActivityListPageTests
{
    private static AgentActivityService Build(SqliteTestContext ctx)
        => new(ctx.Factory, Substitute.For<IThreatScoreService>());

    private static ViewerScope Agent2() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("a2").WithRank(Rank.SpecialAgent).Build());

    private static ViewerScope Leader() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("lead").WithRank(Rank.Director).Build());

    private static ViewerScope Partner() => ViewerScope.From(ClaimsPrincipalBuilder.Agent("partner").WithRank(Rank.Trainee)
        .AsPartner(PartnerAgency.Parlament, PartnerRank.Member).Build());

    private static ViewerScope Supervisor() => ViewerScope.From(
        ClaimsPrincipalBuilder.Agent("sup").WithRank(Rank.Trainee).AsTeamLead().Build());

    private static ViewerScope ScopeOf(string role) => role switch
    {
        "agent2" => Agent2(),
        "leader" => Leader(),
        "partner" => Partner(),
        _ => Supervisor(),
    };

    private static readonly string[] RoleNames = ["agent2", "leader", "partner", "supervisor"];

    private static DateTime Utc(int month, int day, int hour = 12, int minute = 0)
        => new(2026, month, day, hour, minute, 0, DateTimeKind.Utc);

    private static ActivityListQuery Q(int page = 0, int size = 50, string? search = null, DateTime? from = null,
        DateTime? to = null, string? owner = null, string? kind = null, params ListSort[] sorts)
        => new(new ListRequest(page, size, sorts, search), from, to, owner, kind);

    private static AgentActivity A(string id, string title, DateTime date, string? owner, string? kind = null,
        string html = "", params (string type, string id)[] links)
    {
        var a = new AgentActivity
        {
            Id = id, Title = title, ActivityDate = date, CreatedById = owner, Kind = kind, ContentHtml = html,
            CreatedAt = Utc(1, 1, 0),
        };
        foreach (var (type, targetId) in links)
        {
            a.Links.Add(new AgentActivityLink { Id = "l-" + id + "-" + targetId, TargetType = type, TargetId = targetId });
        }
        return a;
    }

    private static async Task SeedMixed(SqliteTestContext ctx)
    {
        await using var db = ctx.NewContext();
        db.Users.AddRange(
            Seed.Agent(id: "u1", configure: a => a.Codename = "Falke"),
            Seed.Agent(id: "u2", configure: a => a.Codename = "Adler"));
        db.Factions.AddRange(
            Seed.Faction("fa", "Ballas"),
            Seed.Faction("fb", "Vagos", f => f.SecrecyLevel = DocumentClassification.Leadership),
            Seed.Faction("fc", "Gone", f => f.IsDeleted = true));
        db.PersonGroups.AddRange(
            new PersonGroup { Id = "ga", Name = "Gruppe Offen", CaseNumber = "G1", CreatedAt = Utc(1, 1) },
            new PersonGroup { Id = "gb", Name = "Gruppe Geheim", CaseNumber = "G2", SecrecyLevel = DocumentClassification.Leadership, CreatedAt = Utc(1, 1) });
        await db.SaveChangesAsync();
        db.AgentActivities.AddRange(
            A("a1", "Razzia Nord", Utc(3, 1, 23, 30), "u1", "Razzia", "<p>Hallo <b>Welt</b> Tresor</p>", (nameof(Faction), "fa"), (nameof(PersonGroup), "ga")),
            A("a2", "Streife", Utc(3, 2, 10), "u2", "Streife", "<p>nichts</p>", (nameof(Faction), "fb")),
            A("a3", "Observation", Utc(3, 3, 0, 5), "u1", null, "", (nameof(PersonGroup), "gb"), (nameof(Faction), "fc")),
            A("a4", "Waffenfund", Utc(3, 4, 22, 59), "ghost", "razzia", "<p>Tresor gefunden</p>"),
            A("a5", "Verhoer", Utc(3, 5, 12), null, "Verhoer", "<p>Ballas Kontakt</p>", (nameof(Faction), "fa")),
            A("a6", "Geloescht", Utc(3, 6, 12), "u1", "Razzia", "", (nameof(Faction), "fa")),
            A("a7", "Alt", Utc(2, 1), "u2", "Razzia"));
        db.AgentActivities.Local.First(a => a.Id == "a6").IsDeleted = true;
        await db.SaveChangesAsync();
    }

    private sealed record Shown(string Id, string Title, string? Kind, DateTime ActivityDate, string? OwnerId, string OwnerName,
        string Orgs);

    private static string OrgText(IEnumerable<AgentActivityOrgRef> orgs)
        => string.Join(";", orgs.OrderBy(o => o.TargetType).ThenBy(o => o.TargetId).Select(o => $"{o.TargetType}:{o.TargetId}:{o.DisplayName}"));

    /// <summary>The old page: every activity loaded, then its quick filter in memory.</summary>
    private static async Task<List<Shown>> Today(AgentActivityService svc, ViewerScope scope, string? search, DateTime? from,
        DateTime? to, string? owner, string? kind)
    {
        var rows = (await svc.GetListAsync(scope)).Where(z =>
        {
            var local = z.ActivityDate.ToLocalTime().Date;
            if (from is not null && local < from.Value.Date) return false;
            if (to is not null && local > to.Value.Date) return false;
            if (!string.IsNullOrEmpty(owner) && z.OwnerId != owner) return false;
            if (!string.IsNullOrEmpty(kind) && !string.Equals(z.Kind, kind, StringComparison.Ordinal)) return false;
            if (string.IsNullOrWhiteSpace(search)) return true;
            var s = search.Trim();
            return z.Title.Contains(s, StringComparison.OrdinalIgnoreCase)
                || (z.Kind?.Contains(s, StringComparison.OrdinalIgnoreCase) ?? false)
                || z.OwnerName.Contains(s, StringComparison.OrdinalIgnoreCase)
                || z.ContentPlain.Contains(s, StringComparison.OrdinalIgnoreCase)
                || z.Orgs.Any(o => o.DisplayName.Contains(s, StringComparison.OrdinalIgnoreCase));
        });
        return rows.Select(z => new Shown(z.Id, z.Title, z.Kind, z.ActivityDate, z.OwnerId, z.OwnerName, OrgText(z.Orgs))).ToList();
    }

    private static Shown Show(ActivityListRow r) => new(r.Id, r.Title, r.Kind, r.ActivityDate, r.OwnerId, r.OwnerName, OrgText(r.Orgs));

    public static TheoryData<string, string?, int?, int?, string?, string?> Cases()
    {
        var data = new TheoryData<string, string?, int?, int?, string?, string?>();
        foreach (var role in RoleNames)
        {
            data.Add(role, null, null, null, null, null);
            data.Add(role, null, 2, null, null, null);
            data.Add(role, null, null, 3, null, null);
            data.Add(role, null, 2, 4, null, null);
            data.Add(role, null, null, null, "u1", null);
            data.Add(role, null, null, null, "ghost", null);
            data.Add(role, null, null, null, null, "Razzia");
            data.Add(role, "tresor", null, null, null, null);
            data.Add(role, "ballas", null, null, null, null);
            data.Add(role, "vagos", null, null, null, null);
            data.Add(role, "geheim", null, null, null, null);
            data.Add(role, "falke", null, null, null, null);
            data.Add(role, "razzia", 2, null, "u1", null);
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task Export_matches_the_old_list_after_its_quick_filter(string role, string? search, int? fromDay, int? toDay,
        string? owner, string? kind)
    {
        using var ctx = new SqliteTestContext();
        await SeedMixed(ctx);
        var svc = Build(ctx);
        var scope = ScopeOf(role);
        DateTime? from = fromDay is { } f ? new DateTime(2026, 3, f) : null;
        DateTime? to = toDay is { } t ? new DateTime(2026, 3, t) : null;

        var today = await Today(svc, scope, search, from, to, owner, kind);
        var export = (await svc.GetExportAsync(Q(search: search, from: from, to: to, owner: owner, kind: kind), scope)).Select(Show).ToList();
        var page = await svc.GetPageAsync(Q(search: search, from: from, to: to, owner: owner, kind: kind), scope);

        Assert.Equal(today, export);
        Assert.Equal(today.Count, page.Total);
        Assert.Equal(today, page.Items.Select(Show).ToList());
    }

    [Theory]
    [InlineData("agent2")]
    [InlineData("leader")]
    [InlineData("partner")]
    [InlineData("supervisor")]
    public async Task Chained_pages_cover_the_old_id_set_and_total(string role)
    {
        using var ctx = new SqliteTestContext();
        await SeedMixed(ctx);
        var svc = Build(ctx);
        var scope = ScopeOf(role);

        var today = (await svc.GetListAsync(scope)).Select(r => r.Id).ToList();
        var chained = new List<string>();
        var total = -1;
        for (var p = 0; p < 5; p++)
        {
            var page = await svc.GetPageAsync(Q(p, 2), scope);
            total = page.Total;
            chained.AddRange(page.Items.Select(r => r.Id));
        }

        Assert.Equal(today, chained);
        Assert.Equal(today.Count, total);
    }

    [Fact]
    public async Task Linked_orgs_show_only_what_the_viewer_may_open()
    {
        using var ctx = new SqliteTestContext();
        await SeedMixed(ctx);
        var svc = Build(ctx);

        var leader = (await svc.GetPageAsync(Q(), Leader())).Items.ToDictionary(r => r.Id);
        var agent = (await svc.GetPageAsync(Q(), Agent2())).Items.ToDictionary(r => r.Id);

        Assert.Equal(["Ballas", "Gruppe Offen"], leader["a1"].Orgs.Select(o => o.DisplayName).Order());
        Assert.Equal(["Vagos"], leader["a2"].Orgs.Select(o => o.DisplayName));
        Assert.Equal(["Gruppe Geheim"], leader["a3"].Orgs.Select(o => o.DisplayName));
        Assert.Equal(["Ballas", "Gruppe Offen"], agent["a1"].Orgs.Select(o => o.DisplayName).Order());
        Assert.Empty(agent["a2"].Orgs);
        Assert.Empty(agent["a3"].Orgs);
    }

    [Fact]
    public async Task Search_does_not_find_an_org_the_viewer_may_not_open()
    {
        using var ctx = new SqliteTestContext();
        await SeedMixed(ctx);
        var svc = Build(ctx);

        Assert.Equal(["a2"], (await svc.GetPageAsync(Q(search: "vagos"), Leader())).Items.Select(r => r.Id));
        Assert.Equal(0, (await svc.GetPageAsync(Q(search: "vagos"), Agent2())).Total);
        Assert.Equal(0, (await svc.GetPageAsync(Q(search: "geheim"), Agent2())).Total);
    }

    [Fact]
    public async Task Owner_name_falls_back_to_a_dash()
    {
        using var ctx = new SqliteTestContext();
        await SeedMixed(ctx);

        var rows = (await Build(ctx).GetPageAsync(Q(), Leader())).Items.ToDictionary(r => r.Id);

        Assert.Equal("Falke", rows["a1"].OwnerName);
        Assert.Equal("—", rows["a4"].OwnerName);
        Assert.Equal("—", rows["a5"].OwnerName);
        Assert.Null(rows["a5"].OwnerId);
        Assert.DoesNotContain("a6", rows.Keys);
    }

    [Fact]
    public async Task Search_is_literal_for_wildcards()
    {
        using var ctx = new SqliteTestContext();
        await using (var db = ctx.NewContext())
        {
            db.AgentActivities.AddRange(A("a", "100% Real", Utc(3, 1), null), A("b", "Other", Utc(3, 2), null),
                A("c", "Under_score", Utc(3, 3), null), A("d", "UnderXscore", Utc(3, 4), null), A("e", @"Back\slash", Utc(3, 5), null));
            await db.SaveChangesAsync();
        }
        var svc = Build(ctx);

        Assert.Equal("a", Assert.Single((await svc.GetPageAsync(Q(search: "%"), Leader())).Items).Id);
        Assert.Equal("c", Assert.Single((await svc.GetPageAsync(Q(search: "_"), Leader())).Items).Id);
        Assert.Equal("e", Assert.Single((await svc.GetPageAsync(Q(search: @"\"), Leader())).Items).Id);
    }

    [Fact]
    public async Task Period_follows_local_calendar_days()
    {
        using var ctx = new SqliteTestContext();
        await SeedMixed(ctx);
        var svc = Build(ctx);
        var day = Utc(3, 1, 23, 30).ToLocalTime().Date;

        var one = await svc.GetPageAsync(Q(from: day, to: day), Leader());

        Assert.Equal(Utc(3, 1, 23, 30).ToLocalTime().Date, day);
        Assert.Contains("a1", one.Items.Select(r => r.Id));
        Assert.All(one.Items, r => Assert.Equal(day, r.ActivityDate.ToLocalTime().Date));
        Assert.Equal(one.Items.Count, one.Total);
    }

    [Fact]
    public async Task Owners_list_names_every_creator_once()
    {
        using var ctx = new SqliteTestContext();
        await SeedMixed(ctx);

        var owners = await Build(ctx).GetOwnersAsync();

        Assert.Equal(new[] { "u2", "u1", "ghost" }.Order(), owners.Select(o => o.Id).Order());
        Assert.Equal(owners.Select(o => o.Name).Order().ToList(), owners.Select(o => o.Name).ToList());
    }

    private static object Key(ActivityListRow r, string key) => key switch
    {
        "datum" => r.ActivityDate,
        "titel" => r.Title,
        "art" => r.Kind ?? "",
        "agent" => r.OwnerName,
        _ => throw new ArgumentOutOfRangeException(nameof(key)),
    };

    private static int Compare(object? a, object? b) => a switch
    {
        string s => string.CompareOrdinal(s, (string)b!),
        DateTime d => d.CompareTo((DateTime)b!),
        _ => 0,
    };

    [Theory]
    [InlineData("datum")]
    [InlineData("titel")]
    [InlineData("art")]
    [InlineData("agent")]
    public async Task Every_sort_key_sorts_and_unknown_key_throws(string key)
    {
        using var ctx = new SqliteTestContext();
        await SeedMixed(ctx);
        var svc = Build(ctx);

        foreach (var desc in new[] { false, true })
        {
            var got = (await svc.GetPageAsync(Q(sorts: new ListSort(key, desc)), Leader())).Items;
            var keys = got.Select(r => Key(r, key)).ToList();
            var ordered = (desc ? keys.OrderByDescending(k => k, Comparer<object>.Create(Compare)) : keys.OrderBy(k => k, Comparer<object>.Create(Compare))).ToList();
            Assert.Equal(ordered, keys);
            Assert.Equal(6, got.Count);
        }

        await Assert.ThrowsAsync<ArgumentException>(() => svc.GetPageAsync(Q(sorts: new ListSort("nope", false)), Leader()));
    }

    [Fact]
    public async Task Default_order_is_newest_activity_first()
    {
        using var ctx = new SqliteTestContext();
        await SeedMixed(ctx);

        var page = await Build(ctx).GetPageAsync(Q(), Leader());

        Assert.Equal(["a5", "a4", "a3", "a2", "a1", "a7"], page.Items.Select(r => r.Id));
    }

    [Fact]
    public async Task Equal_sort_values_keep_newest_first_then_id()
    {
        using var ctx = new SqliteTestContext();
        await using (var db = ctx.NewContext())
        {
            db.AgentActivities.AddRange(
                A("m-old", "Old", Utc(3, 1), null, "Razzia"),
                A("z-new", "New", Utc(3, 3), null, "Razzia"),
                A("b-tie", "Tie", Utc(3, 2), null, "Razzia"),
                A("a-mid", "Mid", Utc(3, 2), null, "Razzia"));
            await db.SaveChangesAsync();
        }
        var svc = Build(ctx);
        var sort = new ListSort("art", true);

        var page = await svc.GetPageAsync(Q(sorts: sort), Leader());
        var export = await svc.GetExportAsync(Q(sorts: sort), Leader());

        Assert.Equal(["z-new", "a-mid", "b-tie", "m-old"], page.Items.Select(r => r.Id));
        Assert.Equal(["z-new", "a-mid", "b-tie", "m-old"], export.Select(r => r.Id));
    }

    [Fact]
    public async Task Ties_never_repeat_across_pages()
    {
        using var ctx = new SqliteTestContext();
        await using (var db = ctx.NewContext())
        {
            db.AgentActivities.AddRange(Enumerable.Range(0, 30).Select(i => A($"t{i:00}", $"Same{i}", Utc(3, 1), null)));
            await db.SaveChangesAsync();
        }
        var svc = Build(ctx);

        var ids = new List<string>();
        for (var page = 0; page < 5; page++)
        {
            ids.AddRange((await svc.GetPageAsync(Q(page, 7, sorts: new ListSort("datum", true)), Leader())).Items.Select(r => r.Id));
        }

        Assert.Equal(30, ids.Count);
        Assert.Equal(30, ids.Distinct().Count());
    }

    [Fact]
    public async Task Export_returns_all_filtered_rows_in_page_order()
    {
        using var ctx = new SqliteTestContext();
        await SeedMixed(ctx);
        var svc = Build(ctx);
        var sort = new ListSort("titel", true);

        var export = await svc.GetExportAsync(Q(0, 2, sorts: sort), Agent2());
        var chained = new List<string>();
        for (var page = 0; page < 3; page++)
        {
            chained.AddRange((await svc.GetPageAsync(Q(page, 2, sorts: sort), Agent2())).Items.Select(r => r.Id));
        }

        Assert.Equal(6, export.Count);
        Assert.Equal(chained, export.Select(r => r.Id));
    }
}
