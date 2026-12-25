using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Evidence;
using NOOSE_Website.Models.Llm;

namespace NOOSE_Website.Services;

/// <summary>Reads inventory screenshots into counted items; nothing is stored.</summary>
public interface IInventoryScanService
{
    /// <summary>Whether the actor may read a screenshot now; never throws for a role that may not.</summary>
    Task<InventoryScanState> GetStateAsync(ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    /// <summary>One paid read over all pictures together; errors carry a text for the agent.</summary>
    Task<InventoryScanResult> ReadAsync(IReadOnlyList<LlmImage> images, ClaimsPrincipal actor, CancellationToken cancellationToken = default);
}

/// <inheritdoc cref="IInventoryScanService" />
public class InventoryScanService(
    INooseiGateway noosei,
    IInventoryScanBudget budget,
    IDbContextFactory<AppDbContext> dbFactory,
    ILogger<InventoryScanService> logger) : IInventoryScanService
{
    private const int TurnSeconds = 120;

    public async Task<InventoryScanState> GetStateAsync(ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        try
        {
            RequireUse(actor);
        }
        catch (UnauthorizedAccessException ex)
        {
            return new InventoryScanState(false, ex.Message);
        }
        return await budget.GetStateAsync(actor, cancellationToken);
    }

    public async Task<InventoryScanResult> ReadAsync(
        IReadOnlyList<LlmImage> images, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        RequireUse(actor);
        if (images.Count is < 1 or > InventoryScanRules.MaxImages)
        {
            throw new InvalidOperationException($"Bitte füge 1 bis {InventoryScanRules.MaxImages} Screenshots ein.");
        }

        var catalog = await CatalogAsync(cancellationToken);
        var call = new NooseiCall(
            LlmFeature.InventoryScan,
            [LlmMessage.System(NooseiPrompts.InventoryScan), LlmMessage.User(UserText(catalog, images.Count), images)],
            LoggedPrompt: images.Count == 1 ? "1 Bild" : $"{images.Count} Bilder",
            // also blocks continuations
            ResponseFormat: LlmResponseFormat.ForSchema(NooseiSchemas.InventarName, NooseiSchemas.Inventar),
            LogAnswer: false,
            TurnTimeoutSeconds: TurnSeconds);

        NooseiAnswer answer;
        try
        {
            answer = await noosei.AskAsync(call, actor, cancellationToken);
        }
        // timeout, refused shape
        catch (Exception ex) when (ex is LlmCapabilityException
            || (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            throw new InvalidOperationException(InventoryScanRules.Unusable);
        }

        if (answer.Truncated || string.IsNullOrWhiteSpace(answer.Text))
        {
            throw new InvalidOperationException(InventoryScanRules.Unusable);
        }
        return InventoryScanRules.Evaluate(answer.Text, catalog, images.Count);
    }

    private static void RequireUse(ClaimsPrincipal actor)
    {
        Permission.RequireLlmUse(actor, LlmFeature.InventoryScan);
        Permission.RequireWriteAccess(actor);
    }

    private async Task<List<InventoryCatalogItem>> CatalogAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
            return await db.EvidenceItems.AsNoTracking()
                .OrderBy(i => i.Name)
                .Select(i => new InventoryCatalogItem(i.Id, i.Name))
                .ToListAsync(cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(ex, "Asservaten-Katalog für das Auslesen nicht lesbar");
            throw new InvalidOperationException(
                "Das Auslesen ist gerade nicht verfügbar. Bitte trag die Gegenstände von Hand ein.");
        }
    }

    /// <summary>Catalog names and the picture count, nothing about the case.</summary>
    private static string UserText(IReadOnlyList<InventoryCatalogItem> catalog, int images)
        => "Katalog:\n" + (catalog.Count == 0 ? "(leer)" : string.Join('\n', catalog.Select(i => i.Name)))
            + $"\n\nAnzahl der Bilder: {images}";
}
