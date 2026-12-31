using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;

namespace NOOSE_Website.Infrastructure.Followups;

/// <summary>Notifies assignees and followers of due follow-ups and escalates long-overdue ones to leadership.</summary>
public sealed class FollowupDueWorker(IServiceScopeFactory scopeFactory, ILogger<FollowupDueWorker> logger)
    : BackgroundService
{
    // within the minute
    private static readonly TimeSpan DueInterval = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan EscalationInterval = TimeSpan.FromMinutes(5);

    // light query, unstaggered
    private static readonly TimeSpan DueDelay = TimeSpan.FromSeconds(20);

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
        => Task.WhenAll(
            RepeatAsync(DueDelay, DueInterval, ProcessDueAsync, "Reminder-Fälligkeitsprüfung fehlgeschlagen.", stoppingToken),
            RepeatAsync(WorkerStagger.FirstDelay(nameof(FollowupDueWorker), TimeSpan.FromSeconds(30)), EscalationInterval,
                EscalateAsync, "Reminder-Eskalation fehlgeschlagen.", stoppingToken));

    private async Task RepeatAsync(TimeSpan delay, TimeSpan interval, Func<CancellationToken, Task> run, string failure,
        CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(delay, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        using var timer = new PeriodicTimer(interval);
        do
        {
            try
            {
                await run(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "{Failure}", failure);
            }
        }
        while (await SafeWaitAsync(timer, stoppingToken));
    }

    private static async Task<bool> SafeWaitAsync(PeriodicTimer timer, CancellationToken stoppingToken)
    {
        try
        {
            return await timer.WaitForNextTickAsync(stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    private async Task EscalateAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var followups = scope.ServiceProvider.GetRequiredService<IFollowupService>();
        var escalated = await followups.EscalateOverdueAsync(DateTime.UtcNow, cancellationToken);
        if (escalated > 0)
        {
            logger.LogInformation("Reminder eskaliert: {Count}.", escalated);
        }
    }

    private async Task ProcessDueAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var dbFactory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>();
        var notifications = scope.ServiceProvider.GetRequiredService<INotificationService>();
        var watchlist = scope.ServiceProvider.GetRequiredService<IWatchlistService>();

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await NotifyDueAsync(db, notifications, watchlist, DateTime.UtcNow, cancellationToken, logger);
    }

    /// <summary>A reminder as the run read it; the claim holds only while its time is still this one.</summary>
    private sealed record DueReminder(string Id, string EntityType, string EntityId, string? ResponsibleAgentId, string? Note,
        DateTime DueAt, bool HasTime, ReminderLead Lead);

    /// <summary>Claims each due message, then tells the responsible and the followers who may see the record.</summary>
    public static async Task<int> NotifyDueAsync(AppDbContext db, INotificationService notifications,
        IWatchlistService watchlist, DateTime now, CancellationToken cancellationToken, ILogger? logger = null)
    {
        // zones need memory
        var reach = now + ReminderTimes.Reach;
        var due = (await db.Followups.AsNoTracking()
                .Where(w => !w.Done && w.NotifiedAt == null
                    && (w.DueAt <= now || (w.HasTime && w.Lead != ReminderLead.None && w.DueAt <= reach)))
                .OrderBy(w => w.DueAt)
                .Select(w => new DueReminder(w.Id, w.EntityType, w.EntityId, w.ResponsibleAgentId, w.Note, w.DueAt, w.HasTime, w.Lead))
                .ToListAsync(cancellationToken))
            .Where(w => ReminderTimes.AnnounceAt(w.DueAt, w.HasTime, w.Lead) <= now)
            .ToList();
        if (due.Count == 0)
        {
            return 0;
        }

        var refs = due.Select(w => (w.EntityType, w.EntityId)).Distinct().ToList();
        var resolved = await RecordsReference.ResolveAsync(db, refs, cancellationToken);

        var notified = 0;
        foreach (var w in due)
        {
            // rest waits for next run
            if (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            if (!resolved.TryGetValue((w.EntityType, w.EntityId), out var record))
            {
                // trashed parent: stamp silently
                await ClaimAsync(db, w, now);
                continue;
            }

            var recipientIds = new HashSet<string>(StringComparer.Ordinal);
            if (!string.IsNullOrEmpty(w.ResponsibleAgentId))
            {
                recipientIds.Add(w.ResponsibleAgentId);
            }
            foreach (var followerId in await watchlist.GetFollowerIdsAsync(w.EntityType, w.EntityId, cancellationToken))
            {
                recipientIds.Add(followerId);
            }

            var allowed = await RecipientScopes.WhoMaySeeAsync(db, w.EntityType, w.EntityId, recipientIds, now, cancellationToken);

            // new time wins
            if (!await ClaimAsync(db, w, now) || allowed.Count == 0)
            {
                continue;
            }
            var title = ReminderTimes.Title(record.Display, w.Note, w.DueAt, w.HasTime, now);
            try
            {
                await notifications.NotifyReminderAsync(allowed, title, ReminderTimes.Notice(w.DueAt, w.HasTime, now),
                    record.Href, CancellationToken.None);
                notified++;
            }
            catch (Exception ex)
            {
                logger?.LogError(ex, "Reminder {Id} ließ sich nicht melden.", w.Id);
                // nobody told yet
                if (!await db.Notifications.AnyAsync(n => n.Type == NotificationType.Followup && n.Title == title && n.CreatedAt >= now,
                        CancellationToken.None))
                {
                    await ReleaseAsync(db, w.Id, now);
                }
            }
        }
        return notified;
    }

    /// <summary>Stamps the reminder only while the row is still open, unstamped and has the time that was read.</summary>
    private static async Task<bool> ClaimAsync(AppDbContext db, DueReminder w, DateTime now)
        => await db.Followups
            .Where(x => x.Id == w.Id && !x.Done && x.NotifiedAt == null
                && x.DueAt == w.DueAt && x.HasTime == w.HasTime && x.Lead == w.Lead)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.NotifiedAt, now), CancellationToken.None) == 1;

    /// <summary>Gives the own claim back, so the next run tries again.</summary>
    private static async Task ReleaseAsync(AppDbContext db, string id, DateTime now)
        => await db.Followups
            .Where(x => x.Id == id && x.NotifiedAt == now)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.NotifiedAt, (DateTime?)null), CancellationToken.None);
}
