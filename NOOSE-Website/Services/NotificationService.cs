using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Notifications;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Infrastructure.Discord;
using NOOSE_Website.Infrastructure.Notifications;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Navigation;
using NOOSE_Website.Models.Notifications;
using NOOSE_Website.Services.Discord.Bot;
using NOOSE_Website.Services.Public;
using NOOSE_Website.Services.Search;
using NOOSE_Website.Services.WebPush;

namespace NOOSE_Website.Services;

/// <inheritdoc cref="INotificationService" />
public class NotificationService(
    IDbContextFactory<AppDbContext> dbFactory, NotificationBroadcaster broadcaster, IDiscordWebhookService discord,
    IDiscordDmService directMessages, IDiscordDmQueue directQueue, IWebPushQueue pushes,
    DbFanOutGate gate, IMemoryCache cache)
    : INotificationService
{
    /// <summary>How long the closed names of one reader are reused; a record raised meanwhile shows that much later.</summary>
    private static readonly TimeSpan HiddenNamesLifetime = TimeSpan.FromSeconds(10);

    private readonly DbFanOutGate _gate = gate;

    public async Task NotifyAsync(string? recipientId, NotificationType type, string title, string? href,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(recipientId))
        {
            return;
        }

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await MayBeToldAsync(db, href, recipientId, cancellationToken))
        {
            return;
        }
        // never folds, silenced or not: distinct events share a target here (every absence goes to one list)
        var silent = (await SilencedAsync(db, [recipientId], type, cancellationToken)).Contains(recipientId);
        db.Notifications.Add(NewRow(recipientId, type, title, href, silent));
        await db.SaveChangesAsync(cancellationToken);

        broadcaster.Report(recipientId);
        // direct message only
        await DirectOnlyAsync(db, type, title, href, [recipientId], cancellationToken);
    }

    public async Task NotifyOnceAsync(string? recipientId, NotificationType type, string title, string? href,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(recipientId))
        {
            return;
        }

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await MayBeToldAsync(db, href, recipientId, cancellationToken))
        {
            return;
        }
        var silent = (await SilencedAsync(db, [recipientId], type, cancellationToken)).Contains(recipientId);
        var folded = await TryFoldAsync(db, recipientId, type, title, href, silent, cancellationToken);
        if (!folded)
        {
            db.Notifications.Add(NewRow(recipientId, type, title, href, silent));
        }
        await db.SaveChangesAsync(cancellationToken);

        broadcaster.Report(recipientId);
        // fold already announced
        if (!folded)
        {
            await DirectOnlyAsync(db, type, title, href, [recipientId], cancellationToken);
        }
    }

    /// <summary>False when the link leads to a restricted record this recipient may not open.</summary>
    private static async Task<bool> MayBeToldAsync(AppDbContext db, string? href, string recipientId,
        CancellationToken cancellationToken)
        => (await LinkedRecords.MayBeToldAsync(db, href, [recipientId], DateTime.UtcNow, cancellationToken)).Count > 0;

    /// <summary>Refreshes the recipient's still-unread notice for the same target; false when there is none to fold onto.</summary>
    /// <remarks>
    /// A thread that runs for a while must not fill the bell line by line; the unread notice IS the summary.
    /// A silenced delivery folds onto the newest notice for the target whether read or not, and leaves it read.
    /// </remarks>
    private static async Task<bool> TryFoldAsync(AppDbContext db, string recipientId, NotificationType type,
        string title, string? href, bool silent, CancellationToken cancellationToken)
    {
        // without a target there is no identity to fold on
        if (string.IsNullOrWhiteSpace(href))
        {
            return false;
        }

        var same = db.Notifications.Where(n => n.RecipientId == recipientId && n.Type == type && n.Href == href);
        if (!silent)
        {
            same = same.Where(n => n.ReadAt == null);
        }
        var open = await same
            .OrderByDescending(n => n.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);
        if (open is null)
        {
            return false;
        }

        Fold(open, title, silent);
        return true;
    }

    private static void Fold(Notification open, string title, bool silent)
    {
        var now = DateTime.UtcNow;
        open.Title = title;
        // bell sort order
        open.CreatedAt = now;
        open.ModifiedAt = now;
        if (silent)
        {
            open.ReadAt ??= now;
        }
    }

    /// <summary>The notices of these recipients this event folds onto, one query for all; same rule as <see cref="TryFoldAsync"/>.</summary>
    private static async Task<Dictionary<string, Notification>> FoldTargetsAsync(AppDbContext db, List<string> recipientIds,
        NotificationType type, string? href, HashSet<string> silenced, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(href))
        {
            return new Dictionary<string, Notification>(StringComparer.Ordinal);
        }
        var quiet = silenced.ToList();
        return (await db.Notifications
                .Where(n => recipientIds.Contains(n.RecipientId) && n.Type == type && n.Href == href
                    && (n.ReadAt == null || quiet.Contains(n.RecipientId)))
                .ToListAsync(cancellationToken))
            .GroupBy(n => n.RecipientId, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(n => n.CreatedAt).First(), StringComparer.Ordinal);
    }

    /// <summary>A fresh notice; a silenced one is born read, so it waits in the inbox without ringing.</summary>
    private static Notification NewRow(string recipientId, NotificationType type, string title, string? href, bool silent)
        => new()
        {
            RecipientId = recipientId,
            Type = type,
            Title = title,
            Href = href,
            ReadAt = silent ? DateTime.UtcNow : null,
            CreatedAt = DateTime.UtcNow,
        };

    /// <summary>Recipients who want this category without the bell: switched off, or quiet while absent today.</summary>
    private static async Task<HashSet<string>> SilencedAsync(AppDbContext db, IReadOnlyCollection<string> recipientIds,
        NotificationType type, CancellationToken cancellationToken)
    {
        var silenced = new HashSet<string>(StringComparer.Ordinal);
        if (!NotificationMutes.IsMutable(type) || recipientIds.Count == 0)
        {
            return silenced;
        }

        // the shared demo account keeps its choices in the visitor's session, never on the row
        var ids = recipientIds.Where(id => id != DemoIdentity.AgentId).Distinct().ToList();
        var rows = await db.Users.AsNoTracking()
            .Where(u => ids.Contains(u.Id) && u.NavPreferencesJson != null)
            .Select(u => new { u.Id, u.NavPreferencesJson })
            .ToListAsync(cancellationToken);

        var quietWhenAway = new List<string>();
        foreach (var row in rows)
        {
            NavPreferences prefs;
            try
            {
                prefs = NavPreferences.FromJson(row.NavPreferencesJson);
            }
            catch
            {
                /* ignore */
                continue;
            }

            if (NotificationMutes.IsMuted(prefs, type))
            {
                silenced.Add(row.Id);
            }
            else if (prefs.QuietDuringAbsence)
            {
                quietWhenAway.Add(row.Id);
            }
        }

        if (quietWhenAway.Count > 0)
        {
            // absences are calendar days in Berlin time
            var today = MeetingTime.Day(DateTime.UtcNow);
            silenced.UnionWith(await db.Absences.AsNoTracking()
                .Covering(today)
                .Where(a => quietWhenAway.Contains(a.AgentId))
                .Select(a => a.AgentId)
                .ToListAsync(cancellationToken));
        }
        return silenced;
    }

    public Task NotifyMentionedAsync(string? text, string title, string? href, string targetType, string targetId,
        ClaimsPrincipal trigger, CancellationToken cancellationToken = default, string? childType = null)
        => FanOutMentionsAsync(MentionedAgentIds(text, trigger), title, href, targetType, targetId, childType, cancellationToken);

    public Task NotifyMentionedDeltaAsync(string? oldText, string? newText, string title, string? href,
        string targetType, string targetId, ClaimsPrincipal trigger, CancellationToken cancellationToken = default, string? childType = null)
    {
        // already-mentioned agents were pinged on the earlier save
        var known = MentionedAgentIds(oldText, trigger).ToHashSet(StringComparer.Ordinal);
        var added = MentionedAgentIds(newText, trigger).Where(id => !known.Contains(id)).ToList();
        return FanOutMentionsAsync(added, title, href, targetType, targetId, childType, cancellationToken);
    }

    /// <summary>Agent ids mentioned in the text, without the trigger, deduplicated.</summary>
    private static List<string> MentionedAgentIds(string? text, ClaimsPrincipal trigger)
    {
        var triggerId = trigger.GetAgentId();
        return MentionParser.Parse(text)
            .Where(t => t.Type == nameof(Agent) && t.Id != triggerId)
            .Select(t => t.Id)
            .Distinct()
            .ToList();
    }

    private async Task FanOutMentionsAsync(IReadOnlyList<string> agentIds, string title, string? href,
        string targetType, string targetId, string? childType, CancellationToken cancellationToken)
    {
        if (agentIds.Count == 0)
        {
            return;
        }

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        // active recipients only
        var visible = await MentionableAsync(db, agentIds, targetType, targetId, childType, cancellationToken);
        // link may differ
        var told = (await LinkedRecords.MayBeToldAsync(db, LinkedRecords.Of(href) == (targetType, targetId) ? null : href,
            visible, DateTime.UtcNow, cancellationToken)).ToHashSet(StringComparer.Ordinal);

        var notified = new List<string>();
        foreach (var id in visible.Where(told.Contains))
        {
            db.Notifications.Add(new Notification
            {
                RecipientId = id,
                Type = NotificationType.Mention,
                Title = title,
                Href = href,
                CreatedAt = DateTime.UtcNow,
            });
            notified.Add(id);
        }

        if (notified.Count == 0)
        {
            return;
        }
        await db.SaveChangesAsync(cancellationToken);

        foreach (var id in notified)
        {
            broadcaster.Report(id);
        }

        // one channel post per mention event; pings the mentioned recipients directly
        await PushAsync(db, NotificationType.Mention, href, notified, headline: null, title, cancellationToken);
    }

    private const int MentionCheckParallelism = 4;

    /// <summary>Of the mentioned accounts, those who may open the record, each judged on their own scope.</summary>
    /// <remarks>A record with a level is one check for all; other types are asked per account, a few at a time.</remarks>
    private async Task<List<string>> MentionableAsync(AppDbContext db, IReadOnlyList<string> agentIds, string targetType,
        string targetId, string? childType, CancellationToken cancellationToken)
    {
        if (childType is not null)
        {
            // child release unknown
            agentIds = await db.Users.AsNoTracking()
                .Where(u => agentIds.Contains(u.Id) && u.PartnerAgency == null)
                .Select(u => u.Id)
                .ToListAsync(cancellationToken);
        }
        if (RecordVisibility.CarriesLevel(targetType))
        {
            return await RecipientScopes.WhoMaySeeAsync(db, targetType, targetId, agentIds, DateTime.UtcNow, cancellationToken);
        }

        var recipients = await RecipientScopes.LoadAsync(db, agentIds, cancellationToken);
        var visible = new bool[recipients.Count];
        if (recipients.Count == 1)
        {
            visible[0] = await Visibility.IsRecordVisibleAsync(db, targetType, targetId, recipients[0].Scope, cancellationToken);
        }
        else
        {
            await Parallel.ForEachAsync(Enumerable.Range(0, recipients.Count),
                new ParallelOptions { MaxDegreeOfParallelism = MentionCheckParallelism, CancellationToken = cancellationToken },
                async (i, ct) => visible[i] = await _gate.RunAsync(async () =>
                {
                    // own context each
                    await using var check = await dbFactory.CreateDbContextAsync(ct);
                    return await Visibility.IsRecordVisibleAsync(check, targetType, targetId, recipients[i].Scope, ct);
                }, ct));
        }
        return recipients.Where((_, i) => visible[i]).Select(r => r.Id).ToList();
    }

    public Task NotifyManyAsync(IReadOnlyCollection<string> recipientIds, NotificationType type,
        string title, string? href, string? triggerId, CancellationToken cancellationToken = default)
        => NotifyManyCoreAsync(recipientIds, type, title, href, triggerId, toChannel: true, cancellationToken);

    public Task NotifyReminderAsync(IReadOnlyCollection<string> recipientIds, string title, string notice, string? href,
        CancellationToken cancellationToken = default)
        => NotifyManyCoreAsync(recipientIds, NotificationType.Followup, title, href, triggerId: null, toChannel: true,
            cancellationToken, notice);

    public Task NotifyManyInAppAsync(IReadOnlyCollection<string> recipientIds, NotificationType type,
        string title, string? href, string? triggerId, CancellationToken cancellationToken = default)
        => NotifyManyCoreAsync(recipientIds, type, title, href, triggerId, toChannel: false, cancellationToken);

    private async Task NotifyManyCoreAsync(IReadOnlyCollection<string> recipientIds, NotificationType type,
        string title, string? href, string? triggerId, bool toChannel, CancellationToken cancellationToken, string? notice = null)
    {
        // exclude trigger, dedupe, drop empties
        var targets = recipientIds
            .Where(id => !string.IsNullOrWhiteSpace(id) && id != triggerId)
            .Distinct()
            .ToList();
        if (targets.Count == 0)
        {
            return;
        }

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        targets = (await LinkedRecords.MayBeToldAsync(db, href, targets, DateTime.UtcNow, cancellationToken)).ToList();
        if (targets.Count == 0)
        {
            return;
        }
        var silenced = await SilencedAsync(db, targets, type, cancellationToken);
        foreach (var id in targets)
        {
            db.Notifications.Add(NewRow(id, type, title, href, silenced.Contains(id)));
        }
        await db.SaveChangesAsync(cancellationToken);

        foreach (var id in targets)
        {
            broadcaster.Report(id);
        }

        // one channel post per broadcast event; role categories ping their role, personal categories ping these recipients.
        // the in-app title is forwarded as an optional headline (used only for header-eligible categories when enabled)
        if (toChannel)
        {
            await PushAsync(db, type, href, targets, title, title, cancellationToken, notice: notice);
        }
        else
        {
            await DirectOnlyAsync(db, type, title, href, targets, cancellationToken);
        }
    }

    public Task NotifyManyOnceAsync(IReadOnlyCollection<string> recipientIds, NotificationType type,
        string title, string? href, string? triggerId, CancellationToken cancellationToken = default)
        => NotifyManyOnceCoreAsync(recipientIds, type, title, href, triggerId, toChannel: true, cancellationToken);

    public Task NotifyManyOnceInAppAsync(IReadOnlyCollection<string> recipientIds, NotificationType type,
        string title, string? href, string? triggerId, CancellationToken cancellationToken = default)
        => NotifyManyOnceCoreAsync(recipientIds, type, title, href, triggerId, toChannel: false, cancellationToken);

    private async Task NotifyManyOnceCoreAsync(IReadOnlyCollection<string> recipientIds, NotificationType type,
        string title, string? href, string? triggerId, bool toChannel, CancellationToken cancellationToken)
    {
        // exclude trigger, dedupe, drop empties
        var targets = recipientIds
            .Where(id => !string.IsNullOrWhiteSpace(id) && id != triggerId)
            .Distinct()
            .ToList();
        if (targets.Count == 0)
        {
            return;
        }

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        targets = (await LinkedRecords.MayBeToldAsync(db, href, targets, DateTime.UtcNow, cancellationToken)).ToList();
        if (targets.Count == 0)
        {
            return;
        }
        var silenced = await SilencedAsync(db, targets, type, cancellationToken);
        var open = await FoldTargetsAsync(db, targets, type, href, silenced, cancellationToken);
        var fresh = new List<string>();
        foreach (var id in targets)
        {
            var silent = silenced.Contains(id);
            if (open.TryGetValue(id, out var row))
            {
                Fold(row, title, silent);
                continue;
            }
            db.Notifications.Add(NewRow(id, type, title, href, silent));
            fresh.Add(id);
        }
        await db.SaveChangesAsync(cancellationToken);

        // a fold changes the headline and the order, so every recipient's bell is refreshed
        foreach (var id in targets)
        {
            broadcaster.Report(id);
        }

        // a fold is a refresh of something already announced; only a genuinely new notice reaches the channel
        if (fresh.Count == 0)
        {
            return;
        }
        if (toChannel)
        {
            await PushAsync(db, type, href, fresh, title, title, cancellationToken);
        }
        else
        {
            await DirectOnlyAsync(db, type, title, href, fresh, cancellationToken);
        }
    }

    /// <summary>Channel post plus pings for who wants them now, as DM or in the channel, and as phone push.</summary>
    /// <remarks>The caller already filtered recipients; toChannel adds channels, notice replaces the text of a DM.</remarks>
    private async Task PushAsync(AppDbContext db, NotificationType type, string? href,
        IReadOnlyCollection<string> recipientIds, string? headline, string bellTitle, CancellationToken cancellationToken,
        bool toChannel = true, string? notice = null)
    {
        var personalChannel = toChannel && DiscordPings.HasChannel(type);
        // role, fixed categories
        if (toChannel && !personalChannel)
        {
            await discord.PushAsync(type, href, recipientIds, headline, cancellationToken);
        }
        if (!DiscordPings.IsChoosable(type))
        {
            // alarm, nudge: always
            if (toChannel && DiscordRouting.PingsRecipients(type))
            {
                await QueuePushAsync(db, type, bellTitle, href, recipientIds, cancellationToken);
            }
            return;
        }

        var (instant, wantChannel) = await PingNowAsync(db, recipientIds, type, cancellationToken);
        if (instant.Count == 0)
        {
            return;
        }
        // independent of Discord
        await QueuePushAsync(db, type, bellTitle, href, instant, cancellationToken);

        IReadOnlyCollection<string> queued = [];
        if (await directMessages.PersonalActiveAsync(cancellationToken))
        {
            var direct = instant.Where(id => !(personalChannel && wantChannel.Contains(id))).ToList();
            queued = await QueueDirectAsync(db, type, href, direct, personalChannel, notice, cancellationToken);
        }
        if (personalChannel)
        {
            var left = instant.Where(id => !queued.Contains(id)).ToList();
            if (left.Count > 0)
            {
                await discord.PushAsync(type, href, left, headline, cancellationToken);
            }
        }
    }

    /// <summary>Phone pushes for these recipients; best effort, a caller's write never fails on them.</summary>
    private async Task QueuePushAsync(AppDbContext db, NotificationType type, string bellTitle, string? href,
        IReadOnlyCollection<string> recipientIds, CancellationToken cancellationToken)
    {
        if (!pushes.Configured || recipientIds.Count == 0)
        {
            return;
        }
        try
        {
            var alarmTtl = type == NotificationType.EmergencyAlarm
                ? PushRules.AlarmTimeToLive(await AlarmExpiryAsync(db, href, cancellationToken), DateTime.UtcNow)
                : (TimeSpan?)null;
            foreach (var id in recipientIds.Distinct())
            {
                pushes.Enqueue(alarmTtl is { } ttl
                    ? PushRules.ForAlarm(id, bellTitle, href, ttl)
                    : PushRules.ForBell(id, type, bellTitle, href));
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            /* best effort */
        }
    }

    private static async Task<DateTime?> AlarmExpiryAsync(AppDbContext db, string? href, CancellationToken cancellationToken)
    {
        if (NotificationCards.RecordId(NotificationType.EmergencyAlarm, href) is not { } alarmId)
        {
            return null;
        }
        return await db.EmergencyAlarms.AsNoTracking()
            .Where(a => a.Id == alarmId)
            .Select(a => (DateTime?)a.Expiry)
            .FirstOrDefaultAsync(cancellationToken);
    }

    /// <summary>DMs only and best effort; the caller's write must not fail on Discord.</summary>
    private async Task DirectOnlyAsync(AppDbContext db, NotificationType type, string bellTitle, string? href,
        IReadOnlyCollection<string> recipientIds, CancellationToken cancellationToken)
    {
        try
        {
            await PushAsync(db, type, href, recipientIds, headline: null, bellTitle, cancellationToken, toChannel: false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            /* best effort */
        }
    }

    /// <summary>Queues one DM per linked recipient; returns who was queued.</summary>
    private async Task<IReadOnlyCollection<string>> QueueDirectAsync(AppDbContext db, NotificationType type, string? href,
        IReadOnlyCollection<string> recipientIds, bool channelFallback, string? notice, CancellationToken cancellationToken)
    {
        if (recipientIds.Count == 0)
        {
            return [];
        }
        var ids = recipientIds.ToList();
        var linked = (await db.Users.AsNoTracking()
                .Where(u => ids.Contains(u.Id))
                .Select(u => new { u.Id, u.DiscordId })
                .ToListAsync(cancellationToken))
                // demo uses channel
                .Where(u => u.Id != DemoIdentity.AgentId && DiscordWebhookService.IsSnowflake(u.DiscordId))
                .ToList();
        if (linked.Count == 0)
        {
            return [];
        }

        var baseUrl = (await discord.GetConfigAsync(cancellationToken)).SiteBaseUrl;
        var text = DiscordWebhookService.PersonalText(type, baseUrl, href, notice);
        foreach (var user in linked)
        {
            // fallback needs channel
            directQueue.Enqueue(new DiscordDmJob(user.Id, user.DiscordId, text, channelFallback ? type : null, href));
        }
        return linked.Select(u => u.Id).ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>Active recipients wanting the ping now, and who of them prefers the channel.</summary>
    /// <remarks>Applicants, citizens and inactive accounts get nothing here.</remarks>
    private static async Task<(List<string> Instant, HashSet<string> WantChannel)> PingNowAsync(AppDbContext db,
        IReadOnlyCollection<string> recipientIds, NotificationType type, CancellationToken cancellationToken)
    {
        var ids = recipientIds.Distinct().ToList();
        var rows = (await db.Users.AsNoTracking()
            .Where(u => ids.Contains(u.Id))
            .Select(u => new { u.Id, u.Status, u.NavPreferencesJson })
            .ToListAsync(cancellationToken))
            .ToDictionary(r => r.Id, StringComparer.Ordinal);

        var instant = new List<string>();
        var wantChannel = new HashSet<string>(StringComparer.Ordinal);
        foreach (var id in ids)
        {
            var row = rows.GetValueOrDefault(id);
            if (row is { Status: not AgentStatus.Active })
            {
                continue;
            }
            NavPreferences prefs;
            try
            {
                // demo uses session
                prefs = NavPreferences.FromJson(id == DemoIdentity.AgentId ? null : row?.NavPreferencesJson);
            }
            catch
            {
                /* ignore */
                prefs = new NavPreferences();
            }
            if (DiscordPings.ModeFor(prefs, type) != DiscordPingMode.Instant)
            {
                continue;
            }
            instant.Add(id);
            if (prefs.ChannelPings)
            {
                wantChannel.Add(id);
            }
        }
        return (instant, wantChannel);
    }

    public async Task<List<Notification>> GetOwnAsync(ClaimsPrincipal actor, int max = 20, CancellationToken cancellationToken = default)
    {
        // recipient is always the caller — derive from principal, never a parameter
        var agentId = actor.GetAgentId();
        if (string.IsNullOrWhiteSpace(agentId))
        {
            return new();
        }
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var own = await db.Notifications.AsNoTracking()
            .Where(n => n.RecipientId == agentId)
            .OrderByDescending(n => n.CreatedAt)
            .Take(Math.Clamp(max, 1, 100))
            .ToListAsync(cancellationToken);
        await BlankWithdrawnAsync(db, own, actor, cancellationToken);
        return own;
    }

    /// <summary>A line about a record its reader may no longer open keeps neither the name nor the link.</summary>
    /// <remarks>The stored row stays unchanged.</remarks>
    private async Task BlankWithdrawnAsync(AppDbContext db, List<Notification> own, ClaimsPrincipal actor,
        CancellationToken cancellationToken)
    {
        var refs = own.Select(n => LinkedRecords.Of(n.Href)).OfType<(string Type, string Id)>().Distinct().ToList();
        var scope = ViewerScope.From(actor);
        HashSet<(string Type, string Id)> withdrawn;
        if (scope.IsPartner)
        {
            // one per type
            var released = await SearchParentResolver.ResolveVisibleAsync(db, refs,
                new SearchViewer(actor, scope, null, DateTime.UtcNow), null, cancellationToken, includeArchived: true);
            withdrawn = refs.Where(r => !released.ContainsKey(r)).ToHashSet();
        }
        else
        {
            // exclusions only
            var asked = scope.Clearance.SeesAll ? refs.Where(r => r.Type == nameof(Document)).ToList() : refs;
            withdrawn = await RecordVisibility.HiddenRefsAsync(db, asked, scope, cancellationToken);
            if (scope.Clearance.SeesAll && withdrawn.Count > 0)
            {
                // purged, harmless
                var ids = withdrawn.Select(r => r.Id).ToList();
                var kept = await db.Documents.IgnoreQueryFilters().Where(d => ids.Contains(d.Id)).Select(d => d.Id).ToListAsync(cancellationToken);
                withdrawn.RemoveWhere(r => !kept.Contains(r.Id));
            }
        }
        foreach (var line in own.Where(n => LinkedRecords.Of(n.Href) is { } record && withdrawn.Contains(record)))
        {
            line.Title = LinkedRecords.Withdrawn;
            line.Href = null;
        }
        if (scope.Clearance.SeesAll)
        {
            return;
        }

        // names without link
        if (own.Any(n => n.Type == NotificationType.PublicWantedExpired))
        {
            var closed = await PublicNoticeNames.ClosedNumbersAsync(db, scope.Clearance, cancellationToken);
            foreach (var line in own.Where(n => n.Type == NotificationType.PublicWantedExpired && PublicNoticeNames.Quotes(closed, n.Title)))
            {
                line.Title = LinkedRecords.Withdrawn;
            }
        }
        if (own.Any(n => n.Type == NotificationType.SavedSearchHit))
        {
            // nine queries otherwise
            var hidden = (await cache.GetOrCreateAsync("bell-hidden-names|" + scope.RecordKey, entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = HiddenNamesLifetime;
                return HiddenNames.LoadAsync(db, scope, cancellationToken);
            }))!;
            foreach (var line in own.Where(n => n.Type == NotificationType.SavedSearchHit))
            {
                line.Title = SavedSearchRules.WithoutHits(line.Title, hidden);
            }
        }
    }

    public async Task<int> GetUnreadCountAsync(ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        var agentId = actor.GetAgentId();
        if (string.IsNullOrWhiteSpace(agentId))
        {
            return 0;
        }
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await CompiledQueries.UnreadCount(db, agentId, cancellationToken);
    }

    public async Task AsReadMarkAsync(string notificationId, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        var agentId = actor.GetAgentId();
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var n = await db.Notifications.FirstOrDefaultAsync(x => x.Id == notificationId, cancellationToken);
        // only own notification may be marked read
        if (n is null || n.RecipientId != agentId || n.ReadAt is not null)
        {
            return;
        }
        var now = DateTime.UtcNow;
        n.ReadAt = now;
        n.ModifiedAt = now;
        await db.SaveChangesAsync(cancellationToken);

        broadcaster.Report(n.RecipientId);
    }

    public async Task TargetAsReadMarkAsync(ClaimsPrincipal actor, NotificationType type, string href,
        DateTime notAfterUtc, CancellationToken cancellationToken = default)
    {
        var agentId = actor.GetAgentId();
        if (string.IsNullOrWhiteSpace(agentId))
        {
            return;
        }
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var now = DateTime.UtcNow;
        // skips save interceptors
        var changed = await db.Notifications
            .Where(n => n.RecipientId == agentId && n.Type == type && n.Href == href
                        && n.ReadAt == null && n.CreatedAt <= notAfterUtc)
            .ExecuteUpdateAsync(s => s
                .SetProperty(n => n.ReadAt, now)
                .SetProperty(n => n.ModifiedAt, now), cancellationToken);
        if (changed > 0)
        {
            broadcaster.Report(agentId);
        }
    }

    public async Task AllAsReadAsync(ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        var agentId = actor.GetAgentId();
        if (string.IsNullOrWhiteSpace(agentId))
        {
            return;
        }
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var now = DateTime.UtcNow;
        var changed = await db.Notifications
            .Where(n => n.RecipientId == agentId && n.ReadAt == null)
            .ExecuteUpdateAsync(s => s
                .SetProperty(n => n.ReadAt, now)
                .SetProperty(n => n.ModifiedAt, now), cancellationToken);
        if (changed > 0)
        {
            broadcaster.Report(agentId);
        }
    }

    public async Task<NotificationInboxPage> GetInboxAsync(ClaimsPrincipal actor, NotificationInboxQuery query,
        CancellationToken cancellationToken = default)
    {
        // recipient is always the caller — derive from principal, never a parameter
        var agentId = actor.GetAgentId();
        if (string.IsNullOrWhiteSpace(agentId))
        {
            return NotificationInboxPage.Empty;
        }

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var rows = db.Notifications.Where(n => n.RecipientId == agentId);
        if (query.Types.Count > 0)
        {
            var types = query.Types.Distinct().ToList();
            rows = rows.Where(n => types.Contains(n.Type));
        }
        if (query.FromUtc is { } from)
        {
            rows = rows.Where(n => n.CreatedAt >= from);
        }
        if (query.ToUtc is { } to)
        {
            rows = rows.Where(n => n.CreatedAt < to);
        }
        if (query.OnlyUnread)
        {
            rows = rows.Where(n => n.ReadAt == null);
        }

        var total = await rows.CountAsync(cancellationToken);
        var size = Math.Clamp(query.PageSize, 10, 100);
        var pageCount = Math.Max(1, (total + size - 1) / size);
        // an old address or a shrunken filter must not land on an empty page
        var page = Math.Clamp(query.Page, 1, pageCount);

        var items = await rows
            .AsNoTracking()
            .OrderByDescending(n => n.CreatedAt)
            // equal stamps (one broadcast) would otherwise swap between pages
            .ThenByDescending(n => n.Id)
            .Skip((page - 1) * size)
            .Take(size)
            .ToListAsync(cancellationToken);
        await BlankWithdrawnAsync(db, items, actor, cancellationToken);
        return new NotificationInboxPage(items, total, page, pageCount);
    }

    public async Task<List<NotificationTypeCount>> GetOwnTypesAsync(ClaimsPrincipal actor,
        CancellationToken cancellationToken = default)
    {
        var agentId = actor.GetAgentId();
        if (string.IsNullOrWhiteSpace(agentId))
        {
            return new();
        }
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var counts = await db.Notifications
            .Where(n => n.RecipientId == agentId)
            .GroupBy(n => n.Type)
            .Select(g => new NotificationTypeCount(g.Key, g.Count()))
            .ToListAsync(cancellationToken);
        return counts
            .OrderBy(c => NotificationTypeDisplay.Name(c.Type), StringComparer.CurrentCulture)
            .ToList();
    }

    public async Task AsUnreadMarkAsync(string notificationId, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        var agentId = actor.GetAgentId();
        if (string.IsNullOrWhiteSpace(agentId))
        {
            return;
        }
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var n = await db.Notifications.FirstOrDefaultAsync(x => x.Id == notificationId, cancellationToken);
        // only own notification, and only one that is read
        if (n is null || n.RecipientId != agentId || n.ReadAt is null)
        {
            return;
        }
        n.ReadAt = null;
        await db.SaveChangesAsync(cancellationToken);

        broadcaster.Report(n.RecipientId);
    }
}
