using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Infrastructure.Discord;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Services;

/// <summary>What happened on a citizen's own ticket, tip or objection.</summary>
public enum CitizenDmKind
{
    TicketAnswered,
    TicketWaiting,
    TicketClosed,
    TipQuestion,
    RewardPaid,
    ObjectionDecided,
}

/// <summary>The only bot texts a citizen gets: case number and link, never content.</summary>
public static class CitizenDmTexts
{
    public static string Sentence(CitizenDmKind kind, string caseNumber) => kind switch
    {
        CitizenDmKind.TicketAnswered => $"📨 Es gibt eine Antwort zu deinem Ticket {caseNumber}.",
        CitizenDmKind.TicketWaiting => $"⏳ Dein Ticket {caseNumber} wartet auf deine Antwort.",
        CitizenDmKind.TicketClosed => $"📁 Dein Ticket {caseNumber} wurde ohne Rückmeldung abgeschlossen.",
        CitizenDmKind.TipQuestion => $"💡 Es gibt eine Rückfrage zu deinem Hinweis {caseNumber}.",
        CitizenDmKind.RewardPaid => $"💰 Für deinen Hinweis {caseNumber} wurde eine Belohnung ausgezahlt.",
        CitizenDmKind.ObjectionDecided => $"⚖️ Über deinen Einspruch {caseNumber} wurde entschieden.",
        _ => "🔔 Es gibt Neues im Bürgerportal.",
    };

    /// <summary>The sentence and the portal link on its own line.</summary>
    public static string Compose(CitizenDmKind kind, string caseNumber, string baseUrl, string href)
        => $"{Sentence(kind, caseNumber)}\n{DiscordWebhookService.Link(baseUrl, href)}";
}

/// <summary>Sends a citizen a direct message about their own ticket, tip or objection.</summary>
public interface ICitizenDmService
{
    /// <summary>Admin switch on and bot token present.</summary>
    Task<bool> ActiveAsync(CancellationToken cancellationToken = default);

    /// <summary>Queues the DM; skips a reply while the last is unread. Call before the bell.</summary>
    /// <remarks>Never throws: a citizen notice is best effort, and the bell stays the record.</remarks>
    Task SendAsync(string? userId, CitizenDmKind kind, string caseNumber, string href, NotificationType bellType,
        CancellationToken cancellationToken = default);
}

/// <inheritdoc cref="ICitizenDmService" />
public sealed class CitizenDmService(
    IDbContextFactory<AppDbContext> dbFactory,
    IDiscordDmService directMessages,
    IDiscordWebhookService webhook,
    IDiscordDmQueue queue,
    ILogger<CitizenDmService> logger) : ICitizenDmService
{
    public async Task<bool> ActiveAsync(CancellationToken cancellationToken = default)
        => await directMessages.GetSettingsAsync(cancellationToken) is { Citizens: true, BotConfigured: true };

    public async Task SendAsync(string? userId, CitizenDmKind kind, string caseNumber, string href,
        NotificationType bellType, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId) || userId == DemoIdentity.AgentId)
        {
            return;
        }
        try
        {
            if (!await ActiveAsync(cancellationToken))
            {
                return;
            }

            await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
            // conversations ping once
            if (kind is CitizenDmKind.TicketAnswered or CitizenDmKind.TipQuestion
                && await db.Notifications.AsNoTracking()
                    .AnyAsync(n => n.RecipientId == userId && n.Type == bellType && n.Href == href && n.ReadAt == null,
                        cancellationToken))
            {
                return;
            }

            var discordId = await db.Users.AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => u.DiscordId)
                .FirstOrDefaultAsync(cancellationToken);
            if (!DiscordWebhookService.IsSnowflake(discordId))
            {
                return;
            }

            var baseUrl = (await webhook.GetConfigAsync(cancellationToken)).SiteBaseUrl;
            // channel outs citizen
            queue.Enqueue(new DiscordDmJob(userId, discordId!, CitizenDmTexts.Compose(kind, caseNumber, baseUrl, href),
                null, null));
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            // never log text
            logger.LogWarning("Citizen direct message for {UserId} not queued ({Error}).", userId, ex.GetType().Name);
        }
    }
}
