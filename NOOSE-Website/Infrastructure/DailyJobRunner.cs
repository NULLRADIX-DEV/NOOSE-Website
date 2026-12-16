using System.Globalization;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Models.Common;

namespace NOOSE_Website.Infrastructure;

/// <summary>Runs a daily job at its Berlin night time and stamps the run after it succeeded.</summary>
public static class DailyJobRunner
{
    private static readonly TimeSpan MinWait = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan MaxWait = TimeSpan.FromHours(1);
    private static readonly TimeSpan RetryAfterFailure = TimeSpan.FromHours(1);

    /// <summary>One check: runs the job when due and writes the stamp only after it returned; false when not due.</summary>
    public static async Task<bool> TickAsync(DateTime nowUtc, TimeSpan berlinTimeOfDay, bool runWithoutStamp,
        Func<CancellationToken, Task<DateTime?>> readStamp, Func<DateTime, CancellationToken, Task> writeStamp,
        Func<CancellationToken, Task> job, CancellationToken cancellationToken)
    {
        var last = await readStamp(cancellationToken);
        var due = last is null && runWithoutStamp || DailyJobSchedule.IsDue(nowUtc, last, berlinTimeOfDay);
        if (!due)
        {
            return false;
        }
        await job(cancellationToken);
        await writeStamp(nowUtc, cancellationToken);
        return true;
    }

    /// <summary>Hosted loop: staggered first delay, then wake at most hourly and run when due.</summary>
    public static async Task RunLoopAsync(string name, TimeSpan baseDelay, TimeSpan berlinTimeOfDay, bool runWithoutStamp,
        IServiceScopeFactory scopeFactory, Func<IServiceProvider, CancellationToken, Task> job, ILogger logger,
        CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(WorkerStagger.FirstDelay(name, baseDelay), stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            var wait = RetryAfterFailure;
            try
            {
                using var scope = scopeFactory.CreateScope();
                var factory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>();
                await TickAsync(DateTime.UtcNow, berlinTimeOfDay, runWithoutStamp,
                    ct => ReadStampAsync(factory, name, ct), (at, ct) => WriteStampAsync(factory, name, at, ct),
                    ct => job(scope.ServiceProvider, ct), stoppingToken);
                var last = await ReadStampAsync(factory, name, stoppingToken);
                var now = DateTime.UtcNow;
                wait = DailyJobSchedule.NextRunUtc(now, last, berlinTimeOfDay) - now;
                wait = wait < MinWait ? MinWait : wait > MaxWait ? MaxWait : wait;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Daily job {Job} failed.", name);
            }

            try
            {
                await Task.Delay(wait, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    /// <summary>Last stamped run of a job (UTC), or null when it never ran.</summary>
    public static async Task<DateTime?> ReadStampAsync(IDbContextFactory<AppDbContext> factory, string name,
        CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var key = SystemSettingKeys.DailyJobLastRunPrefix + name;
        var value = await db.SystemSettings.AsNoTracking().Where(s => s.Key == key).Select(s => s.Value)
            .FirstOrDefaultAsync(cancellationToken);
        return DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var at)
            ? at.ToUniversalTime() : null;
    }

    /// <summary>Upserts the stamp; update by statement so no audit row is written for a worker value.</summary>
    public static async Task WriteStampAsync(IDbContextFactory<AppDbContext> factory, string name, DateTime atUtc,
        CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var key = SystemSettingKeys.DailyJobLastRunPrefix + name;
        var value = atUtc.ToString("o", CultureInfo.InvariantCulture);
        if (await UpdateAsync(db, key, value, cancellationToken) > 0)
        {
            return;
        }
        try
        {
            db.SystemSettings.Add(new SystemSetting { Key = key, Value = value });
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // lost race
            db.ChangeTracker.Clear();
            await UpdateAsync(db, key, value, cancellationToken);
        }
    }

    private static Task<int> UpdateAsync(AppDbContext db, string key, string value, CancellationToken cancellationToken)
        => db.SystemSettings.Where(s => s.Key == key)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Value, value), cancellationToken);
}
