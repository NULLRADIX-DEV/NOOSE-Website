using System.Buffers.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Notifications;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services.WebPush;

namespace NOOSE_Website.Tests.Services.WebPush;

/// <summary>Signing devices up and off, the start-up check, the switch, and delivery.</summary>
public class WebPushServiceTests
{
    private static readonly string P256dh = VapidKeyTool.Create().PublicKey;
    private static readonly string Auth = Base64Url.EncodeToString(new byte[16]);

    private sealed class FakeSender : IWebPushSender
    {
        public Queue<WebPushResult> Results { get; } = new();

        public List<(string Endpoint, string Payload, WebPushUrgency Urgency)> Sent { get; } = [];

        public HashSet<string> Broken { get; } = [];

        public Task<WebPushResult> SendAsync(WebPushTarget target, string payload, WebPushUrgency urgency,
            TimeSpan timeToLive, CancellationToken cancellationToken)
        {
            if (Broken.Contains(target.Endpoint))
            {
                throw new System.Security.Cryptography.CryptographicException("kaputter Schlüssel");
            }
            Sent.Add((target.Endpoint, payload, urgency));
            return Task.FromResult(Results.Count > 0 ? Results.Dequeue() : new WebPushResult(201));
        }
    }

    private static WebPushService NewService(SqliteTestContext ctx, FakeSender? sender = null, bool configured = true)
        => new(ctx.Factory,
            Options.Create(configured
                ? new WebPushOptions { PublicKey = P256dh, PrivateKey = "x", Subject = "https://fibhq.com" }
                : new WebPushOptions()),
            sender ?? new FakeSender(), NullLogger<WebPushService>.Instance)
        {
            RetryWaitOverride = TimeSpan.Zero,
        };

    private static PushSubscriptionInput Input(string endpoint = "https://fcm.googleapis.com/fcm/send/abc")
        => new(endpoint, P256dh, Auth, "Mozilla/5.0 (Linux; Android 14) Chrome/131.0 Mobile");

    private static void SeedAgent(SqliteTestContext ctx, string id, AgentStatus status = AgentStatus.Active)
    {
        using var db = ctx.NewContext();
        db.Users.Add(Seed.Agent(id, status: status));
        db.SaveChanges();
    }

    private static void SeedDevice(SqliteTestContext ctx, string agentId, string endpoint = "https://fcm.googleapis.com/fcm/send/abc")
    {
        using var db = ctx.NewContext();
        db.PushDevices.Add(new PushDevice
        {
            AgentId = agentId, Endpoint = endpoint, EndpointHash = PushRules.Hash(endpoint), P256dh = P256dh, Auth = Auth,
            DeviceName = "Android · Chrome", CreatedAt = DateTime.UtcNow,
        });
        db.SaveChanges();
    }

    [Fact]
    public async Task An_agent_signs_up_a_device()
    {
        using var ctx = new SqliteTestContext();
        SeedAgent(ctx, "a1");

        var view = await NewService(ctx).SubscribeAsync(ClaimsPrincipalBuilder.Agent("a1"), Input());

        Assert.Equal("Android · Chrome", view.Name);
        using var db = ctx.NewContext();
        Assert.Equal("a1", Assert.Single(db.PushDevices).AgentId);
    }

    [Fact]
    public async Task A_blocked_account_cannot_sign_up_whatever_its_claims_say()
    {
        using var ctx = new SqliteTestContext();
        SeedAgent(ctx, "a1", AgentStatus.Blocked);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => NewService(ctx).SubscribeAsync(ClaimsPrincipalBuilder.Agent("a1"), Input()));
    }

    [Fact]
    public async Task An_unknown_push_service_is_refused()
    {
        using var ctx = new SqliteTestContext();
        SeedAgent(ctx, "a1");

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => NewService(ctx).SubscribeAsync(ClaimsPrincipalBuilder.Agent("a1"), Input("https://localhost/push")));
    }

    [Fact]
    public async Task One_endpoint_belongs_to_one_account()
    {
        using var ctx = new SqliteTestContext();
        SeedAgent(ctx, "a1");
        SeedAgent(ctx, "a2");
        SeedDevice(ctx, "a1");

        await NewService(ctx).SubscribeAsync(ClaimsPrincipalBuilder.Agent("a2"), Input());

        using var db = ctx.NewContext();
        Assert.Equal("a2", Assert.Single(db.PushDevices).AgentId);
    }

    [Fact]
    public async Task The_eleventh_device_pushes_out_the_oldest()
    {
        using var ctx = new SqliteTestContext();
        SeedAgent(ctx, "a1");
        for (var i = 0; i < PushRules.MaxDevices; i++)
        {
            SeedDevice(ctx, "a1", $"https://fcm.googleapis.com/fcm/send/{i}");
        }

        await NewService(ctx).SubscribeAsync(ClaimsPrincipalBuilder.Agent("a1"), Input("https://fcm.googleapis.com/fcm/send/new"));

        using var db = ctx.NewContext();
        Assert.Equal(PushRules.MaxDevices, db.PushDevices.Count());
        Assert.Contains(db.PushDevices, d => d.Endpoint.EndsWith("/new"));
    }

    [Fact]
    public async Task The_start_up_check_drops_another_accounts_device()
    {
        using var ctx = new SqliteTestContext();
        SeedAgent(ctx, "a1");
        SeedAgent(ctx, "a2");
        SeedDevice(ctx, "a1");

        var result = await NewService(ctx).ReconcileAsync(ClaimsPrincipalBuilder.Agent("a2"), Input(), ownedHere: false);

        Assert.Equal(PushReconcileResult.Dropped, result);
        using var db = ctx.NewContext();
        Assert.Empty(db.PushDevices);
    }

    [Fact]
    public async Task The_start_up_check_keeps_the_own_device()
    {
        using var ctx = new SqliteTestContext();
        SeedAgent(ctx, "a1");
        SeedDevice(ctx, "a1");

        var result = await NewService(ctx).ReconcileAsync(ClaimsPrincipalBuilder.Agent("a1"), Input(), ownedHere: false);

        Assert.Equal(PushReconcileResult.Kept, result);
    }

    [Theory]
    [InlineData(true, PushReconcileResult.Registered, 1)]
    [InlineData(false, PushReconcileResult.Dropped, 0)]
    public async Task A_lost_device_comes_back_only_for_the_account_that_switched_it_on(bool ownedHere,
        PushReconcileResult expected, int rows)
    {
        using var ctx = new SqliteTestContext();
        SeedAgent(ctx, "a1");

        var result = await NewService(ctx).ReconcileAsync(ClaimsPrincipalBuilder.Agent("a1"), Input(), ownedHere);

        Assert.Equal(expected, result);
        using var db = ctx.NewContext();
        Assert.Equal(rows, db.PushDevices.Count());
    }

    [Fact]
    public async Task A_key_change_retires_the_old_endpoint_of_this_account_only()
    {
        using var ctx = new SqliteTestContext();
        SeedAgent(ctx, "a1");
        SeedAgent(ctx, "a2");
        SeedDevice(ctx, "a1", "https://fcm.googleapis.com/fcm/send/alt");
        SeedDevice(ctx, "a2", "https://fcm.googleapis.com/fcm/send/fremd");

        var result = await NewService(ctx).ReconcileAsync(ClaimsPrincipalBuilder.Agent("a1"),
            Input("https://fcm.googleapis.com/fcm/send/neu"), ownedHere: true,
            replacedHash: PushRules.Hash("https://fcm.googleapis.com/fcm/send/alt"));
        await NewService(ctx).ReconcileAsync(ClaimsPrincipalBuilder.Agent("a1"),
            Input("https://fcm.googleapis.com/fcm/send/neu"), ownedHere: true,
            replacedHash: PushRules.Hash("https://fcm.googleapis.com/fcm/send/fremd"));

        Assert.Equal(PushReconcileResult.Registered, result);
        using var db = ctx.NewContext();
        Assert.Equal(["https://fcm.googleapis.com/fcm/send/fremd", "https://fcm.googleapis.com/fcm/send/neu"],
            db.PushDevices.Select(d => d.Endpoint).OrderBy(e => e).ToList());
    }

    [Fact]
    public async Task A_broken_device_never_stops_the_others()
    {
        using var ctx = new SqliteTestContext();
        SeedAgent(ctx, "a1");
        SeedDevice(ctx, "a1", "https://fcm.googleapis.com/fcm/send/kaputt");
        SeedDevice(ctx, "a1", "https://fcm.googleapis.com/fcm/send/heil");
        var sender = new FakeSender();
        sender.Broken.Add("https://fcm.googleapis.com/fcm/send/kaputt");

        await NewService(ctx, sender).DeliverAsync(PushRules.ForBell("a1", NotificationType.Mention, "Neue Nachricht", "/chat/1"));

        Assert.Equal(["https://fcm.googleapis.com/fcm/send/heil"], sender.Sent.Select(s => s.Endpoint).ToList());
        using var db = ctx.NewContext();
        Assert.NotNull(db.PushDevices.Single(d => d.Endpoint.EndsWith("heil")).LastDeliveredAt);
        Assert.Equal(2, db.PushDevices.Count());
    }

    [Fact]
    public async Task Signing_out_drops_only_the_own_device()
    {
        using var ctx = new SqliteTestContext();
        SeedAgent(ctx, "a1");
        SeedAgent(ctx, "a2");
        SeedDevice(ctx, "a1", "https://fcm.googleapis.com/fcm/send/eins");
        SeedDevice(ctx, "a2", "https://fcm.googleapis.com/fcm/send/zwei");
        var service = NewService(ctx);

        await service.RemoveOnSignOutAsync("a1", PushRules.Hash("https://fcm.googleapis.com/fcm/send/zwei"));
        await service.RemoveOnSignOutAsync("a1", PushRules.Hash("https://fcm.googleapis.com/fcm/send/eins"));

        using var db = ctx.NewContext();
        Assert.Equal("a2", Assert.Single(db.PushDevices).AgentId);
    }

    [Fact]
    public async Task The_switch_is_on_until_set_off()
    {
        using var ctx = new SqliteTestContext();
        var service = NewService(ctx);
        Assert.True(await service.ActiveAsync());

        using (var db = ctx.NewContext())
        {
            db.SystemSettings.Add(new SystemSetting { Key = SystemSettingKeys.WebPushActive, Value = "false" });
            db.SaveChanges();
        }

        Assert.False(await service.ActiveAsync());
    }

    [Fact]
    public async Task Without_keys_nothing_is_active()
    {
        using var ctx = new SqliteTestContext();
        Assert.False(await NewService(ctx, configured: false).ActiveAsync());
    }

    [Fact]
    public async Task Only_admins_flip_the_switch()
    {
        using var ctx = new SqliteTestContext();
        await Assert.ThrowsAnyAsync<Exception>(
            () => NewService(ctx).SaveSwitchAsync(false, ClaimsPrincipalBuilder.Agent("a1")));
    }

    private static WebPushJob Job(string agentId = "a1")
        => PushRules.ForBell(agentId, NotificationType.Mention, "Du wurdest erwähnt", "/personen/1");

    [Fact]
    public async Task A_gone_device_is_deleted()
    {
        using var ctx = new SqliteTestContext();
        SeedAgent(ctx, "a1");
        SeedDevice(ctx, "a1");
        var sender = new FakeSender();
        sender.Results.Enqueue(new WebPushResult(410));

        await NewService(ctx, sender).DeliverAsync(Job());

        using var db = ctx.NewContext();
        Assert.Empty(db.PushDevices);
    }

    [Fact]
    public async Task Too_many_requests_retries_once()
    {
        using var ctx = new SqliteTestContext();
        SeedAgent(ctx, "a1");
        SeedDevice(ctx, "a1");
        var sender = new FakeSender();
        sender.Results.Enqueue(new WebPushResult(429, TimeSpan.FromSeconds(1)));
        sender.Results.Enqueue(new WebPushResult(429));

        await NewService(ctx, sender).DeliverAsync(Job());

        Assert.Equal(2, sender.Sent.Count);
        using var db = ctx.NewContext();
        // kept for later
        Assert.Null(Assert.Single(db.PushDevices).LastDeliveredAt);
    }

    [Fact]
    public async Task A_delivery_is_stamped()
    {
        using var ctx = new SqliteTestContext();
        SeedAgent(ctx, "a1");
        SeedDevice(ctx, "a1");
        var sender = new FakeSender();

        await NewService(ctx, sender).DeliverAsync(Job());

        var sent = Assert.Single(sender.Sent);
        var payload = System.Text.Json.JsonDocument.Parse(sent.Payload).RootElement;
        Assert.Equal("Du wurdest erwähnt", payload.GetProperty("body").GetString());
        Assert.Equal("/personen/1", payload.GetProperty("url").GetString());
        using var db = ctx.NewContext();
        Assert.NotNull(Assert.Single(db.PushDevices).LastDeliveredAt);
    }

    [Theory]
    [InlineData(AgentStatus.Blocked)]
    [InlineData(AgentStatus.Terminated)]
    public async Task A_locked_account_gets_nothing_but_keeps_its_device(AgentStatus status)
    {
        using var ctx = new SqliteTestContext();
        SeedAgent(ctx, "a1", status);
        SeedDevice(ctx, "a1");
        var sender = new FakeSender();

        await NewService(ctx, sender).DeliverAsync(Job());

        Assert.Empty(sender.Sent);
        using var db = ctx.NewContext();
        Assert.Single(db.PushDevices);
    }

    [Fact]
    public async Task Switched_off_sends_nothing()
    {
        using var ctx = new SqliteTestContext();
        SeedAgent(ctx, "a1");
        SeedDevice(ctx, "a1");
        using (var db = ctx.NewContext())
        {
            db.SystemSettings.Add(new SystemSetting { Key = SystemSettingKeys.WebPushActive, Value = "false" });
            db.SaveChanges();
        }
        var sender = new FakeSender();

        await NewService(ctx, sender).DeliverAsync(Job());

        Assert.Empty(sender.Sent);
    }

    [Fact]
    public async Task A_device_outside_the_allowlist_is_dropped_before_any_request()
    {
        using var ctx = new SqliteTestContext();
        SeedAgent(ctx, "a1");
        SeedDevice(ctx, "a1", "https://intern.example/push");
        var sender = new FakeSender();

        await NewService(ctx, sender).DeliverAsync(Job());

        Assert.Empty(sender.Sent);
        using var db = ctx.NewContext();
        Assert.Empty(db.PushDevices);
    }

    [Fact]
    public async Task A_test_push_goes_out_at_most_once_a_minute()
    {
        using var ctx = new SqliteTestContext();
        SeedAgent(ctx, "test-minute");
        SeedDevice(ctx, "test-minute");
        string id;
        using (var db = ctx.NewContext())
        {
            id = db.PushDevices.Single().Id;
        }
        var sender = new FakeSender();
        var service = NewService(ctx, sender);

        Assert.True(await service.SendTestAsync(ClaimsPrincipalBuilder.Agent("test-minute"), id));
        Assert.False(await service.SendTestAsync(ClaimsPrincipalBuilder.Agent("test-minute"), id));
        Assert.Single(sender.Sent);
    }
}
