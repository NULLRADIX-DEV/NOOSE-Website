using System.Globalization;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Models.Common;

namespace NOOSE_Website.Infrastructure;

/// <summary>Runs a daily job at its Berlin night time.</summary>
public static class DailyJobRunner
{
    private static readonly TimeSpan MinWait = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan MaxWait = TimeSpan.FromHours(1);
    private static readonly TimeSpan RetryAfterFailure = TimeSpan.FromHours(1);
    private const int MaxFailures = 3;

    /// <summary>Consecutive job failures.</summary>
    public sealed record LoopState(int Failures = 0);

    /// <summary>When to retry: 1 h twice, then the next night.</summary>
    public static DateTime NextAttemptUtc(DateTime nowUtc, int consecutiveFailures, TimeSpan berlinTimeOfDay)
    {
        if (consecutiveFailures < MaxFailures)
        {
            return nowUtc + RetryAfterFailure;
        }
        var target = DailyJobSchedule.NextRunUtc(nowUtc, null, berlinTimeOfDay);
        return target > nowUtc ? target : DailyJobSchedule.NextRunUtc(nowUtc, nowUtc, berlinTimeOfDay);
    }

    /// <summary>Next wait after a clean check.</summary>
    public static (LoopState State, TimeSpan Wait) AfterCheck(DateTime nowUtc, TimeSpan berlinTimeOfDay, DateTime? lastRunUtc)
    {
        var wait = DailyJobSchedule.NextRunUtc(nowUtc, lastRunUtc, berlinTimeOfDay) - nowUtc;
        return (new LoopState(), wait < MinWait ? MinWait : wait > MaxWait ? MaxWait : wait);
    }

    /// <summary>Next state and wait after a failure.</summary>
    public static (LoopState State, TimeSpan Wait) AfterFailure(LoopState state, DateTime nowUtc, TimeSpan berlinTimeOfDay)
    {
        var failures = state.Failures + 1;
        var wait = NextAttemptUtc(nowUtc, failures, berlinTimeOfDay) - nowUtc;
        return (state with { Failures = failures >= MaxFailures ? 0 : failures }, wait);
    }

    /// <summary>One check: stamps the day, runs the job, and restores the old stamp on failure.</summary>
    public static async Task<bool> TickAsync(DateTime nowUtc, TimeSpan berlinTimeOfDay, bool runWithoutStamp,
        Func<CancellationToken, Task<DateTime?>> readStamp, Func<DateTime?, CancellationToken, Task> writeStamp,
        Func<CancellationToken, Task> job, Action<Exception> onStampFailure, CancellationToken cancellationToken)
    {
        var last = await readStamp(cancellationToken);
        var due = last is null && runWithoutStamp || DailyJobSchedule.IsDue(nowUtc, last, berlinTimeOfDay);
        if (!due)
        {
            return false;
        }
        await writeStamp(nowUtc, cancellationToken);
        try
        {
            await job(cancellationToken);
        }
        catch
        {
            await RetractAsync(writeStamp, last, onStampFailure);
            throw;
        }
        return true;
    }

    private static async Task RetractAsync(Func<DateTime?, CancellationToken, Task> writeStamp, DateTime? previous,
        Action<Exception> onStampFailure)
    {
        try
        {
            // not cancellable
            await writeStamp(previous, CancellationToken.None);
        }
        catch (Exception ex)
        {
            onStampFailure(ex);
        }
    }

    /// <summary>Hosted loop: staggered start, hourly checks, bounded retries.</summary>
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

        var state = new LoopState();
        while (!stoppingToken.IsCancellationRequested)
        {
            var wait = RetryAfterFailure;
            try
            {
                using var scope = scopeFactory.CreateScope();
                var factory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>();
                DateTime? stored = null;
                var now = DateTime.UtcNow;
                var ran = await TickAsync(now, berlinTimeOfDay, runWithoutStamp,
                    async ct => stored = await ReadStampAsync(factory, name, ct),
                    (at, ct) => WriteStampAsync(factory, name, at, ct), ct => job(scope.ServiceProvider, ct),
                    ex => logger.LogError("Daily job {Job} stamp not restored ({Error}).", name, ex.GetType().Name),
                    stoppingToken);
                (state, wait) = AfterCheck(now, berlinTimeOfDay, ran ? now : stored);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                var count = state.Failures + 1;
                (state, wait) = AfterFailure(state, DateTime.UtcNow, berlinTimeOfDay);
                logger.LogError(ex, "Daily job {Job} failed ({Count}).", name, count);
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

    /// <summary>Upserts the stamp without an audit row; null removes it.</summary>
    public static async Task WriteStampAsync(IDbContextFactory<AppDbContext> factory, string name, DateTime? atUtc,
        CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var key = SystemSettingKeys.DailyJobLastRunPrefix + name;
        if (atUtc is null)
        {
            await db.SystemSettings.Where(s => s.Key == key).ExecuteDeleteAsync(cancellationToken);
            return;
        }
        var value = atUtc.Value.ToString("o", CultureInfo.InvariantCulture);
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
