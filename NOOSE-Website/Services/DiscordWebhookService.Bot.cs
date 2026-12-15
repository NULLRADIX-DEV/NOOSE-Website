using Microsoft.EntityFrameworkCore;
using NetCord.Rest;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services.Discord.Bot;

namespace NOOSE_Website.Services;

/// <summary>The bot side of the webhook service: which posts go into the bot queue and how.</summary>
public partial class DiscordWebhookService
{
    // post per batch
    private static IReadOnlyList<MentionSpec> Batches(Pings pings, int bodyLength)
    {
        if (pings.Role is { } roleId)
        {
            return [MentionSpec.Role(roleId)];
        }
        return pings.Users.Count > 0
            ? MentionBatches(pings.Users, bodyLength).Select(batch => MentionSpec.Users(batch)).ToList()
            : [MentionSpec.None];
    }

    // null: webhook posts
    private async Task<ulong?> BotChannelAsync(string url, CancellationToken cancellationToken)
    {
        try
        {
            var route = await routes.ForWebhookAsync(url, cancellationToken);
            return route is { State: BotRouteState.Bot, ChannelId: { } channel } ? channel : null;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            /* best effort */
            logger.LogWarning("Discord bot route failed ({Error}).", ex.GetType().Name);
            return null;
        }
    }

    /// <summary>Queues the alarm card, webhook post as fallback.</summary>
    private async Task EnqueueAlarmAsync(AlarmRoute alarm, DiscordWebhookConfig config, string? href,
        IReadOnlyCollection<string>? recipientAgentIds, string? headline, bool openWebhook, CancellationToken cancellationToken)
    {
        const NotificationType type = NotificationType.EmergencyAlarm;
        var (shown, pings, payloads) = await TextPostAsync(type, config, href, recipientAgentIds, headline, cancellationToken);
        var url = config.Enabled && openWebhook ? config.Webhooks.GetValueOrDefault(type) : null;
        Enqueue(type, alarm.Channel, string.IsNullOrWhiteSpace(url) ? null : new WebhookFallback(url, payloads), pings,
            ping => NotificationCards.Generic(type, config.SiteBaseUrl, href, shown, ping), alarm);
    }

    /// <summary>Queues one card; ping line and extra lines share one list.</summary>
    private void EnqueueCard(NotificationType type, ulong channelId, string url, IReadOnlyList<object> payloads,
        Pings pings, Func<string, IReadOnlyList<IMessageComponentProperties>> card)
        => Enqueue(type, channelId, new WebhookFallback(url, payloads), pings, card, null);

    /// <summary>Queues one bot post; an alarm post carries its id.</summary>
    private void Enqueue(NotificationType type, ulong channelId, WebhookFallback? fallback, Pings pings,
        Func<string, IReadOnlyList<IMessageComponentProperties>> card, AlarmRoute? alarm)
    {
        // ulong range only
        var users = pings.Users.Where(id => ulong.TryParse(id, out _)).ToList();
        var lines = NotificationCards.PingLines(users);
        var role = ulong.TryParse(pings.Role, out var parsed) ? parsed : (ulong?)null;
        var ping = role is null ? lines.First : NotificationCards.RolePing(pings.Role!);
        queue.Enqueue(new DiscordPost(type, channelId, card(ping), users.Select(ulong.Parse).ToList(), role, lines.Rest,
            fallback, alarm?.AlarmId, alarm?.IsReping ?? false));
    }

    /// <summary>Alarm card route, and whether the open alarm webhook may carry it.</summary>
    private async Task<(AlarmRoute? Route, bool OpenWebhook)> AlarmPlanAsync(string? href, CancellationToken cancellationToken)
    {
        if (NotificationCards.RecordId(NotificationType.EmergencyAlarm, href) is not { } alarmId)
        {
            return (null, true);
        }
        bool classified, secret;
        try
        {
            await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
            var scope = await db.EmergencyAlarms.AsNoTracking()
                .Where(a => a.Id == alarmId)
                .Select(a => new { a.IsClassified, a.Target })
                .FirstOrDefaultAsync(cancellationToken);
            classified = scope?.IsClassified ?? false;
            secret = classified || scope?.Target == Division.Hrt;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // fail closed
            logger.LogWarning("Discord alarm scope failed ({Error}).", ex.GetType().Name);
            return (null, false);
        }
        try
        {
            if (secret && await routes.SecretAlarmChannelAsync(cancellationToken) is { } secretChannel)
            {
                return (new AlarmRoute(alarmId, secretChannel,
                    await DiscordLiveBoards.HasAlarmBoardAsync(dbFactory, alarmId, cancellationToken)), false);
            }
            if (classified)
            {
                return (null, false);
            }
            if (await routes.AlarmChannelAsync(cancellationToken) is not { } channel)
            {
                return (null, true);
            }
            return (new AlarmRoute(alarmId, channel, await DiscordLiveBoards.HasAlarmBoardAsync(dbFactory, alarmId, cancellationToken)), true);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            /* best effort */
            logger.LogWarning("Discord alarm route failed ({Error}).", ex.GetType().Name);
            return (null, !classified);
        }
    }

    // ack button gate
    private async Task<bool> NeedsAcknowledgmentAsync(string? href, CancellationToken cancellationToken)
    {
        if (NotificationCards.RecordId(NotificationType.Announcement, href) is not { } id)
        {
            return false;
        }
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Announcements.AsNoTracking().AnyAsync(a => a.Id == id && a.AcknowledgmentRequired, cancellationToken);
    }

    // users or role
    private readonly record struct Pings(IReadOnlyList<string> Users, string? Role)
    {
        public static Pings None => new([], null);
    }

    // card target
    private readonly record struct AlarmRoute(string AlarmId, ulong Channel, bool IsReping);
}
