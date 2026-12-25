using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Llm;

namespace NOOSE_Website.Services;

/// <summary>Whether a question rides on Claude for free; one monthly spend counter for everyone.</summary>
public interface IClaudeGiftService
{
    /// <summary>True while the month's Claude spend is below the actor's limit; read-only sessions never.</summary>
    Task<bool> IsGiftedAsync(ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    Task<ClaudeGiftState> GetStateAsync(CancellationToken cancellationToken = default);

    /// <summary>Always fresh, for the settings panel.</summary>
    Task<ClaudeGiftSettings> GetEditableAsync(CancellationToken cancellationToken = default);

    Task SaveAsync(ClaudeGiftSettings settings, ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Drops the cached spend after a gifted answer was booked.</summary>
    void Invalidate();
}

/// <inheritdoc cref="IClaudeGiftService" />
public class ClaudeGiftService(
    IDbContextFactory<AppDbContext> dbFactory,
    IMemoryCache cache,
    IOptions<LlmOptions> options) : IClaudeGiftService
{
    public const string SettingKey = "KiClaudeGeschenk";
    public const string ProviderName = "Claude";
    public const string AuditType = "ClaudeGiftSettings";
    private const string CacheKey = "ki:claude-geschenk";
    private static readonly TimeSpan CacheDuration = TimeSpan.FromSeconds(30);

    private readonly LlmOptions _o = options.Value;

    public async Task<bool> IsGiftedAsync(ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        // unlogged spend otherwise
        if (!_o.IsConfiguredFor(LlmProvider.Claude) || actor.IsOnlyReader() || actor.IsDemo())
        {
            return false;
        }
        var state = await GetStateAsync(cancellationToken);
        return state.IsOpenFor(actor.IsBoard());
    }

    public async Task<ClaudeGiftState> GetStateAsync(CancellationToken cancellationToken = default)
    {
        var configured = _o.IsConfiguredFor(LlmProvider.Claude);
        if (cache.TryGetValue(CacheKey, out ClaudeGiftState? cached) && cached is not null)
        {
            return cached with { Configured = configured };
        }
        var settings = await LoadAsync(cancellationToken);
        decimal spent;
        try
        {
            spent = await SpentThisMonthAsync(cancellationToken);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            // unknown: no gift
            return new ClaudeGiftState(settings, decimal.MaxValue, configured);
        }
        var state = new ClaudeGiftState(settings, spent, configured);
        cache.Set(CacheKey, state, CacheDuration);
        return state;
    }

    public Task<ClaudeGiftSettings> GetEditableAsync(CancellationToken cancellationToken = default)
        => LoadAsync(cancellationToken);

    public void Invalidate() => cache.Remove(CacheKey);

    /// <summary>Start of the running Berlin month in UTC.</summary>
    public static DateTime MonthStartUtc(DateTime nowLocal)
        => new DateTime(nowLocal.Year, nowLocal.Month, 1, 0, 0, 0, DateTimeKind.Local).ToUniversalTime();

    private async Task<decimal> SpentThisMonthAsync(CancellationToken cancellationToken)
    {
        var from = MonthStartUtc(DateTime.Now);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.LlmRequests.AsNoTracking()
            // scans: own budget
            .Where(x => x.CreatedAt >= from && x.Provider == ProviderName && x.Feature != LlmFeature.InventoryScan)
            .SumAsync(x => (decimal?)x.CostUsd, cancellationToken) ?? 0m;
    }

    private async Task<ClaudeGiftSettings> LoadAsync(CancellationToken cancellationToken)
    {
        string? raw;
        try
        {
            await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
            raw = (await db.SystemSettings.AsNoTracking()
                .FirstOrDefaultAsync(e => e.Key == SettingKey, cancellationToken))?.Value;
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return new ClaudeGiftSettings { Enabled = false };
        }
        if (string.IsNullOrWhiteSpace(raw))
        {
            return new ClaudeGiftSettings();
        }
        try
        {
            return JsonSerializer.Deserialize<ClaudeGiftSettings>(raw) ?? new ClaudeGiftSettings();
        }
        catch (JsonException)
        {
            return new ClaudeGiftSettings { Enabled = false };
        }
    }

    public async Task SaveAsync(ClaudeGiftSettings settings, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireAiOwner(actor);
        Permission.RequireWriteAccess(actor);
        Validate(settings);

        var json = JsonSerializer.Serialize(settings);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        // amounts stay unaudited
        var updated = await db.SystemSettings.Where(e => e.Key == SettingKey)
            .ExecuteUpdateAsync(u => u.SetProperty(e => e.Value, json), cancellationToken);
        if (updated == 0)
        {
            db.SystemSettings.Add(new SystemSetting { Key = SettingKey, Value = json });
        }
        db.AuditLogs.Add(ManualAudit.Row(AuditType, "global", AuditAction.Modified, actor,
            ManualAudit.Change("Claude-Geschenk", null, settings.Enabled ? "an" : "aus")));
        await db.SaveChangesAsync(cancellationToken);
        Invalidate();
    }

    public static void Validate(ClaudeGiftSettings settings)
    {
        if (settings.MonthlyUsd is < 0 or > ClaudeGiftSettings.MaxMonthlyUsd
            || settings.BoardMonthlyUsd is < 0 or > ClaudeGiftSettings.MaxMonthlyUsd)
        {
            throw new InvalidOperationException(
                $"Die Monatsgrenzen müssen zwischen 0 und {ClaudeGiftSettings.MaxMonthlyUsd:0} $ liegen.");
        }
        if (settings.BoardMonthlyUsd < settings.MonthlyUsd)
        {
            throw new InvalidOperationException("Die Grenze für das Board darf nicht unter der allgemeinen liegen.");
        }
    }
}
