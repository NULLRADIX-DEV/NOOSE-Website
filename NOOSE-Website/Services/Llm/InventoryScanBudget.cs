using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Llm;

namespace NOOSE_Website.Services;

/// <summary>Own budget for reading inventory screenshots: one monthly spend for everyone, a daily count per agent.</summary>
public interface IInventoryScanBudget
{
    /// <summary>Whether the actor may read a screenshot now; the reason is meant for the agent.</summary>
    Task<InventoryScanState> GetStateAsync(ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>Throws the reason when the actor may not read a screenshot now.</summary>
    Task EnsureAsync(ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    Task<InventoryScanSettings> GetEditableAsync(CancellationToken cancellationToken = default);

    Task SaveAsync(InventoryScanSettings settings, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
}

/// <inheritdoc cref="IInventoryScanBudget" />
public class InventoryScanBudget(
    IDbContextFactory<AppDbContext> dbFactory,
    IOptions<LlmOptions> options) : IInventoryScanBudget
{
    public const string SettingKey = "KiInventarAuslesen";
    public const string AuditType = "InventoryScanSettings";

    /// <summary>Reads one agent may start per Berlin day; failed ones count.</summary>
    public const int DailyScans = 60;

    /// <summary>Assumed price of a read that ended without an answer; it may be billed all the same.</summary>
    public const decimal UnansweredUsd = 0.20m;

    private const string ByHand = "Bitte trag die Gegenstände von Hand ein.";

    private readonly LlmOptions _o = options.Value;

    public async Task<InventoryScanState> GetStateAsync(ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        // unlogged spend otherwise
        if (!actor.MayWrite() || actor.GetAgentId() is not { Length: > 0 } agentId)
        {
            return Closed("FIBI steht in dieser Rolle nicht zur Verfügung.");
        }
        if (!_o.IsConfiguredFor(LlmProvider.Claude))
        {
            return Closed($"Das Auslesen ist noch nicht eingerichtet. {ByHand}");
        }
        var settings = await GetEditableAsync(cancellationToken);
        if (!settings.Enabled)
        {
            return Closed($"Das Auslesen ist zurzeit abgeschaltet. {ByHand}");
        }

        decimal spent;
        int today;
        try
        {
            var now = DateTime.Now;
            var month = ClaudeGiftService.MonthStartUtc(now);
            var day = DayStartUtc(now);
            await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
            var scans = db.LlmRequests.AsNoTracking().Where(x => x.Feature == LlmFeature.InventoryScan);
            var monthly = scans.Where(x => x.CreatedAt >= month);
            spent = await monthly.SumAsync(x => (decimal?)x.CostUsd, cancellationToken) ?? 0m;
            // logged without cost
            spent += UnansweredUsd * await monthly.CountAsync(x => x.CostUsd == 0m
                && (x.FailureKind == LlmFailureKind.Timeout || x.FailureKind == LlmFailureKind.Cancelled), cancellationToken);
            today = await scans.CountAsync(x => x.AgentId == agentId && x.CreatedAt >= day, cancellationToken);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            // unknown: closed
            return Closed($"Das Auslesen ist gerade nicht verfügbar. {ByHand}");
        }

        if (spent >= settings.MonthlyUsd)
        {
            return Closed($"Das Auslesen ist für diesen Monat aufgebraucht. {ByHand}");
        }
        return today >= DailyScans
            ? Closed($"Du hast heute schon {DailyScans}-mal auslesen lassen. Morgen geht es weiter, "
                + "bis dahin trag die Gegenstände bitte von Hand ein.")
            : new InventoryScanState(true, null);
    }

    public async Task EnsureAsync(ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        var state = await GetStateAsync(actor, cancellationToken);
        if (!state.Available)
        {
            throw new InvalidOperationException(state.Reason);
        }
    }

    /// <summary>Start of the running Berlin day in UTC.</summary>
    public static DateTime DayStartUtc(DateTime nowLocal)
        => new DateTime(nowLocal.Year, nowLocal.Month, nowLocal.Day, 0, 0, 0, DateTimeKind.Local).ToUniversalTime();

    private static InventoryScanState Closed(string reason) => new(false, reason);

    public async Task<InventoryScanSettings> GetEditableAsync(CancellationToken cancellationToken = default)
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
            return new InventoryScanSettings { Enabled = false };
        }
        if (string.IsNullOrWhiteSpace(raw))
        {
            return new InventoryScanSettings();
        }
        try
        {
            return JsonSerializer.Deserialize<InventoryScanSettings>(raw) ?? new InventoryScanSettings();
        }
        catch (JsonException)
        {
            return new InventoryScanSettings { Enabled = false };
        }
    }

    public async Task SaveAsync(InventoryScanSettings settings, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireAiOwner(actor);
        Permission.RequireWriteAccess(actor);
        if (settings.MonthlyUsd is < 0 or > InventoryScanSettings.MaxMonthlyUsd)
        {
            throw new InvalidOperationException(
                $"Die Monatsgrenze muss zwischen 0 und {InventoryScanSettings.MaxMonthlyUsd:0} $ liegen.");
        }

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
            ManualAudit.Change("Inventar auslesen", null, settings.Enabled ? "an" : "aus")));
        await db.SaveChangesAsync(cancellationToken);
    }
}
