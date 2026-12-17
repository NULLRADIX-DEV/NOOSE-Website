using System.Collections.Frozen;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using NSubstitute;
using NOOSE_Website.Components.Layout;
using NOOSE_Website.Data.Entities;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Navigation;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Services;

/// <summary>Prerender loads the layout once; the circuit adopts the copy but never another viewer's or its rights.</summary>
public sealed class PrerenderGateTests
{
    private static readonly SystemConfiguration Configuration = new(false, null, "Hinweis", BannerLevels.Warning,
        "#112233", null, null, "logo.png", "image/png", false, HazardLevel.Critical, 5, 2, 3);

    private readonly ISystemSettingService _settings = Substitute.For<ISystemSettingService>();
    private readonly INavPreferencesService _navPrefs = Substitute.For<INavPreferencesService>();
    private readonly IAgentManagementService _agents = Substitute.For<IAgentManagementService>();
    private readonly INotificationService _notifications = Substitute.For<INotificationService>();
    private readonly IPartnerVisibilityPolicyService _partnerPolicy = Substitute.For<IPartnerVisibilityPolicyService>();
    private readonly IPartnerAgencyProfileService _partnerProfiles = Substitute.For<IPartnerAgencyProfileService>();
    private readonly ManualTimeProvider _clock = new(new DateTimeOffset(2026, 12, 16, 12, 0, 0, TimeSpan.Zero));

    public PrerenderGateTests()
    {
        _settings.GetAsync(Arg.Any<CancellationToken>()).Returns(Configuration);
        _navPrefs.GetAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call => new NavPreferences { DrawerOpen = false, LastArea = call.Arg<string>() });
        _agents.FindAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call => new Agent { Id = call.Arg<string>(), AvatarFileName = call.Arg<string>() + ".png" });
        _notifications.GetUnreadCountAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>()).Returns(4);
    }

    private LayoutSnapshotLoader NewLoader()
        => new(_settings, _navPrefs, _agents, _notifications, _partnerPolicy, _partnerProfiles, _clock);

    // page payload
    private static LayoutSnapshot RoundTrip(LayoutSnapshot snapshot)
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        return JsonSerializer.Deserialize<LayoutSnapshot>(JsonSerializer.Serialize(snapshot, options), options)!;
    }

    [Fact]
    public void Prerender_reports_true_before_interactive_and_false_after()
    {
        var server = new InteractiveServerRenderMode();

        Assert.True(new PrerenderGate(new RendererInfo("Static", false), server).IsPrerendering);
        Assert.False(new PrerenderGate(new RendererInfo("Server", true), server).IsPrerendering);
        // static-only page
        Assert.False(new PrerenderGate(new RendererInfo("Static", false), null).IsPrerendering);
    }

    [Fact]
    public async Task Prerender_plus_circuit_run_each_loader_once()
    {
        ClaimsPrincipal user = ClaimsPrincipalBuilder.Agent("a1");

        // prerender scope
        var prerender = NewLoader();
        var loaded = await prerender.LoadAsync(user);
        Assert.True(prerender.TryJoin(user, out var menu));
        Assert.True(prerender.TryJoin(user, out var bell));
        Assert.Same(loaded, await menu);
        Assert.Same(loaded, await bell);
        Assert.True(LayoutSnapshotLoader.Persistable(user));

        // circuit scope
        var circuit = NewLoader();
        var adopted = await circuit.AdoptAsync(RoundTrip(loaded), user);
        Assert.True(circuit.TryJoin(user, out var circuitBell));
        Assert.Same(adopted, await circuitBell);
        Assert.False(circuit.IsStale(adopted));

        await _settings.Received(1).GetAsync(Arg.Any<CancellationToken>());
        await _navPrefs.Received(1).GetAsync("a1", Arg.Any<CancellationToken>());
        await _agents.Received(1).FindAsync("a1", Arg.Any<CancellationToken>());
        await _notifications.Received(1).GetUnreadCountAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<CancellationToken>());

        Assert.Equal(Configuration, adopted.Configuration);
        Assert.Equal("/dateien/agenten/profilbild/a1.png", adopted.AvatarUrl);
        Assert.False(adopted.Prefs.DrawerOpen);
        Assert.Equal(4, adopted.Unread);
        Assert.Equal("a1", adopted.AgentId);
    }

    [Fact]
    public async Task Partner_snapshot_keeps_the_partner_allowlist()
    {
        ClaimsPrincipal partner = ClaimsPrincipalBuilder.Agent("p1").AsPartner(PartnerAgency.LSPD, PartnerRank.Member);
        _partnerPolicy.GetAllowedTypesAsync(partner, Arg.Any<CancellationToken>())
            .Returns(new HashSet<string> { "Person" }.ToFrozenSet());
        _partnerProfiles.GetFeaturesAsync(partner, Arg.Any<CancellationToken>()).Returns(PartnerFeature.Graph);

        var loaded = await NewLoader().LoadAsync(partner);
        Assert.True(loaded.IsPartner);
        Assert.NotNull(loaded.AllowedPartnerTypes);
        Assert.Equal(["Person"], loaded.AllowedPartnerTypes);
        Assert.Equal(PartnerFeature.Graph, loaded.PartnerFeatures);

        // release withdrawn meanwhile
        _partnerPolicy.GetAllowedTypesAsync(partner, Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>().ToFrozenSet());
        _partnerProfiles.GetFeaturesAsync(partner, Arg.Any<CancellationToken>()).Returns(PartnerFeature.None);
        var persisted = RoundTrip(loaded) with
        {
            IsPartner = false,
            AllowedPartnerTypes = ["Person", "Case"],
            PartnerFeatures = PartnerFeature.Graph | PartnerFeature.Radio,
        };

        var adopted = await NewLoader().AdoptAsync(persisted, partner);

        // rights from services
        Assert.True(adopted.IsPartner);
        Assert.NotNull(adopted.AllowedPartnerTypes);
        Assert.Empty(adopted.AllowedPartnerTypes);
        Assert.Equal(PartnerFeature.None, adopted.PartnerFeatures);
        await _navPrefs.Received(1).GetAsync("p1", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Snapshot_never_crosses_users()
    {
        ClaimsPrincipal a = ClaimsPrincipalBuilder.Agent("a1");
        ClaimsPrincipal b = ClaimsPrincipalBuilder.Agent("b2");
        var ofA = RoundTrip(await NewLoader().LoadAsync(a));

        var circuit = NewLoader();
        var adopted = await circuit.AdoptAsync(ofA, b);

        Assert.Equal("b2", adopted.AgentId);
        Assert.Equal("b2", adopted.Prefs.LastArea);
        Assert.Equal("/dateien/agenten/profilbild/b2.png", adopted.AvatarUrl);
        Assert.False(circuit.TryJoin(a, out _));
        await _agents.Received(1).FindAsync("b2", Arg.Any<CancellationToken>());

        // ownerless copy
        var orphan = NewLoader();
        var fresh = await orphan.AdoptAsync(ofA with { AgentId = "" }, a);
        Assert.Equal("a1", fresh.AgentId);
        await _agents.Received(2).FindAsync("a1", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Anonymous_and_demo_snapshots_are_never_persisted()
    {
        var anonymous = ClaimsPrincipalBuilder.Anonymous();
        ClaimsPrincipal demo = ClaimsPrincipalBuilder.Agent(DemoIdentity.AgentId).AsDemo();

        Assert.False(LayoutSnapshotLoader.Persistable(anonymous));
        Assert.False(LayoutSnapshotLoader.Persistable(demo));

        var loaded = await NewLoader().LoadAsync(anonymous);
        Assert.Equal(Configuration, loaded.Configuration);
        await _navPrefs.DidNotReceiveWithAnyArgs().GetAsync(default!, default);
        await _notifications.DidNotReceiveWithAnyArgs().GetUnreadCountAsync(default!, default);

        // demo never adopted
        var ofDemo = RoundTrip(await NewLoader().LoadAsync(demo));
        await NewLoader().AdoptAsync(ofDemo, demo);
        await _navPrefs.Received(2).GetAsync(DemoIdentity.AgentId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Snapshot_older_than_thirty_seconds_is_stale()
    {
        ClaimsPrincipal user = ClaimsPrincipalBuilder.Agent("a1");
        var loader = NewLoader();
        var adopted = await loader.AdoptAsync(RoundTrip(await NewLoader().LoadAsync(user)), user);

        _clock.Advance(TimeSpan.FromSeconds(29));
        Assert.False(loader.IsStale(adopted));
        _clock.Advance(TimeSpan.FromSeconds(2));
        Assert.True(loader.IsStale(adopted));

        var refreshed = await loader.RefreshAsync(user);
        Assert.False(loader.IsStale(refreshed));
        Assert.True(loader.TryJoin(user, out var joined));
        Assert.Same(refreshed, await joined);
        await _settings.Received(2).GetAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Snapshot_load_that_failed_is_never_joined()
    {
        ClaimsPrincipal user = ClaimsPrincipalBuilder.Agent("a1");
        _settings.GetAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromException<SystemConfiguration>(new InvalidOperationException("db down")), Task.FromResult(Configuration));
        var loader = NewLoader();

        await Assert.ThrowsAsync<InvalidOperationException>(() => loader.RefreshAsync(user));

        Assert.False(loader.TryJoin(user, out _));
        // next load joins
        var fresh = await loader.RefreshAsync(user);
        Assert.True(loader.TryJoin(user, out var joined));
        Assert.Same(fresh, await joined);
    }

    [Fact]
    public async Task Snapshot_load_that_was_cancelled_is_never_joined()
    {
        ClaimsPrincipal user = ClaimsPrincipalBuilder.Agent("a1");
        _settings.GetAsync(Arg.Any<CancellationToken>()).Returns(Task.FromCanceled<SystemConfiguration>(new CancellationToken(true)));
        var loader = NewLoader();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => loader.LoadAsync(user));

        Assert.False(loader.TryJoin(user, out _));
    }

    [Fact]
    public async Task Snapshot_joiner_of_a_load_that_fails_later_loads_its_own()
    {
        ClaimsPrincipal partner = ClaimsPrincipalBuilder.Agent("p1").AsPartner(PartnerAgency.LSPD, PartnerRank.Member);
        _partnerPolicy.GetAllowedTypesAsync(partner, Arg.Any<CancellationToken>())
            .Returns(new HashSet<string> { "Person" }.ToFrozenSet());
        var hiccup = new TaskCompletionSource<SystemConfiguration>();
        _settings.GetAsync(Arg.Any<CancellationToken>()).Returns(hiccup.Task, Task.FromResult(Configuration));
        var loader = NewLoader();
        var layout = loader.LoadAsync(partner);

        Assert.True(loader.TryJoin(partner, out var bell));
        hiccup.SetException(new InvalidOperationException("db down"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => layout);
        var own = await bell;
        Assert.Equal(Configuration, own.Configuration);
        // rights from services
        Assert.Equal(["Person"], own.AllowedPartnerTypes!);
        await _partnerPolicy.Received(1).GetAllowedTypesAsync(partner, Arg.Any<CancellationToken>());
        Assert.False(loader.TryJoin(partner, out _));
    }

    [Fact]
    public async Task Snapshot_is_adopted_once_per_circuit()
    {
        ClaimsPrincipal user = ClaimsPrincipalBuilder.Agent("a1");
        var persisted = RoundTrip(await NewLoader().LoadAsync(user));
        var circuit = NewLoader();

        await circuit.AdoptAsync(persisted, user);
        // layout built again
        var second = await circuit.AdoptAsync(persisted, user);

        Assert.False(circuit.IsStale(second));
        await _settings.Received(2).GetAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Snapshot_survives_the_json_round_trip()
    {
        ClaimsPrincipal user = ClaimsPrincipalBuilder.Agent("a1");
        var loaded = await NewLoader().LoadAsync(user);
        loaded.Prefs.Favorites.Add(new NavFavorite("page", "personen", null, null, "Personen", "/personen", "icon"));

        var restored = RoundTrip(loaded);

        Assert.Equal(loaded.Configuration, restored.Configuration);
        Assert.True(restored.Configuration.HasLogo);
        Assert.Equal(loaded.AvatarUrl, restored.AvatarUrl);
        Assert.Equal(loaded.Unread, restored.Unread);
        Assert.Equal(loaded.AgentId, restored.AgentId);
        Assert.Equal(loaded.TakenAtUtc, restored.TakenAtUtc);
        Assert.Equal(loaded.Prefs.Favorites, restored.Prefs.Favorites);
        Assert.Equal(loaded.Prefs.DrawerOpen, restored.Prefs.DrawerOpen);
    }
}
