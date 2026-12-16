using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Abductions;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Data.Entities.Watchlist;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>The record header chips load once, in parallel, and never past the visibility of the record.</summary>
public sealed class RecordHeaderServiceTests : IDisposable
{
    private static readonly ClaimsPrincipal Internal =
        ClaimsPrincipalBuilder.Agent("agent").WithRank(Rank.SpecialAgent).WithCodename("Fox");

    private static readonly ClaimsPrincipal Partner =
        ClaimsPrincipalBuilder.Agent("partner").AsPartner(PartnerAgency.LSPD, PartnerRank.Chief);

    private readonly SqliteTestContext _ctx = new();
    private readonly MemoryCache _cache = new(new MemoryCacheOptions());
    private readonly AbductionService _abductions;
    private readonly TagService _tags;
    private readonly WatchlistService _watchlist;
    private readonly ChannelShareService _shares;
    private readonly RecordHeaderService _service;

    public RecordHeaderServiceTests()
    {
        _abductions = new AbductionService(_ctx.Factory, Substitute.For<ICaseNumberService>(),
            Substitute.For<IThreatScoreService>(), Substitute.For<INotificationService>());
        _tags = new TagService(_ctx.Factory);
        _watchlist = new WatchlistService(_ctx.Factory);
        _shares = new ChannelShareService(_ctx.Factory, Substitute.For<IDiscordWebhookService>(),
            Substitute.For<IAccessLogService>(), _cache, new ChannelShareQuota(TimeProvider.System));
        _service = new RecordHeaderService(_tags, _watchlist, _shares, _abductions, _ctx.Factory,
            new RecordOpenOptions(MaxConcurrency: 1));
        using var db = _ctx.NewContext();
        db.Users.AddRange(Seed.Agent("agent"), Seed.Agent("partner"));
        db.SystemSettings.AddRange(
            new SystemSetting { Key = SystemSettingKeys.DiscordEnabled, Value = "true" },
            new SystemSetting { Key = SystemSettingKeys.SiteBaseUrl, Value = "https://fibhq.test" },
            new SystemSetting
            {
                Key = SystemSettingKeys.DiscordShareChannels,
                Value = ChannelShareRules.Serialize([new StoredShareChannel("ch1", "Ermittlungen", "https://discord.com/api/webhooks/111111111111111111/secret-token_A")]),
            });
        db.SaveChanges();
    }

    public void Dispose()
    {
        _cache.Dispose();
        _ctx.Dispose();
    }

    private string SeedPerson(string id, Action<Person>? configure = null, bool released = false)
    {
        using var db = _ctx.NewContext();
        db.People.Add(Seed.Person(id, configure: configure));
        db.Tags.AddRange(new Tag { Id = $"{id}-t1", Name = $"Beta-{id}", Colour = "Info" }, new Tag { Id = $"{id}-t2", Name = $"Alpha-{id}" });
        db.TagMappings.AddRange(
            new TagMapping { TagId = $"{id}-t1", EntityType = nameof(Person), EntityId = id },
            new TagMapping { TagId = $"{id}-t2", EntityType = nameof(Person), EntityId = id });
        db.AgentAbductions.Add(new AgentAbduction
        {
            Id = $"{id}-ab", CaseNumber = $"FIB-ENT-{id}", PerpetratorType = nameof(Person), PerpetratorId = "x",
            Timestamp = new DateTime(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc),
        });
        db.AbductionCompromises.AddRange(
            new AbductionCompromise { Id = $"{id}-c1", AbductionId = $"{id}-ab", TargetType = nameof(Person), TargetId = id, Status = CompromiseStatus.Compromised },
            new AbductionCompromise { Id = $"{id}-c2", AbductionId = $"{id}-ab", TargetType = nameof(Person), TargetId = id + "-other", Status = CompromiseStatus.Compromised });
        if (released)
        {
            db.PartnerShares.Add(new PartnerShare { EntityType = nameof(Person), EntityId = id, Agency = PartnerAgency.LSPD });
        }
        db.SaveChanges();
        return id;
    }

    [Fact]
    public async Task Header_state_matches_the_individual_services()
    {
        var id = SeedPerson("p-1", released: true);
        using (var db = _ctx.NewContext())
        {
            db.Watchlists.Add(new WatchlistEntry { AgentId = "agent", EntityType = nameof(Person), EntityId = id });
            await db.SaveChangesAsync();
        }

        var internalState = await _service.GetAsync(nameof(Person), id, Internal);
        var partnerState = await _service.GetAsync(nameof(Person), id, Partner);

        var tags = await _tags.GetForRecordAsync(nameof(Person), id);
        var active = (await _abductions.GetForTargetAsync(nameof(Person), id))
            .Where(c => c.Status == CompromiseStatus.Compromised).ToList();
        Assert.Equal(tags.Select(t => t.Id), internalState.Tags.Select(t => t.Id));
        Assert.Equal([$"Alpha-{id}", $"Beta-{id}"], internalState.Tags.Select(t => t.Name));
        Assert.Equal(await _watchlist.IsFollowedAsync(nameof(Person), id, Internal), internalState.Followed);
        Assert.True(internalState.Followed);
        Assert.Equal((await _shares.GetChannelsAsync(Internal)).Select(c => c.Id), internalState.Channels.Select(c => c.Id));
        Assert.NotEmpty(internalState.Channels);
        Assert.Equal(active.Select(c => c.CompromiseId), internalState.Compromises.Select(c => c.CompromiseId));
        Assert.Single(internalState.Compromises);

        Assert.Empty(partnerState.Tags);
        Assert.Equal(active.Select(c => c.CompromiseId), partnerState.Compromises.Select(c => c.CompromiseId));
        Assert.False(partnerState.Followed);
        Assert.Empty(partnerState.Channels);
    }

    [Fact]
    public async Task Partner_gets_no_tags_but_internal_viewer_does()
    {
        var id = SeedPerson("p-5", released: true);

        var partnerState = await _service.GetAsync(nameof(Person), id, Partner);
        var internalState = await _service.GetAsync(nameof(Person), id, Internal);

        // visible to the partner, so an empty tag list is the tag rule and not the hidden-record state
        using (var db = _ctx.NewContext())
        {
            Assert.True(await Visibility.IsRecordVisibleAsync(db, nameof(Person), id, ViewerScope.From(Partner)));
        }
        Assert.Empty(partnerState.Tags);
        Assert.Equal(2, internalState.Tags.Count);
    }

    [Fact]
    public async Task Compromises_returns_only_active_rows()
    {
        var id = SeedPerson("p-2");
        using (var db = _ctx.NewContext())
        {
            db.AgentAbductions.Add(new AgentAbduction
            {
                Id = "p-2-ab2", CaseNumber = "FIB-ENT-p-2-b", PerpetratorType = nameof(Person), PerpetratorId = "x",
                Timestamp = new DateTime(2026, 6, 2, 12, 0, 0, DateTimeKind.Utc),
            });
            db.AbductionCompromises.Add(new AbductionCompromise
            {
                Id = "p-2-cleared", AbductionId = "p-2-ab2", TargetType = nameof(Person), TargetId = id, Status = CompromiseStatus.Cleared,
            });
            await db.SaveChangesAsync();
        }

        var active = await _abductions.GetActiveForTargetAsync(nameof(Person), id);

        var row = Assert.Single(active);
        Assert.Equal("p-2-c1", row.CompromiseId);
        Assert.Equal(CompromiseStatus.Compromised, row.Status);
        Assert.Equal(2, (await _abductions.GetForTargetAsync(nameof(Person), id)).Count);
    }

    [Fact]
    public async Task Hidden_record_state_is_empty()
    {
        var classified = SeedPerson("p-3", p => p.IsClassified = true);
        var unreleased = SeedPerson("p-4");
        using (var db = _ctx.NewContext())
        {
            db.Watchlists.Add(new WatchlistEntry { AgentId = "agent", EntityType = nameof(Person), EntityId = classified });
            await db.SaveChangesAsync();
        }

        var states = new[]
        {
            await _service.GetAsync(nameof(Person), classified, Internal),
            await _service.GetAsync(nameof(Person), unreleased, Partner),
            await _service.GetAsync(nameof(Person), "missing", Internal),
        };

        Assert.All(states, s =>
        {
            Assert.Empty(s.Tags);
            Assert.Empty(s.Compromises);
            Assert.Empty(s.Channels);
            Assert.False(s.Followed);
        });
    }

    [Fact]
    public async Task Share_channels_are_known_before_the_head_arrives_for_internal_viewers_only()
    {
        Assert.True(await _service.HasShareChannelsAsync(Internal));
        Assert.False(await _service.HasShareChannelsAsync(Partner));
    }

    [Fact]
    public async Task Follow_state_comes_before_the_header_and_only_for_visible_records_of_internal_viewers()
    {
        var id = SeedPerson("p-f", released: true);
        using (var db = _ctx.NewContext())
        {
            db.Watchlists.AddRange(
                new WatchlistEntry { AgentId = "agent", EntityType = nameof(Person), EntityId = id },
                new WatchlistEntry { AgentId = "agent", EntityType = nameof(Person), EntityId = "ghost" });
            await db.SaveChangesAsync();
        }

        Assert.True(await _service.IsFollowedAsync(nameof(Person), id, Internal));
        Assert.False(await _service.IsFollowedAsync(nameof(Person), id, Partner));
        Assert.False(await _service.IsFollowedAsync(nameof(Person), "ghost", Internal));
    }

    [Fact]
    public async Task Follow_state_is_skipped_for_viewers_who_cannot_follow()
    {
        var id = SeedPerson("p-r", released: true);
        var reader = ClaimsPrincipalBuilder.Agent("agent").WithRank(Rank.SpecialAgent).AsTeamLead();
        var watchlist = Substitute.For<IWatchlistService>();
        var untouched = Substitute.For<IDbContextFactory<AppDbContext>>();
        var service = new RecordHeaderService(_tags, watchlist, _shares, _abductions, untouched,
            new RecordOpenOptions(MaxConcurrency: 1));

        Assert.False(await service.IsFollowedAsync(nameof(Person), id, reader));

        // neither the watchlist nor the visibility check (the database) is read
        await watchlist.DidNotReceiveWithAnyArgs().IsFollowedAsync(default!, default!, default!, default);
        await untouched.DidNotReceiveWithAnyArgs().CreateDbContextAsync(default);
    }

    [Fact]
    public async Task Follow_state_swallows_a_fault_in_the_visibility_check()
    {
        var failing = Substitute.For<IDbContextFactory<AppDbContext>>();
        failing.CreateDbContextAsync(Arg.Any<CancellationToken>())
            .Returns<Task<AppDbContext>>(_ => throw new InvalidOperationException("db down"));
        var service = new RecordHeaderService(_tags, _watchlist, _shares, _abductions, failing,
            new RecordOpenOptions(MaxConcurrency: 1));

        Assert.False(await service.IsFollowedAsync(nameof(Person), "p1", Internal));
    }
}
