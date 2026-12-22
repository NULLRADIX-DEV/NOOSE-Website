using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Notifications;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Data.Entities.Public;
using NOOSE_Website.Data.Entities.Watchlist;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Infrastructure.Discord;
using NOOSE_Website.Infrastructure.Followups;
using NOOSE_Website.Infrastructure.Notifications;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Notifications;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Public;
using NOOSE_Website.Services.WebPush;
using NOOSE_Website.Tests.Infrastructure;
using NSubstitute;

namespace NOOSE_Website.Tests.Services;

/// <summary>Who is told about a record in the bell, and what an old line still says once the record is closed.</summary>
public sealed class RecipientClearanceTests : IDisposable
{
    private const string Dsc = "00000001-0000-0000-0000-000000000000";
    private const string Giu = "00000002-0000-0000-0000-000000000000";
    private const string Ciu = "00000003-0000-0000-0000-000000000000";
    private const string Chief = "00000004-0000-0000-0000-000000000000";
    private const string Supervision = "00000005-0000-0000-0000-000000000000";
    private const string Partner = "00000006-0000-0000-0000-000000000000";
    private const string Gone = "00000007-0000-0000-0000-000000000000";

    private static readonly string[] Everyone = [Dsc, Giu, Ciu, Chief, Supervision, Partner, Gone];

    private readonly SqliteTestContext _ctx = new();

    public RecipientClearanceTests()
    {
        using var db = _ctx.NewContext();
        db.Users.AddRange(
            Seed.Agent(Dsc, Rank.DeputySectionChief),
            Seed.Agent(Giu, Rank.SpecialAgent, configure: a => a.Department = Department.Giu),
            Seed.Agent(Ciu, Rank.SpecialAgent, configure: a => a.Department = Department.Ciu),
            Seed.Agent(Chief, Rank.AssistantDirector),
            Seed.Agent(Supervision, Rank.SpecialAgent, configure: a => a.IsTeamLead = true),
            Seed.Agent(Partner, configure: a => { a.Rank = null; a.PartnerAgency = PartnerAgency.LSPD; }),
            Seed.Agent(Gone, Rank.Director, AgentStatus.Terminated));
        db.SaveChanges();
    }

    public void Dispose() => _ctx.Dispose();

    private static NotificationService Bell(IDbContextFactory<AppDbContext> factory, IMemoryCache? cache = null)
        => new(factory, new NotificationBroadcaster(), Substitute.For<IDiscordWebhookService>(), Substitute.For<IDiscordDmService>(),
            Substitute.For<IDiscordDmQueue>(), Substitute.For<IWebPushQueue>(), DbFanOutGate.Unbounded, cache ?? TestCache.Empty());

    private void AddPerson(string id, DocumentClassification level, string name = "Max Muster")
    {
        using var db = _ctx.NewContext();
        db.People.Add(Seed.Person(id, name, p => p.SecrecyLevel = level));
        db.SaveChanges();
    }

    private void Raise(string id, DocumentClassification level)
    {
        using var db = _ctx.NewContext();
        db.People.Single(p => p.Id == id).SecrecyLevel = level;
        db.SaveChanges();
    }

    private void Watch(string personId, params string[] agentIds)
    {
        using var db = _ctx.NewContext();
        db.Watchlists.AddRange(agentIds.Select(a => new WatchlistEntry { AgentId = a, EntityType = nameof(Person), EntityId = personId }));
        db.SaveChanges();
    }

    /// <summary>Who has a line in the bell about this person; empties the bells for the next question.</summary>
    private string[] Told(string personId)
    {
        using var db = _ctx.NewContext();
        var rows = db.Notifications.Where(n => n.Href != null && n.Href.StartsWith("/personen/" + personId)).ToList();
        db.Notifications.RemoveRange(rows);
        db.SaveChanges();
        return rows.Select(n => n.RecipientId).Order(StringComparer.Ordinal).ToArray();
    }

    private Task FanOutAsync(string personId, IDbContextFactory<AppDbContext>? factory = null)
        => new WatchlistFanout(factory ?? _ctx.Factory, Bell(factory ?? _ctx.Factory)).ProcessAsync("editor", [(nameof(Person), personId)]);

    // ---- watchlist ----

    [Fact]
    public async Task Watchlist_fanout_skips_agents_without_clearance()
    {
        AddPerson("p", DocumentClassification.None);
        Watch("p", Dsc, Giu, Ciu, Chief);
        await FanOutAsync("p");
        Assert.Equal([Dsc, Giu, Ciu, Chief], Told("p"));

        Raise("p", DocumentClassification.Leadership);
        await FanOutAsync("p");
        Assert.Equal([Chief], Told("p"));

        Raise("p", DocumentClassification.DepartmentGiu);
        await FanOutAsync("p");
        Assert.Equal([Giu, Chief], Told("p"));
    }

    [Fact]
    public async Task Watchlist_fanout_reaches_supervision_and_a_partner_only_while_released()
    {
        AddPerson("p", DocumentClassification.None);
        Watch("p", Supervision, Partner, Gone);

        await FanOutAsync("p");
        Assert.Equal([Supervision], Told("p"));

        using (var db = _ctx.NewContext())
        {
            db.PartnerShares.Add(new() { EntityType = nameof(Person), EntityId = "p", Agency = PartnerAgency.LSPD });
            db.SaveChanges();
        }
        await FanOutAsync("p");
        Assert.Equal([Supervision, Partner], Told("p"));

        Raise("p", DocumentClassification.Fap);
        await FanOutAsync("p");
        Assert.Equal([Supervision], Told("p"));
    }

    [Fact]
    public async Task Watchlist_fanout_asks_as_much_for_many_followers_as_for_two()
    {
        AddPerson("few", DocumentClassification.DepartmentGiu);
        AddPerson("many", DocumentClassification.DepartmentGiu);
        var crowd = Enumerable.Range(100, 20).Select(i => $"{i:x8}-0000-0000-0000-000000000000").ToArray();
        using (var db = _ctx.NewContext())
        {
            db.Users.AddRange(crowd.Select(id => Seed.Agent(id, Rank.SpecialAgent, configure: a => a.Department = Department.Giu)));
            db.SaveChanges();
        }
        Watch("few", Giu, Chief);
        Watch("many", crowd);

        async Task<int> QueriesAsync(string personId)
        {
            var counter = new CountingCommandInterceptor();
            await FanOutAsync(personId, new TestDbContextFactory(new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlite(_ctx.Connection).AddInterceptors(counter).Options));
            return counter.Commands.Count(c => c.TrimStart().StartsWith("SELECT", StringComparison.Ordinal));
        }

        Assert.Equal(await QueriesAsync("few"), await QueriesAsync("many"));
        Assert.Equal(20, Told("many").Length);
    }

    // ---- bell ----

    [Fact]
    public async Task No_way_into_the_bell_passes_the_clearance()
    {
        AddPerson("p", DocumentClassification.DepartmentGiu);
        const string href = "/personen/p?tab=akte";
        const NotificationType type = NotificationType.Followup;
        var bell = Bell(_ctx.Factory);

        foreach (var send in new Func<Task>[]
                 {
                     async () =>
                     {
                         foreach (var id in Everyone)
                         {
                             await bell.NotifyAsync(id, type, "t", href);
                         }
                     },
                     async () =>
                     {
                         foreach (var id in Everyone)
                         {
                             await bell.NotifyOnceAsync(id, type, "t", href);
                         }
                     },
                     () => bell.NotifyManyAsync(Everyone, type, "t", href, null),
                     () => bell.NotifyManyInAppAsync(Everyone, type, "t", href, null),
                     () => bell.NotifyManyOnceAsync(Everyone, type, "t", href, null),
                     () => bell.NotifyManyOnceInAppAsync(Everyone, type, "t", href, null),
                     () => bell.NotifyMentionedAsync(string.Join(' ', Everyone.Select(id => $"@{{Agent:{id}}}")), "t", href,
                         nameof(Person), "p", ClaimsPrincipalBuilder.Agent("editor").Build()),
                 })
        {
            await send();
            Assert.Equal([Giu, Chief, Supervision], Told("p"));
        }
    }

    [Fact]
    public async Task A_due_followup_reminds_only_who_may_still_open_the_record()
    {
        AddPerson("p", DocumentClassification.Leadership);
        Watch("p", Chief, Giu);
        var now = DateTime.UtcNow;
        using (var db = _ctx.NewContext())
        {
            db.Followups.Add(new Followup
            {
                Id = "f", EntityType = nameof(Person), EntityId = "p", ResponsibleAgentId = Dsc, DueAt = now.AddHours(-1), Note = "x",
            });
            db.SaveChanges();
        }

        await using var read = _ctx.NewContext();
        await FollowupDueWorker.NotifyDueAsync(read, Bell(_ctx.Factory), new WatchlistService(_ctx.Factory), now, CancellationToken.None);

        Assert.Equal([Chief], Told("p"));
    }

    // ---- what an old line still says ----

    private static ClaimsPrincipal GiuAgent()
        => ClaimsPrincipalBuilder.Agent(Giu).WithRank(Rank.SpecialAgent).WithDepartment(Department.Giu).Build();

    private static ClaimsPrincipal Board() => ClaimsPrincipalBuilder.Agent(Chief).WithRank(Rank.AssistantDirector).Build();

    private void AddLine(string recipientId, NotificationType type, string title, string? href)
    {
        using var db = _ctx.NewContext();
        db.Notifications.Add(new Notification { RecipientId = recipientId, Type = type, Title = title, Href = href });
        db.SaveChanges();
    }

    /// <summary>The bell and the inbox page of a reader, which must say the same.</summary>
    private async Task<List<(string Title, string? Href)>> LinesAsync(ClaimsPrincipal reader)
    {
        var bell = Bell(_ctx.Factory);
        var own = (await bell.GetOwnAsync(reader)).Select(n => (n.Title, n.Href)).Order().ToList();
        var inbox = (await bell.GetInboxAsync(reader, new NotificationInboxQuery([], null, null, false, 1))).Items
            .Select(n => (n.Title, n.Href)).Order().ToList();
        Assert.Equal(own, inbox);
        return own;
    }

    [Fact]
    public async Task A_line_about_a_record_raised_later_keeps_neither_name_nor_link()
    {
        AddPerson("p", DocumentClassification.DepartmentGiu);
        foreach (var id in new[] { Giu, Chief })
        {
            AddLine(id, NotificationType.RecordModified, "Max Muster geändert", "/personen/p");
        }
        AddLine(Giu, NotificationType.JobAssigned, "Aufgabe", "/aufgaben/1");
        Assert.Contains(("Max Muster geändert", "/personen/p"), await LinesAsync(GiuAgent()));

        Raise("p", DocumentClassification.Leadership);

        var lines = await LinesAsync(GiuAgent());
        Assert.Equal(2, lines.Count);
        Assert.Contains((LinkedRecords.Withdrawn, null), lines);
        Assert.Contains(("Aufgabe", "/aufgaben/1"), lines);
        Assert.Equal([("Max Muster geändert", "/personen/p")], await LinesAsync(Board()));

        // only shown differently
        Raise("p", DocumentClassification.DepartmentGiu);
        Assert.Contains(("Max Muster geändert", "/personen/p"), await LinesAsync(GiuAgent()));
    }

    [Fact]
    public async Task An_expired_notice_line_loses_the_name_with_its_file()
    {
        AddPerson("p", DocumentClassification.None);
        using (var db = _ctx.NewContext())
        {
            db.OeffentlicheFahndungen.Add(new OeffentlicheFahndung
            {
                Id = "w", PersonId = "p", CaseNumber = "FIB-FA-2026-0007", DisplayName = "Max Muster", Status = PublicWantedStatus.Gefasst,
            });
            db.SaveChanges();
        }
        const string title = "Ausschreibung abgelaufen: Max Muster (FIB-FA-2026-0007)";
        foreach (var id in new[] { Giu, Chief })
        {
            AddLine(id, NotificationType.PublicWantedExpired, title, "/fahndung?tab=oeffentlich");
        }
        Assert.Equal(title, Assert.Single(await LinesAsync(GiuAgent())).Title);

        Raise("p", DocumentClassification.Leadership);

        Assert.Equal(LinkedRecords.Withdrawn, Assert.Single(await LinesAsync(GiuAgent())).Title);
        Assert.Equal(title, Assert.Single(await LinesAsync(Board())).Title);
    }

    [Fact]
    public async Task A_saved_search_line_keeps_its_count_without_a_closed_name()
    {
        AddPerson("p", DocumentClassification.None);
        var title = SavedSearchRules.Title("Kuriere", 1, [new SearchHit(nameof(Person), "p", "Max Muster", string.Empty, "FIB-P-1")]);
        foreach (var id in new[] { Giu, Chief })
        {
            AddLine(id, NotificationType.SavedSearchHit, title, SavedSearchRules.Href("s"));
        }
        Assert.Contains("Max Muster", Assert.Single(await LinesAsync(GiuAgent())).Title);

        Raise("p", DocumentClassification.Leadership);

        var line = Assert.Single(await LinesAsync(GiuAgent()));
        Assert.DoesNotContain("Muster", line.Title);
        Assert.Contains("1 neuer Treffer", line.Title);
        Assert.Equal(SavedSearchRules.Href("s"), line.Href);
        Assert.Contains("Max Muster", Assert.Single(await LinesAsync(Board())).Title);
    }

    [Fact]
    public async Task A_saved_search_line_is_found_only_by_what_it_still_says()
    {
        AddPerson("p", DocumentClassification.None);
        var title = SavedSearchRules.Title("Kuriere", 1, [new SearchHit(nameof(Person), "p", "Max Muster", string.Empty, "FIB-P-1")]);
        foreach (var id in new[] { Giu, Chief })
        {
            AddLine(id, NotificationType.SavedSearchHit, title, SavedSearchRules.Href("s"));
        }
        async Task<List<string>> FoundAsync(string text, ClaimsPrincipal reader)
            => (await SearchTestHost.NewService(_ctx).SearchAsync(new SearchCriteria { Text = text }, reader))
                .Groups.Where(g => g.Category == nameof(Notification)).SelectMany(g => g.Hit).Select(h => h.Title).ToList();
        Assert.Equal([title], await FoundAsync("Muster", GiuAgent()));

        Raise("p", DocumentClassification.Leadership);

        Assert.Empty(await FoundAsync("Muster", GiuAgent()));
        var cut = Assert.Single(await FoundAsync("Kuriere", GiuAgent()));
        // the same line as in the bell
        Assert.Equal(Assert.Single(await LinesAsync(GiuAgent())).Title, cut);
        Assert.Equal([title], await FoundAsync("Muster", Board()));
    }

    [Fact]
    public async Task A_channel_finds_no_saved_search_line_at_all()
    {
        // one word, which no list of names catches
        AddPerson("p", DocumentClassification.Leadership, "Nachtfalke");
        var title = SavedSearchRules.Title("Kuriere", 1, [new SearchHit(nameof(Person), "p", "Nachtfalke", string.Empty, "FIB-P-1")]);
        AddLine(Chief, NotificationType.SavedSearchHit, title, SavedSearchRules.Href("s"));
        AddLine(Chief, NotificationType.JobAssigned, "Aufgabe Kuriere", "/aufgaben/1");
        async Task<List<string>> FoundAsync(string text, ClaimsPrincipal reader)
            => (await SearchTestHost.NewService(_ctx).SearchAsync(new SearchCriteria { Text = text }, reader))
                .Groups.Where(g => g.Category == nameof(Notification)).SelectMany(g => g.Hit).Select(h => h.Title).ToList();

        Assert.Equal([title], await FoundAsync("Nachtfalke", Board()));
        Assert.Empty(await FoundAsync("Nachtfalke", Board().ForChannel()));
        Assert.Equal(["Aufgabe Kuriere"], await FoundAsync("Kuriere", Board().ForChannel()));
    }

    [Fact]
    public async Task The_closed_names_are_loaded_once_per_reader_for_a_moment()
    {
        AddPerson("p", DocumentClassification.DepartmentGiu);
        var title = SavedSearchRules.Title("Kuriere", 1, [new SearchHit(nameof(Person), "p", "Max Muster", string.Empty, "FIB-P-1")]);
        foreach (var id in new[] { Giu, Ciu })
        {
            AddLine(id, NotificationType.SavedSearchHit, title, SavedSearchRules.Href("s"));
        }
        var counter = new CountingCommandInterceptor();
        var bell = Bell(new TestDbContextFactory(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_ctx.Connection).AddInterceptors(counter).Options), TestCache.Empty());
        var ciu = ClaimsPrincipalBuilder.Agent(Ciu).WithRank(Rank.SpecialAgent).WithDepartment(Department.Ciu).Build();

        Assert.DoesNotContain("Muster", Assert.Single(await bell.GetOwnAsync(ciu)).Title);
        Assert.Contains(counter.Commands, c => c.Contains("\"Personen\"", StringComparison.Ordinal));

        counter.Commands.Clear();
        Assert.DoesNotContain("Muster", Assert.Single(await bell.GetOwnAsync(ciu)).Title);
        Assert.DoesNotContain(counter.Commands, c => c.Contains("\"Personen\"", StringComparison.Ordinal));

        // never another reader's list
        Assert.Contains("Max Muster", Assert.Single(await bell.GetOwnAsync(GiuAgent())).Title);
    }

    [Fact]
    public async Task A_line_about_a_deleted_record_reads_like_one_about_a_closed_record()
    {
        AddPerson("closed", DocumentClassification.Leadership);
        AddLine(Giu, NotificationType.RecordModified, "Max Muster geändert", "/personen/closed");
        AddLine(Giu, NotificationType.RecordModified, "Erika Weg geändert", "/personen/purged");

        var lines = await LinesAsync(GiuAgent());

        Assert.Equal(2, lines.Count);
        Assert.Single(lines.Distinct());
        Assert.DoesNotContain("freigegeben", lines[0].Title);
    }
}
