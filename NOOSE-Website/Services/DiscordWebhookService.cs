using System.Globalization;
using System.Net.Http;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using NetCord.Rest;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Infrastructure.Discord;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services.Discord.Bot;
using NOOSE_Website.Services.Public;

namespace NOOSE_Website.Services;

/// <inheritdoc cref="IDiscordWebhookService" />
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public partial class DiscordWebhookService(
    IHttpClientFactory httpFactory,
    IDbContextFactory<AppDbContext> dbFactory,
    IMemoryCache cache,
    ILogger<DiscordWebhookService> logger,
    IDiscordBotRoutes routes,
    IDiscordPostQueue queue,
    IDiscordWebhookQueue webhookQueue,
    IServiceProvider services) : IDiscordWebhookService
{
    private const string CacheKey = "DiscordWebhookConfig";

    /// <summary>Named client of the threat board; a longer timeout, so a slow post is not mistaken for a lost one.</summary>
    public const string BoardClient = "discord-board";
    private static readonly TimeSpan CacheDuration = TimeSpan.FromSeconds(10);

    // Discord takes 2000 characters and 100 mentions per message
    private const int MaxMessageChars = 2000;
    private const int MaxMessageMentions = 100;

    public async Task PushAsync(NotificationType type, string? href,
        IReadOnlyCollection<string>? recipientAgentIds, string? headline = null, CancellationToken cancellationToken = default)
    {
        try
        {
            if (!DiscordRouting.IsRoutable(type))
            {
                return;
            }
            var config = await GetCachedConfigAsync(cancellationToken);
            if (type == NotificationType.EmergencyAlarm)
            {
                var (route, openWebhook) = await AlarmPlanAsync(href, cancellationToken);
                // also without webhooks
                if (route is { } alarm)
                {
                    await EnqueueAlarmAsync(alarm, config, href, recipientAgentIds, headline, openWebhook, cancellationToken);
                    return;
                }
                if (!openWebhook)
                {
                    return;
                }
            }
            if (!config.Enabled || !config.Webhooks.TryGetValue(type, out var url) || string.IsNullOrWhiteSpace(url))
            {
                return;
            }
            if (href is not null && await ChannelHrefAsync(href, cancellationToken) is null)
            {
                // the headline may name it
                (href, headline) = (null, null);
            }
            var (shown, pings, payloads) = await TextPostAsync(type, config, href, recipientAgentIds, headline, cancellationToken);
            // alarm without card
            if (type != NotificationType.EmergencyAlarm && await BotChannelAsync(url, cancellationToken) is { } channel)
            {
                var acknowledgeable = type == NotificationType.Announcement && await NeedsAcknowledgmentAsync(href, cancellationToken);
                EnqueueCard(type, channel, url, payloads, pings,
                    ping => NotificationCards.Generic(type, config.SiteBaseUrl, href, shown, ping, acknowledgeable));
                return;
            }
            foreach (var payload in payloads)
            {
                webhookQueue.Enqueue(new DiscordWebhookJob(url, payload), urgent: type == NotificationType.EmergencyAlarm);
            }
        }
        catch (Exception ex)
        {
            /* best effort */
            logger.LogWarning(ex, "Discord webhook push for {Type} failed.", type);
        }
    }

    /// <summary>The link without its target when that is a record above FAP; the post then leads to the category page.</summary>
    private async Task<string?> ChannelHrefAsync(string? href, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await LinkedRecords.ForChannelAsync(db, href, cancellationToken);
    }

    /// <summary>Today's text post: headline, pings, payloads.</summary>
    private async Task<(string? Shown, Pings Pings, List<object> Payloads)> TextPostAsync(NotificationType type,
        DiscordWebhookConfig config, string? href, IReadOnlyCollection<string>? recipientAgentIds, string? headline,
        CancellationToken cancellationToken)
    {
        var shown = ShouldIncludeHeadline(type, config, headline) ? headline : null;
        var content = shown is not null
            ? ComposeHeadline(shown, config.SiteBaseUrl, href)
            : Compose(type, config.SiteBaseUrl, href);
        var pings = await ResolvePingsAsync(type, recipientAgentIds, config, cancellationToken);
        // Discord message limit
        var payloads = Batches(pings, content.Length).Select(mention => TextPayload(content, mention)).ToList();
        return (shown, pings, payloads);
    }

    // rich "EINTRAG" embed to the personnel channel; pings only the subject agent
    public async Task PushPersonnelEntryAsync(string subjectAgentId, string subjectDisplay, string artLabel,
        DateTime entryDate, string reasonPlain, IReadOnlyList<string> executorDisplays,
        string? href, CancellationToken cancellationToken = default)
    {
        try
        {
            var config = await GetCachedConfigAsync(cancellationToken);
            if (!config.Enabled
                || !config.Webhooks.TryGetValue(NotificationType.PersonnelEntry, out var url)
                || string.IsNullOrWhiteSpace(url))
            {
                return;
            }

            var subjectIds = await ResolveDiscordIdsAsync(new[] { subjectAgentId }, cancellationToken);
            var mention = subjectIds.Count > 0 ? MentionSpec.Users(subjectIds) : MentionSpec.None;

            var link = Link(config.SiteBaseUrl, href);
            var executors = executorDisplays.Count > 0 ? string.Join(", ", executorDisplays) : "—";
            var embed = new
            {
                title = "📝 EINTRAG",
                description = link,
                color = 0x71614A, // FIB bronze
                footer = new { text = "Federal Investigation Bureau" },
                fields = new object[]
                {
                    new { name = "👤 Name", value = Field(subjectDisplay), inline = false },
                    new { name = "🏷️ Art", value = Field(artLabel), inline = true },
                    new { name = "📅 Datum", value = entryDate.ToString("dddd, d. MMMM yyyy 'um' HH:mm"), inline = true },
                    new { name = "📋 Begründung", value = Field(Truncate(reasonPlain, 1024)), inline = false },
                    new { name = "👮 Auszuführender", value = Field(executors), inline = false },
                },
            };
            var payload = EmbedPayload(mention, embed);
            if (await BotChannelAsync(url, cancellationToken) is { } channel)
            {
                EnqueueCard(NotificationType.PersonnelEntry, channel, url, [payload], new Pings(subjectIds, null),
                    ping => NotificationCards.PersonnelEntry(ping, subjectDisplay, artLabel, entryDate, reasonPlain, executors, link));
                return;
            }
            webhookQueue.Enqueue(new DiscordWebhookJob(url, payload));
        }
        catch (Exception ex)
        {
            /* best effort */
            logger.LogWarning(ex, "Discord personnel-entry embed failed.");
        }
    }

    // golden "EHRUNG" embed to the decoration channel; pings only the honoured agent, names the codename only
    public async Task PushDecorationAsync(string recipientAgentId, string recipientCodename, string decorationName,
        DateTime awardedOn, string citationPlain, string? awardedByName, string? href,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var config = await GetCachedConfigAsync(cancellationToken);
            if (!config.Enabled
                || !config.Webhooks.TryGetValue(NotificationType.DecorationAwarded, out var url)
                || string.IsNullOrWhiteSpace(url))
            {
                return;
            }

            var recipientIds = await ResolveDiscordIdsAsync(new[] { recipientAgentId }, cancellationToken);
            var mention = recipientIds.Count > 0 ? MentionSpec.Users(recipientIds) : MentionSpec.None;

            var link = Link(config.SiteBaseUrl, href);
            var fields = new List<object>
            {
                new { name = "👤 Agent", value = Field(recipientCodename), inline = true },
                new { name = "🎖️ Ehrenzeichen", value = Field(decorationName), inline = true },
                new { name = "📅 Verliehen am", value = awardedOn.ToString("dddd, d. MMMM yyyy"), inline = false },
            };
            if (!string.IsNullOrWhiteSpace(citationPlain))
            {
                fields.Add(new { name = "📜 Verleihungstext", value = Field(Truncate(citationPlain, 1024)), inline = false });
            }
            fields.Add(new { name = "✍️ Verliehen durch", value = Field(awardedByName ?? "—"), inline = false });
            var embed = new
            {
                title = "🎖️ EHRUNG",
                description = link,
                color = 0xC9A227, // decoration gold
                footer = new { text = "Federal Investigation Bureau" },
                fields = fields.ToArray(),
            };
            var payload = EmbedPayload(mention, embed);
            if (await BotChannelAsync(url, cancellationToken) is { } channel)
            {
                EnqueueCard(NotificationType.DecorationAwarded, channel, url, [payload], new Pings(recipientIds, null),
                    ping => NotificationCards.Decoration(ping, recipientCodename, decorationName, awardedOn, citationPlain,
                        awardedByName, link));
                return;
            }
            webhookQueue.Enqueue(new DiscordWebhookJob(url, payload));
        }
        catch (Exception ex)
        {
            /* best effort */
            logger.LogWarning(ex, "Discord decoration embed failed.");
        }
    }

    // golden "BEFÖRDERUNG" embed to the promotion channel; pings only the promoted agent, names the codename only
    public async Task PushPromotionAsync(string recipientAgentId, string recipientCodename, Rank? fromRank, Rank toRank,
        DateTime promotedAt, string? reason, string? promotedByName, string? href,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var config = await GetCachedConfigAsync(cancellationToken);
            if (!config.Enabled
                || !config.Webhooks.TryGetValue(NotificationType.AgentPromoted, out var url)
                || string.IsNullOrWhiteSpace(url))
            {
                return;
            }

            var recipientIds = await ResolveDiscordIdsAsync(new[] { recipientAgentId }, cancellationToken);
            var mention = recipientIds.Count > 0 ? MentionSpec.Users(recipientIds) : MentionSpec.None;

            // plain rank names: the HRT titles stay inside the site
            var from = RankDisplay.Name(fromRank);
            var to = RankDisplay.Name(toRank);
            var stamp = Local(promotedAt);
            var link = Link(config.SiteBaseUrl, href);
            var fields = new List<object>
            {
                new { name = "👤 Agent", value = Field(recipientCodename), inline = true },
                new { name = "🎖️ Dienstgrad", value = Field($"{from} → {to}"), inline = true },
                new { name = "📅 Befördert am", value = stamp.ToString("dddd, d. MMMM yyyy"), inline = false },
            };
            if (!string.IsNullOrWhiteSpace(reason))
            {
                fields.Add(new { name = "📋 Beförderungsgrund", value = Field(Truncate(reason, 1024)), inline = false });
            }
            fields.Add(new { name = "✍️ Befördert durch", value = Field(promotedByName ?? "—"), inline = false });
            var embed = new
            {
                title = "📈 BEFÖRDERUNG",
                description = link,
                color = 0xC9A227, // same gold as a decoration
                footer = new { text = "Federal Investigation Bureau" },
                fields = fields.ToArray(),
            };
            var payload = EmbedPayload(mention, embed);
            if (await BotChannelAsync(url, cancellationToken) is { } channel)
            {
                EnqueueCard(NotificationType.AgentPromoted, channel, url, [payload], new Pings(recipientIds, null),
                    ping => NotificationCards.Promotion(ping, recipientCodename, from, to, promotedAt, reason ?? string.Empty,
                        promotedByName, link));
                return;
            }
            webhookQueue.Enqueue(new DiscordWebhookJob(url, payload));
        }
        catch (Exception ex)
        {
            /* best effort */
            logger.LogWarning(ex, "Discord promotion embed failed.");
        }
    }

    // official "KÜNDIGUNG" notice to its own channel; mention chips inside the embed, so nobody is pinged
    public async Task PushTerminationAsync(string subjectAgentId, string subjectDisplay, string? executorAgentId,
        string? executorDisplay, DateTime terminatedAt, string reasonPlain, string? href,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var config = await GetCachedConfigAsync(cancellationToken);
            if (!config.Enabled
                || !config.Webhooks.TryGetValue(NotificationType.AgentTerminated, out var url)
                || string.IsNullOrWhiteSpace(url))
            {
                return;
            }

            var subjectMention = await ResolveMentionChipAsync(subjectAgentId, cancellationToken);
            var executorMention = await ResolveMentionChipAsync(executorAgentId, cancellationToken);
            var stamp = Local(terminatedAt);
            var link = Link(config.SiteBaseUrl, href);
            var description = new StringBuilder(
                "> Hiermit wird die **Kündigung** des folgenden Mitglieds offiziell bekannt gegeben.");
            if (link is not null)
            {
                description.Append('\n').Append(link);
            }
            var embed = new
            {
                author = new { name = "Federal Investigation Bureau" },
                title = "⚠️ KÜNDIGUNG",
                description = description.ToString(),
                color = 0xE53935, // termination red
                timestamp = stamp.ToString("yyyy-MM-ddTHH:mm:sszzz"),
                footer = new { text = "Federal Investigation Bureau" },
                fields = new object[]
                {
                    new
                    {
                        name = "👤 Name",
                        value = subjectMention is null
                            ? Field($"**{subjectDisplay}**")
                            : $"**{subjectDisplay}** ( {subjectMention} )",
                        inline = false,
                    },
                    new
                    {
                        name = "📅 Datum",
                        value = $"`{stamp.ToString("dddd, d. MMMM yyyy HH:mm")}`",
                        inline = true,
                    },
                    new
                    {
                        name = "👮 Ausgeführt von",
                        value = Field(executorMention ?? executorDisplay),
                        inline = true,
                    },
                    new { name = "📋 Begründung", value = Field(Truncate(reasonPlain, 1024)), inline = false },
                },
            };
            // no ping: MentionSpec.None still carries the empty allow-list, so the chips stay inert
            var payload = EmbedPayload(MentionSpec.None, embed);
            if (await BotChannelAsync(url, cancellationToken) is { } channel)
            {
                // chip or name
                EnqueueCard(NotificationType.AgentTerminated, channel, url, [payload], Pings.None,
                    _ => NotificationCards.Termination(subjectDisplay, subjectMention, executorMention ?? executorDisplay,
                        terminatedAt, reasonPlain, link));
                return;
            }
            webhookQueue.Enqueue(new DiscordWebhookJob(url, payload));
        }
        catch (Exception ex)
        {
            /* best effort */
            logger.LogWarning(ex, "Discord termination embed failed.");
        }
    }

    // app-authored broadcast (e.g. the top-agent post): custom content + the category ping + optional link
    public async Task<bool> PushCustomAsync(NotificationType type, string content, string? href = null, CancellationToken cancellationToken = default)
    {
        try
        {
            if (!DiscordRouting.IsRoutable(type) || string.IsNullOrWhiteSpace(content))
            {
                return false;
            }
            var config = await GetCachedConfigAsync(cancellationToken);
            if (!config.Enabled || !config.Webhooks.TryGetValue(type, out var url) || string.IsNullOrWhiteSpace(url))
            {
                return false;
            }
            var link = Link(config.SiteBaseUrl, href);
            var body = link is null ? content : $"{content}\n{link}";
            var pings = await ResolvePingsAsync(type, null, config, cancellationToken);
            var payloads = Batches(pings, body.Length).Select(mention => TextPayload(body, mention)).ToList();
            if (await BotChannelAsync(url, cancellationToken) is { } channel)
            {
                EnqueueCard(type, channel, url, payloads, pings, ping => NotificationCards.Custom(type, content, link, ping));
                return true;
            }
            var sent = true;
            foreach (var payload in payloads)
            {
                sent &= await PostAsync(url, payload, cancellationToken);
            }
            return sent;
        }
        catch (Exception ex)
        {
            /* best effort */
            logger.LogWarning(ex, "Discord custom push for {Type} failed.", type);
            return false;
        }
    }

    // caller-escaped text, no pings
    public async Task<bool> PushToShareChannelAsync(string webhookUrl, string content, CancellationToken cancellationToken = default)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(webhookUrl) || string.IsNullOrWhiteSpace(content))
            {
                return false;
            }
            var payload = TextPayload(content, MentionSpec.None);
            if (await BotChannelAsync(webhookUrl, cancellationToken) is { } channel)
            {
                // text holds link
                EnqueueCard(NotificationType.RecordModified, channel, webhookUrl, [payload], Pings.None,
                    _ => NotificationCards.Share(content));
                return true;
            }
            return await PostAsync(webhookUrl, payload, cancellationToken);
        }
        catch (Exception ex)
        {
            /* best effort */
            // URL is secret
            logger.LogWarning("Discord share post failed ({Error}).", ex.GetType().Name);
            return false;
        }
    }

    // one card, no content link
    public async Task<bool> PushWantedCardAsync(NotificationType type, WantedDiscordEmbed card, CancellationToken cancellationToken = default)
    {
        try
        {
            if (!DiscordRouting.IsRoutable(type))
            {
                return false;
            }
            var config = await GetCachedConfigAsync(cancellationToken);
            if (!config.Enabled || !config.Webhooks.TryGetValue(type, out var url) || string.IsNullOrWhiteSpace(url))
            {
                return false;
            }
            var embed = WantedEmbed(card, config.SiteBaseUrl);
            var pings = await ResolvePingsAsync(type, null, config, cancellationToken);
            var payloads = Batches(pings, 0).Select(mention => EmbedPayload(mention, embed)).ToList();
            if (await BotChannelAsync(url, cancellationToken) is { } channel)
            {
                EnqueueCard(type, channel, url, payloads, pings, ping => NotificationCards.Wanted(card, config.SiteBaseUrl, ping));
                return true;
            }
            var sent = true;
            foreach (var payload in payloads)
            {
                sent &= await PostAsync(url, payload, cancellationToken);
            }
            return sent;
        }
        catch (Exception ex)
        {
            /* best effort */
            logger.LogWarning(ex, "Discord wanted card for {Type} failed.", type);
            return false;
        }
    }

    // the lines already carry their mentions, so no prefix; the allow-list keeps the ping to exactly these users
    public async Task<bool> PushDigestAsync(string content, IReadOnlyList<string> discordUserIds, string? href = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(content))
            {
                return false;
            }
            var config = await GetCachedConfigAsync(cancellationToken);
            if (!config.Enabled
                || !config.Webhooks.TryGetValue(NotificationType.PingDigest, out var url)
                || string.IsNullOrWhiteSpace(url))
            {
                return false;
            }
            var ids = discordUserIds.Where(IsSnowflake).Distinct().Take(100).ToList();
            var link = Link(config.SiteBaseUrl, href);
            var body = link is null ? content : $"{content}\n{link}";
            var payload = TextPayload(body, MentionSpec.Inline(ids));
            if (await BotChannelAsync(url, cancellationToken) is { } channel)
            {
                // lines hold mentions
                EnqueueCard(NotificationType.PingDigest, channel, url, [payload], new Pings(ids, null),
                    _ => NotificationCards.Digest(content, link));
                return true;
            }
            return await PostAsync(url, payload, cancellationToken);
        }
        catch (Exception ex)
        {
            /* best effort */
            logger.LogWarning(ex, "Discord ping digest failed.");
            return false;
        }
    }

    // wait=true makes Discord answer with the message, whose id the board edits from then on
    public async Task<string?> PostThreatBoardAsync(string webhookUrl, ThreatBoardEmbed embed,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var payload = new
            {
                username = "FIB",
                embeds = new[] { BoardEmbed(embed) },
                allowed_mentions = new { parse = Array.Empty<string>() },
            };
            var client = httpFactory.CreateClient(BoardClient);
            using var response = await client.PostAsJsonAsync(FactionThreatBoard.PostUrl(webhookUrl), payload, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Discord threat board post returned {Status}.", (int)response.StatusCode);
                return null;
            }
            await using var body = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var doc = await JsonDocument.ParseAsync(body, cancellationToken: cancellationToken);
            return doc.RootElement.TryGetProperty("id", out var id) && id.GetString() is { } messageId && IsSnowflake(messageId)
                ? messageId
                : null;
        }
        catch (Exception ex)
        {
            /* best effort */
            logger.LogWarning(ex, "Discord threat board post failed.");
            return null;
        }
    }

    // an edit carries no username: the message keeps the one it was posted with
    public async Task<ThreatBoardEdit> EditThreatBoardAsync(string webhookUrl, string messageId, ThreatBoardEmbed embed,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var payload = new
            {
                embeds = new[] { BoardEmbed(embed) },
                allowed_mentions = new { parse = Array.Empty<string>() },
            };
            var client = httpFactory.CreateClient(BoardClient);
            using var response = await client.PatchAsJsonAsync(
                FactionThreatBoard.EditUrl(webhookUrl, messageId), payload, cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                return ThreatBoardEdit.Edited;
            }
            var code = await DiscordErrorCodeAsync(response, cancellationToken);
            logger.LogWarning("Discord threat board edit returned {Status} (code {Code}).", (int)response.StatusCode, code);
            return FactionThreatBoard.RefusedEdit((int)response.StatusCode, code);
        }
        catch (Exception ex)
        {
            /* best effort */
            logger.LogWarning(ex, "Discord threat board edit failed.");
            return ThreatBoardEdit.Failed;
        }
    }

    public async Task<ThreatBoardRemoval> DeleteThreatBoardAsync(string webhookUrl, string messageId,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var client = httpFactory.CreateClient(BoardClient);
            using var response = await client.DeleteAsync(FactionThreatBoard.EditUrl(webhookUrl, messageId), cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                return ThreatBoardRemoval.Removed;
            }
            var code = await DiscordErrorCodeAsync(response, cancellationToken);
            logger.LogWarning("Discord threat board delete returned {Status} (code {Code}).", (int)response.StatusCode, code);
            return FactionThreatBoard.RefusedDelete((int)response.StatusCode, code);
        }
        catch (Exception ex)
        {
            /* best effort */
            logger.LogWarning(ex, "Discord threat board delete failed.");
            return ThreatBoardRemoval.Failed;
        }
    }

    private static object BoardEmbed(ThreatBoardEmbed embed) => new
    {
        title = embed.Title,
        description = embed.Description,
        color = embed.Color,
        // Discord renders it in each reader's own time zone
        timestamp = embed.AsOfUtc.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture),
        footer = new { text = embed.Footer },
    };

    // Discord's JSON error carries a numeric code beside the HTTP status
    private static async Task<int?> DiscordErrorCodeAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            await using var body = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var doc = await JsonDocument.ParseAsync(body, cancellationToken: cancellationToken);
            return doc.RootElement.TryGetProperty("code", out var code) && code.TryGetInt32(out var value) ? value : null;
        }
        catch
        {
            /* ignore */
            return null;
        }
    }

    // Discord rejects empty field values
    private static string Field(string? value) => string.IsNullOrWhiteSpace(value) ? "—" : value;

    private static string Truncate(string value, int max)
        => value.Length <= max ? value : value[..(max - 1)] + "…";

    // UtcNow-stamped dates render in the server's zone (TZ=Europe/Berlin); anything else is already local
    private static DateTime Local(DateTime value)
        => value.Kind == DateTimeKind.Utc ? value.ToLocalTime() : value;

    // single agent -> "<@snowflake>" for use inside an embed field, or null when unpingable
    private async Task<string?> ResolveMentionChipAsync(string? agentId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(agentId))
        {
            return null;
        }
        var ids = await ResolveDiscordIdsAsync(new[] { agentId }, cancellationToken);
        return ids.Count > 0 ? $"<@{ids[0]}>" : null;
    }

    // recipients or role
    private async Task<Pings> ResolvePingsAsync(NotificationType type, IReadOnlyCollection<string>? recipientAgentIds,
        DiscordWebhookConfig config, CancellationToken cancellationToken)
    {
        if (DiscordRouting.PingsRole(type))
        {
            var roleId = config.Roles.GetValueOrDefault(type);
            return new Pings([], IsSnowflake(roleId) ? roleId : null);
        }
        if (DiscordRouting.PingsRecipients(type) && recipientAgentIds is { Count: > 0 })
        {
            return new Pings(await ResolveDiscordIdsAsync(recipientAgentIds, cancellationToken), null);
        }
        return Pings.None;
    }

    /// <summary>Splits a ping list into batches that each fit one message beside a body of the given length.</summary>
    public static List<List<string>> MentionBatches(IReadOnlyList<string> discordIds, int bodyLength)
    {
        // the prefix and the body are joined by one space
        var room = MaxMessageChars - bodyLength - 1;
        var batches = new List<List<string>>();
        var batch = new List<string>();
        var used = 0;
        foreach (var id in discordIds)
        {
            // "<@id>", plus a space after the first one
            var cost = id.Length + 3 + (batch.Count > 0 ? 1 : 0);
            if (batch.Count > 0 && (batch.Count >= MaxMessageMentions || used + cost > room))
            {
                batches.Add(batch);
                batch = new List<string>();
                used = 0;
                cost = id.Length + 3;
            }
            batch.Add(id);
            used += cost;
        }
        if (batch.Count > 0)
        {
            batches.Add(batch);
        }
        return batches;
    }

    // agent id -> Discord snowflake; drops empties and the demo placeholder; MentionBatches keeps each post in bounds
    private async Task<List<string>> ResolveDiscordIdsAsync(IReadOnlyCollection<string> agentIds, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var ids = await db.Users
            .Where(u => agentIds.Contains(u.Id))
            .Select(u => u.DiscordId)
            .ToListAsync(cancellationToken);
        return ids.Where(IsSnowflake).Distinct().ToList()!;
    }

    /// <summary>Only numeric ids are real Discord users (guards "" and the seeded "demo" user).</summary>
    public static bool IsSnowflake(string? value)
        => !string.IsNullOrEmpty(value) && value.All(char.IsAsciiDigit);

    public async Task<DiscordWebhookConfig> GetConfigAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var values = await db.SystemSettings.AsNoTracking().ToDictionaryAsync(e => e.Key, e => e.Value, cancellationToken);
        return Build(values);
    }

    public async Task SaveConfigAsync(DiscordWebhookConfigInput input, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireLeadership(actor);

        // light validation: URLs must be https when present
        var baseUrl = Trim(input.SiteBaseUrl);
        if (baseUrl is not null && !baseUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Die Basis-URL muss mit https:// beginnen.");
        }
        foreach (var type in DiscordRouting.RoutableTypes)
        {
            input.Webhooks.TryGetValue(type, out var raw);
            if (Trim(raw) is { } url && !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"Der Webhook für „{NotificationTypeDisplay.Name(type)}“ muss mit https:// beginnen.");
            }
        }
        foreach (var type in DiscordRouting.RoleRoutableTypes)
        {
            input.Roles.TryGetValue(type, out var rawRole);
            if (Trim(rawRole) is { } role && !role.All(char.IsAsciiDigit))
            {
                throw new InvalidOperationException($"Die Rollen-ID für „{NotificationTypeDisplay.Name(type)}“ darf nur Ziffern enthalten.");
            }
        }
        if (!FactionThreatBoard.IsValidThreshold(input.ThreatBoardThreshold))
        {
            throw new InvalidOperationException(
                $"Die Schwelle der Gefahrenlage muss zwischen {DiscordWebhookConfig.MinThreatBoardThreshold} und "
                + $"{DiscordWebhookConfig.MaxThreatBoardThreshold} liegen.");
        }

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await SetAsync(db, SystemSettingKeys.DiscordEnabled, input.Enabled ? "true" : "false", cancellationToken);
        await SetAsync(db, SystemSettingKeys.SiteBaseUrl, baseUrl, cancellationToken);
        await SetAsync(db, SystemSettingKeys.DiscordIncludeHeadline, input.IncludeHeadline ? "true" : "false", cancellationToken);
        await SetAsync(db, SystemSettingKeys.DiscordThreatBoardThreshold,
            input.ThreatBoardThreshold.ToString(CultureInfo.InvariantCulture), cancellationToken);
        foreach (var type in DiscordRouting.RoutableTypes)
        {
            input.Webhooks.TryGetValue(type, out var raw);
            await SetAsync(db, SystemSettingKeys.DiscordWebhookPrefix + type, Trim(raw), cancellationToken);
        }
        foreach (var type in DiscordRouting.RoleRoutableTypes)
        {
            input.Roles.TryGetValue(type, out var rawRole);
            await SetAsync(db, SystemSettingKeys.DiscordRolePrefix + type, Trim(rawRole), cancellationToken);
        }
        await db.SaveChangesAsync(cancellationToken);

        cache.Remove(CacheKey);
    }

    public async Task<bool> TestAsync(NotificationType type, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireLeadership(actor);

        var config = await GetConfigAsync(cancellationToken);
        var url = config.Webhooks.GetValueOrDefault(type);
        var hasUrl = !string.IsNullOrWhiteSpace(url);
        // alarm channel wins
        var channel = type == NotificationType.EmergencyAlarm ? await TestAlarmChannelAsync(cancellationToken) : null;
        if (channel is null && hasUrl)
        {
            channel = await BotChannelAsync(url!, cancellationToken);
        }
        // bot token only
        if (channel is { } target && services.GetService<IDiscordBotSender>() is { } sender)
        {
            try
            {
                var card = NotificationSamples.Card(type, config.SiteBaseUrl,
                    await RegulationTestPost.TesterDiscordIdAsync(dbFactory, actor, cancellationToken),
                    config.Roles.GetValueOrDefault(type), DateTime.UtcNow);
                await sender.SendAsync(target, card, AllowedMentionsProperties.None, cancellationToken: cancellationToken);
                return true;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // reason for the admin
                var reason = DiscordBotStatus.Describe(ex);
                logger.LogWarning("Discord bot test post failed ({Error}).", reason);
                throw new InvalidOperationException(
                    $"Der Bot konnte die Testkarte nicht senden ({reason}). Kanalrechte des Bots prüfen.", ex);
            }
        }
        if (!hasUrl)
        {
            return false;
        }
        var text = $"🔔 Test-Benachrichtigung ({NotificationTypeDisplay.Name(type)}) – die Anbindung funktioniert.";
        return await PostAsync(url!, TextPayload(text, MentionSpec.None), cancellationToken);
    }

    // null: webhook posts
    private async Task<ulong?> TestAlarmChannelAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await routes.AlarmChannelAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            /* best effort */
            logger.LogWarning("Discord alarm route failed ({Error}).", ex.GetType().Name);
            return null;
        }
    }

    private async Task<DiscordWebhookConfig> GetCachedConfigAsync(CancellationToken cancellationToken)
    {
        if (cache.TryGetValue(CacheKey, out DiscordWebhookConfig? cached) && cached is not null)
        {
            return cached;
        }
        var config = await GetConfigAsync(cancellationToken);
        cache.Set(CacheKey, config, CacheDuration);
        return config;
    }

    // body stays app-authored and identity-free; the optional prefix pings the target, and allowed_mentions is an explicit allow-list so nothing else (e.g. @everyone) can resolve
    private static object TextPayload(string content, MentionSpec mention) => new
    {
        content = mention.Prefix.Length > 0 ? $"{mention.Prefix} {content}" : content,
        username = "FIB",
        allowed_mentions = mention.AllowedMentions,
    };

    // embed payload with an optional ping prefix; allowed_mentions stays an explicit allow-list
    private static object EmbedPayload(MentionSpec mention, object embed) => new
    {
        content = mention.Prefix.Length > 0 ? mention.Prefix : (string?)null,
        username = "FIB",
        embeds = new[] { embed },
        allowed_mentions = mention.AllowedMentions,
    };

    // shared with fallback
    private async Task<bool> PostAsync(string url, object payload, CancellationToken cancellationToken)
    {
        var client = httpFactory.CreateClient("discord");
        using var response = await client.PostAsJsonAsync(url, payload, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            logger.LogWarning("Discord webhook returned {Status}.", (int)response.StatusCode);
        }
        return response.IsSuccessStatusCode;
    }

    // absent keys, no nulls
    private static Dictionary<string, object> WantedEmbed(WantedDiscordEmbed card, string baseUrl)
    {
        var embed = new Dictionary<string, object>
        {
            ["title"] = card.Title,
            ["color"] = card.Color,
            ["footer"] = new { text = card.Footer },
            ["fields"] = card.Fields.Select(f => new { name = f.Name, value = f.Value, inline = f.Inline }).ToArray(),
        };
        if (Link(baseUrl, card.ProfilePath) is { } profile)
        {
            embed["url"] = profile;
        }
        if (Link(baseUrl, card.ImagePath) is { } image)
        {
            embed["image"] = new { url = image };
        }
        if (Link(baseUrl, card.ThumbnailPath) is { } thumbnail)
        {
            embed["thumbnail"] = new { url = thumbnail };
        }
        if (card.TimestampUtc is { } at)
        {
            embed["timestamp"] = Local(at).ToString("yyyy-MM-ddTHH:mm:sszzz", CultureInfo.InvariantCulture);
        }
        return embed;
    }

    /// <summary>The channel text of a personal ping without the mention; what a direct message carries.</summary>
    public static string PersonalText(NotificationType type, string baseUrl, string? href) => Compose(type, baseUrl, href);

    // generic per-category notice + login-gated link; NEVER the in-app title (which may carry names/notes/VS content)
    private static string Compose(NotificationType type, string baseUrl, string? href)
    {
        var sb = new StringBuilder(Notice(type));
        // always deep-link to the relevant record; fall back to the category's landing page
        var link = Link(baseUrl, href) ?? Link(baseUrl, FallbackRoute(type));
        if (link is not null)
        {
            sb.Append('\n').Append(link);
        }
        return sb.ToString();
    }

    // announcements and recruiting carry the title when the admin allows; an alarm always does, the situation is its point
    private static bool ShouldIncludeHeadline(NotificationType type, DiscordWebhookConfig config, string? headline)
        => !string.IsNullOrWhiteSpace(headline)
            && (type == NotificationType.EmergencyAlarm
                || (config.IncludeHeadline && type is NotificationType.Announcement or NotificationType.Recruiting));

    // app-authored header + login-gated link; single-line, capped, mentions stay inert via allowed_mentions
    private static string ComposeHeadline(string headline, string baseUrl, string? href)
    {
        var sb = new StringBuilder(Truncate(headline.Replace('\r', ' ').Replace('\n', ' ').Trim(), 300));
        var link = Link(baseUrl, href);
        if (link is not null)
        {
            sb.Append('\n').Append(link);
        }
        return sb.ToString();
    }

    // category landing page used when a notification carries no record link
    internal static string FallbackRoute(NotificationType type) => type switch
    {
        NotificationType.Announcement => "/brett",
        NotificationType.SituationReport => "/lageberichte",
        NotificationType.Recruiting => "/bewerbungen",
        NotificationType.JobAssigned => "/aufgaben",
        NotificationType.JobDueSoon => "/aufgaben",
        NotificationType.MeetingScheduled => "/besprechungen",
        NotificationType.MeetingReminder => "/besprechungen",
        NotificationType.AppointmentAssigned => "/kalender",
        NotificationType.PersonnelEntry => "/personal",
        NotificationType.AgentTerminated => "/personal",
        NotificationType.DecorationAwarded => "/personal",
        NotificationType.AgentPromoted => "/personal",
        // the one outward category: its fallback must stay outside, or a generic push would post an internal
        // destination into the public channel
        NotificationType.PublicWantedPublished => "/gesucht",
        NotificationType.PublicPressPublished => "/presse",
        // the internal desk, not the citizen portal: the ping goes to leadership
        NotificationType.PublicTicketCreated => "/tickets",
        NotificationType.PublicCaptureReported => "/hinweise",
        NotificationType.PublicTipCreated => "/hinweise",
        NotificationType.PingDigest => "/benachrichtigungen",
        NotificationType.AcknowledgmentReminder => "/brett",
        NotificationType.SavedSearchHit => "/suche",
        NotificationType.InactivityNudge => "/abmeldungen",
        NotificationType.FactionThreatBoard => "/fraktionen",
        NotificationType.TestAssigned => "/tests",
        NotificationType.TestDueReminder => "/tests",
        NotificationType.TaskforceChat => "/taskforces",
        NotificationType.EmergencyAlarm => "/einsatzalarme",
        _ => "/dashboard",
    };

    internal static string Notice(NotificationType type) => type switch
    {
        NotificationType.Announcement => "📢 Neue Ankündigung im Schwarzen Brett.",
        NotificationType.Followup => "⏰ Eine Wiedervorlage ist fällig.",
        NotificationType.SituationReport => "📊 Ein neuer Lagebericht liegt vor.",
        NotificationType.Recruiting => "📝 Neue Aktivität im Bewerbungswesen.",
        NotificationType.Mention => "💬 Es gibt eine neue Erwähnung in einer Akte.",
        NotificationType.JobAssigned => "📌 Dir wurde eine Aufgabe zugewiesen.",
        NotificationType.JobDueSoon => "⏰ Eine Aufgabe wird bald fällig.",
        NotificationType.MeetingScheduled => "📅 Eine neue Besprechung wurde angesetzt.",
        NotificationType.MeetingReminder => "⏰ Eine Besprechung beginnt bald.",
        NotificationType.AppointmentAssigned => "📅 Du wurdest zu einem Termin eingeladen.",
        NotificationType.PersonnelEntry => "📝 Neuer Personalakten-Eintrag.",
        NotificationType.AgentTerminated => "⚠️ Eine Kündigung wurde ausgesprochen.",
        NotificationType.DecorationAwarded => "🎖️ Ein Ehrenzeichen wurde verliehen.",
        NotificationType.AgentPromoted => "📈 Ein Agent wurde befördert.",
        NotificationType.PublicWantedPublished => "🔎 Neue öffentliche Fahndung.",
        NotificationType.PublicPressPublished => "📰 Neue Pressemitteilung.",
        NotificationType.PublicTicketCreated => "📨 Ein neues Ticket liegt im Eingang.",
        NotificationType.PublicCaptureReported => "🚨 Ein Bürger meldet die Ergreifung einer gesuchten Person.",
        NotificationType.PublicTipCreated => "💡 Ein neuer Bürgerhinweis liegt im Eingang.",
        NotificationType.PingDigest => "🗞️ Dein Tagesüberblick liegt bereit.",
        NotificationType.AcknowledgmentReminder => "📋 Eine Ankündigung wartet noch auf deine Quittierung.",
        NotificationType.SavedSearchHit => "🔍 Eine deiner gespeicherten Suchen hat neue Treffer.",
        NotificationType.InactivityNudge => "👋 Die Führung bittet dich um eine kurze Rückmeldung.",
        NotificationType.FactionThreatBoard => "🚨 Gefahrenlage der Fraktionen.",
        NotificationType.TestAssigned => "📝 Dir wurde ein Test zugewiesen.",
        NotificationType.TestDueReminder => "⏰ Ein Test wird bald fällig.",
        NotificationType.TaskforceChat => "💬 Neue Nachricht in einem Taskforce-Chat.",
        NotificationType.EmergencyAlarm => "🚨 Einsatzalarm",
        _ => $"🔔 Neue Benachrichtigung: {NotificationTypeDisplay.Name(type)}.",
    };

    /// <summary>Absolute href as-is, a relative one joined onto the base; null without an href.</summary>
    public static string? Link(string baseUrl, string? href)
    {
        if (string.IsNullOrWhiteSpace(href))
        {
            return null;
        }
        if (href.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || href.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            return href;
        }
        return $"{baseUrl.TrimEnd('/')}/{href.TrimStart('/')}";
    }

    private static DiscordWebhookConfig Build(IReadOnlyDictionary<string, string?> values)
    {
        var enabled = string.Equals(values.GetValueOrDefault(SystemSettingKeys.DiscordEnabled), "true", StringComparison.OrdinalIgnoreCase);
        var baseUrl = Trim(values.GetValueOrDefault(SystemSettingKeys.SiteBaseUrl)) ?? DiscordWebhookConfig.DefaultBaseUrl;
        var map = new Dictionary<NotificationType, string?>();
        foreach (var type in DiscordRouting.RoutableTypes)
        {
            map[type] = Trim(values.GetValueOrDefault(SystemSettingKeys.DiscordWebhookPrefix + type));
        }
        // the appointment channel used to hang on AppointmentScheduled; keep it until the settings are saved again
        if (!values.ContainsKey(SystemSettingKeys.DiscordWebhookPrefix + NotificationType.AppointmentAssigned))
        {
            map[NotificationType.AppointmentAssigned] = Trim(values.GetValueOrDefault(
                SystemSettingKeys.DiscordWebhookPrefix + nameof(NotificationType.AppointmentScheduled)));
        }
        var roles = new Dictionary<NotificationType, string?>();
        foreach (var type in DiscordRouting.RoleRoutableTypes)
        {
            // unset falls back to the category default (same pattern as SiteBaseUrl)
            roles[type] = Trim(values.GetValueOrDefault(SystemSettingKeys.DiscordRolePrefix + type))
                ?? DiscordRouting.DefaultRole(type);
        }
        // default on: only an explicit "false" suppresses headers
        var includeHeadline = !string.Equals(values.GetValueOrDefault(SystemSettingKeys.DiscordIncludeHeadline), "false", StringComparison.OrdinalIgnoreCase);
        var threshold = FactionThreatBoard.ParseThreshold(values.GetValueOrDefault(SystemSettingKeys.DiscordThreatBoardThreshold));
        return new DiscordWebhookConfig(enabled, baseUrl, map, roles, includeHeadline, threshold);
    }

    private static string? Trim(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static async Task SetAsync(AppDbContext db, string key, string? value, CancellationToken cancellationToken)
    {
        var row = await db.SystemSettings.FirstOrDefaultAsync(e => e.Key == key, cancellationToken);
        if (row is null)
        {
            db.SystemSettings.Add(new SystemSetting { Key = key, Value = value });
        }
        else
        {
            row.Value = value;
        }
    }

    // ping prefix + matching allow-list; allow-lists (not parse) keep the ping scoped to exactly these targets
    private readonly record struct MentionSpec(string Prefix, object AllowedMentions)
    {
        private static readonly object SuppressAll = new { parse = Array.Empty<string>() };

        public static MentionSpec None => new(string.Empty, SuppressAll);

        public static MentionSpec Role(string roleId)
            => new($"<@&{roleId}>", new { parse = Array.Empty<string>(), roles = new[] { roleId } });

        public static MentionSpec Users(IReadOnlyList<string> discordIds)
            => new(string.Join(' ', discordIds.Select(id => $"<@{id}>")),
                new { parse = Array.Empty<string>(), users = discordIds });

        // mentions written into the body itself; only the allow-list is attached
        public static MentionSpec Inline(IReadOnlyList<string> discordIds)
            => new(string.Empty, new { parse = Array.Empty<string>(), users = discordIds });
    }
}
