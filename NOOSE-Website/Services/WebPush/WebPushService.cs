using System.Collections.Concurrent;
using System.Net;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Notifications;
using NOOSE_Website.Models.Common;

namespace NOOSE_Website.Services.WebPush;

/// <summary>What the browser handed over after <c>pushManager.subscribe</c>.</summary>
public sealed record PushSubscriptionInput(string Endpoint, string P256dh, string Auth, string? UserAgent)
{
    // keys stay out
    public override string ToString() => "PushSubscriptionInput";
}

/// <summary>One device as the profile lists it.</summary>
public sealed record PushDeviceView(string Id, string Name, DateTime CreatedAt, DateTime? LastDeliveredAt, string EndpointHash);

/// <summary>Whether this account may switch push on here, and its devices.</summary>
public sealed record PushPanelState(bool Available, string? PublicKey, string OwnerTag, IReadOnlyList<PushDeviceView> Devices);

/// <summary>What the start-up check found for this browser's subscription.</summary>
public enum PushReconcileResult
{
    /// <summary>Nothing to do in the browser.</summary>
    Kept,

    /// <summary>Signed up again on the server.</summary>
    Registered,

    /// <summary>Not this account's: the browser unsubscribes.</summary>
    Dropped,
}

/// <summary>Devices, the admin switch, and delivery of queued pushes.</summary>
public interface IWebPushService
{
    /// <summary>Keys set and switch on.</summary>
    Task<bool> ActiveAsync(CancellationToken cancellationToken = default);

    /// <summary>The stored switch; a missing row is on.</summary>
    Task<bool> SwitchOnAsync(CancellationToken cancellationToken = default);

    Task SaveSwitchAsync(bool on, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    bool Configured { get; }

    Task<PushPanelState> GetPanelAsync(ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    Task<PushDeviceView> SubscribeAsync(ClaimsPrincipal actor, PushSubscriptionInput input, CancellationToken cancellationToken = default);

    Task RemoveAsync(ClaimsPrincipal actor, string deviceId, CancellationToken cancellationToken = default);

    /// <summary>False when the last test is less than a minute old.</summary>
    Task<bool> SendTestAsync(ClaimsPrincipal actor, string deviceId, CancellationToken cancellationToken = default);

    /// <summary>Checks this browser's subscription; <paramref name="replacedHash"/> is the endpoint a key change retired.</summary>
    Task<PushReconcileResult> ReconcileAsync(ClaimsPrincipal actor, PushSubscriptionInput input, bool ownedHere,
        string? replacedHash = null, CancellationToken cancellationToken = default);

    /// <summary>Drops the signed-out device, only if it is this account's.</summary>
    Task RemoveOnSignOutAsync(string? agentId, string? endpointHash, CancellationToken cancellationToken = default);

    Task DeliverAsync(WebPushJob job, CancellationToken cancellationToken = default);
}

/// <inheritdoc cref="IWebPushService" />
public sealed class WebPushService(
    IDbContextFactory<AppDbContext> dbFactory,
    IOptions<WebPushOptions> options,
    IWebPushSender sender,
    ILogger<WebPushService> logger) : IWebPushService
{
    /// <summary>Cookie push.js sets to this browser's endpoint hash; the sign-out reads it.</summary>
    public const string DeviceCookie = "noose-push";

    /// <summary>Time limit of one send.</summary>
    public static readonly TimeSpan SendTimeout = TimeSpan.FromSeconds(10);

    /// <summary>Longest wait before the one retry.</summary>
    public static readonly TimeSpan MaxRetryWait = TimeSpan.FromSeconds(60);

    private static readonly TimeSpan TestInterval = TimeSpan.FromMinutes(1);
    private static readonly ConcurrentDictionary<string, DateTime> LastTest = new(StringComparer.Ordinal);
    private static DateTime _lastAuthWarning = DateTime.MinValue;

    private static readonly JsonSerializerOptions PayloadJson = new(JsonSerializerDefaults.Web);

    /// <summary>Wait before the retry; tests set it to zero.</summary>
    public TimeSpan? RetryWaitOverride { get; init; }

    public bool Configured => options.Value.IsConfigured;

    public async Task<bool> ActiveAsync(CancellationToken cancellationToken = default)
        => Configured && await SwitchOnAsync(cancellationToken);

    public async Task<bool> SwitchOnAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await SwitchOnAsync(db, cancellationToken);
    }

    private static async Task<bool> SwitchOnAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        var raw = await db.SystemSettings.AsNoTracking()
            .Where(s => s.Key == SystemSettingKeys.WebPushActive)
            .Select(s => s.Value)
            .FirstOrDefaultAsync(cancellationToken);
        return !string.Equals(raw?.Trim(), "false", StringComparison.OrdinalIgnoreCase);
    }

    public async Task SaveSwitchAsync(bool on, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);
        Permission.RequireAdmin(actor);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var row = await db.SystemSettings.FirstOrDefaultAsync(s => s.Key == SystemSettingKeys.WebPushActive, cancellationToken);
        var value = on ? "true" : "false";
        if (row is null)
        {
            db.SystemSettings.Add(new SystemSetting { Key = SystemSettingKeys.WebPushActive, Value = value });
        }
        else
        {
            row.Value = value;
        }
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Marks this browser as signed up by this account; a hash, so no id sits in the browser.</summary>
    public static string OwnerTag(string agentId) => PushRules.Hash("owner:" + agentId)[..16];

    public async Task<PushPanelState> GetPanelAsync(ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        var agentId = actor.GetAgentId() ?? string.Empty;
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var available = Configured && await SwitchOnAsync(db, cancellationToken) && await MayHoldAsync(db, agentId, cancellationToken);
        var devices = agentId.Length == 0
            ? []
            : await db.PushDevices.AsNoTracking()
                .Where(d => d.AgentId == agentId)
                .OrderByDescending(d => d.CreatedAt)
                .Select(d => new PushDeviceView(d.Id, d.DeviceName, d.CreatedAt, d.LastDeliveredAt, d.EndpointHash))
                .ToListAsync(cancellationToken);
        return new PushPanelState(available, available ? options.Value.PublicKey : null, OwnerTag(agentId), devices);
    }

    public async Task<PushDeviceView> SubscribeAsync(ClaimsPrincipal actor, PushSubscriptionInput input,
        CancellationToken cancellationToken = default)
    {
        var agentId = actor.GetAgentId() ?? string.Empty;
        Validate(input);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!Configured || !await SwitchOnAsync(db, cancellationToken) || !await MayHoldAsync(db, agentId, cancellationToken))
        {
            throw new UnauthorizedAccessException("Handy-Benachrichtigungen stehen für dieses Konto nicht zur Verfügung.");
        }
        var device = await UpsertAsync(db, agentId, input, cancellationToken);
        return new PushDeviceView(device.Id, device.DeviceName, device.CreatedAt, device.LastDeliveredAt, device.EndpointHash);
    }

    public async Task RemoveAsync(ClaimsPrincipal actor, string deviceId, CancellationToken cancellationToken = default)
    {
        var agentId = actor.GetAgentId() ?? string.Empty;
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await db.PushDevices.Where(d => d.Id == deviceId && d.AgentId == agentId).ExecuteDeleteAsync(cancellationToken);
    }

    public async Task<bool> SendTestAsync(ClaimsPrincipal actor, string deviceId, CancellationToken cancellationToken = default)
    {
        var agentId = actor.GetAgentId() ?? string.Empty;
        var now = DateTime.UtcNow;
        if (LastTest.TryGetValue(agentId, out var last) && now - last < TestInterval)
        {
            return false;
        }

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!Configured || !await SwitchOnAsync(db, cancellationToken) || !await MayHoldAsync(db, agentId, cancellationToken))
        {
            return false;
        }
        var device = await db.PushDevices.FirstOrDefaultAsync(d => d.Id == deviceId && d.AgentId == agentId, cancellationToken);
        if (device is null)
        {
            return false;
        }
        LastTest[agentId] = now;
        var job = new WebPushJob(agentId, "FIB", "Testnachricht: Handy-Benachrichtigungen kommen an.", "/profil?tab=handy-app",
            "Test", WebPushUrgency.Normal, TimeSpan.FromMinutes(10));
        await SendToAsync(db, [device], job, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<PushReconcileResult> ReconcileAsync(ClaimsPrincipal actor, PushSubscriptionInput input, bool ownedHere,
        string? replacedHash = null, CancellationToken cancellationToken = default)
    {
        var agentId = actor.GetAgentId() ?? string.Empty;
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (PushRules.IsHash(replacedHash) && agentId.Length > 0)
        {
            // retired by key change
            await db.PushDevices.Where(d => d.EndpointHash == replacedHash && d.AgentId == agentId)
                .ExecuteDeleteAsync(cancellationToken);
        }
        if (!IsValid(input))
        {
            return PushReconcileResult.Dropped;
        }
        var hash = PushRules.Hash(input.Endpoint);
        var row = await db.PushDevices.FirstOrDefaultAsync(d => d.EndpointHash == hash, cancellationToken);
        if (row is not null && row.AgentId != agentId)
        {
            // someone else signed in here
            db.PushDevices.Remove(row);
            await db.SaveChangesAsync(cancellationToken);
            return PushReconcileResult.Dropped;
        }
        if (row is not null)
        {
            if (row.P256dh != input.P256dh || row.Auth != input.Auth)
            {
                row.P256dh = input.P256dh;
                row.Auth = input.Auth;
                await db.SaveChangesAsync(cancellationToken);
            }
            return PushReconcileResult.Kept;
        }
        if (!ownedHere)
        {
            return PushReconcileResult.Dropped;
        }
        if (!Configured || !await SwitchOnAsync(db, cancellationToken) || !await MayHoldAsync(db, agentId, cancellationToken))
        {
            return PushReconcileResult.Kept;
        }
        // endpoint changed or lost
        await UpsertAsync(db, agentId, input, cancellationToken);
        return PushReconcileResult.Registered;
    }

    public async Task RemoveOnSignOutAsync(string? agentId, string? endpointHash, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(agentId) || !PushRules.IsHash(endpointHash))
        {
            return;
        }
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await db.PushDevices.Where(d => d.EndpointHash == endpointHash && d.AgentId == agentId).ExecuteDeleteAsync(cancellationToken);
    }

    public async Task DeliverAsync(WebPushJob job, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!Configured || !await SwitchOnAsync(db, cancellationToken) || !await MayHoldAsync(db, job.AgentId, cancellationToken))
        {
            return;
        }
        var devices = await db.PushDevices.Where(d => d.AgentId == job.AgentId).ToListAsync(cancellationToken);
        if (devices.Count == 0)
        {
            return;
        }
        await SendToAsync(db, devices, job, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>The JSON the service worker reads.</summary>
    public static string Payload(WebPushJob job, string? body = null)
        => JsonSerializer.Serialize(new
        {
            title = job.Title,
            body = body ?? job.Body,
            url = PushRules.Link(job.Href),
            tag = job.Tag,
            renotify = job.Renotify,
        }, PayloadJson);

    private async Task SendToAsync(AppDbContext db, IReadOnlyList<PushDevice> devices, WebPushJob job,
        CancellationToken cancellationToken)
    {
        foreach (var device in devices)
        {
            // the allowlist may have changed
            if (!PushRules.IsAllowedEndpoint(device.Endpoint))
            {
                db.PushDevices.Remove(device);
                continue;
            }
            var target = new WebPushTarget(device.Endpoint, device.P256dh, device.Auth);
            WebPushResult result;
            try
            {
                result = await SendOnceAsync(target, Payload(job), job, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                // others still go
                logger.LogWarning("Push for agent {AgentId} failed ({Error}).", job.AgentId, ex.GetType().Name);
                continue;
            }
            if (result.StatusCode == (int)HttpStatusCode.RequestEntityTooLarge)
            {
                result = await SendOnceAsync(target, Payload(job, PushRules.Body(job.Body[..Math.Min(job.Body.Length, 80)])),
                    job, cancellationToken);
            }
            else if (result.StatusCode is 429 or >= 500 or 0)
            {
                var wait = RetryWaitOverride ?? result.RetryAfter ?? TimeSpan.FromSeconds(5);
                await Task.Delay(wait < TimeSpan.Zero ? TimeSpan.Zero : wait > MaxRetryWait ? MaxRetryWait : wait, cancellationToken);
                result = await SendOnceAsync(target, Payload(job), job, cancellationToken);
            }

            if (result.Delivered)
            {
                device.LastDeliveredAt = DateTime.UtcNow;
            }
            else if (result.StatusCode is 404 or 410)
            {
                // gone at the push service
                db.PushDevices.Remove(device);
            }
            else if (result.StatusCode is 401 or 403)
            {
                if (DateTime.UtcNow - _lastAuthWarning > TimeSpan.FromHours(1))
                {
                    _lastAuthWarning = DateTime.UtcNow;
                    logger.LogWarning("Push service refused the VAPID keys ({Status}); check WebPush settings.", result.StatusCode);
                }
            }
            else
            {
                // never endpoint or text
                logger.LogInformation("Push for agent {AgentId} not delivered ({Status}).", job.AgentId, result.StatusCode);
            }
        }
    }

    private async Task<WebPushResult> SendOnceAsync(WebPushTarget target, string payload, WebPushJob job,
        CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(SendTimeout);
        try
        {
            return await sender.SendAsync(target, payload, job.Urgency, job.TimeToLive, timeout.Token);
        }
        catch (Exception ex) when (ex is HttpRequestException || (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            // network or timeout
            return new WebPushResult(0);
        }
    }

    private static async Task<PushDevice> UpsertAsync(AppDbContext db, string agentId, PushSubscriptionInput input,
        CancellationToken cancellationToken)
    {
        var hash = PushRules.Hash(input.Endpoint);
        var device = await db.PushDevices.FirstOrDefaultAsync(d => d.EndpointHash == hash, cancellationToken);
        if (device is null)
        {
            device = new PushDevice { EndpointHash = hash, Endpoint = input.Endpoint, CreatedAt = DateTime.UtcNow };
            db.PushDevices.Add(device);
        }
        else if (device.AgentId != agentId)
        {
            // one endpoint, one account
            device.CreatedAt = DateTime.UtcNow;
            device.LastDeliveredAt = null;
        }
        device.AgentId = agentId;
        device.P256dh = input.P256dh;
        device.Auth = input.Auth;
        device.DeviceName = PushRules.DeviceName(input.UserAgent);

        var others = await db.PushDevices
            .Where(d => d.AgentId == agentId && d.EndpointHash != hash)
            .OrderByDescending(d => d.CreatedAt)
            .Skip(PushRules.MaxDevices - 1)
            .ToListAsync(cancellationToken);
        db.PushDevices.RemoveRange(others);
        await db.SaveChangesAsync(cancellationToken);
        return device;
    }

    private static async Task<bool> MayHoldAsync(AppDbContext db, string agentId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(agentId))
        {
            return false;
        }
        // fresh row, never the claims
        var row = await db.Users.AsNoTracking()
            .Where(u => u.Id == agentId)
            .Select(u => new { u.Status, u.IsTeamLead })
            .FirstOrDefaultAsync(cancellationToken);
        return row is not null && PushRules.MayHold(agentId, row.Status, row.IsTeamLead);
    }

    private static bool IsValid(PushSubscriptionInput? input)
        => input is not null && PushRules.IsAllowedEndpoint(input.Endpoint)
           && PushRules.IsValidKey(input.P256dh, 65) && PushRules.IsValidKey(input.Auth, 16);

    private static void Validate(PushSubscriptionInput input)
    {
        if (!IsValid(input))
        {
            throw new InvalidOperationException("Dieser Browser meldet einen unbekannten Push-Dienst.");
        }
    }
}
