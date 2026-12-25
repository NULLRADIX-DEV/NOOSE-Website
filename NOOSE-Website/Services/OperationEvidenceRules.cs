using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Operations;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Evidence;

namespace NOOSE_Website.Services;

/// <summary>Shared rules of evidence protocols: row lock, item list and money limits.</summary>
public static class OperationEvidenceRules
{
    /// <summary>Shown instead of a person the viewer may not open.</summary>
    public const string HiddenPerson = "nicht einsehbar";

    public const string Locked = "Items und Geld sind nach dem Einlagern gesperrt.";

    public const string Changed = "Das Protokoll wurde inzwischen geändert. Bitte neu laden.";

    public const string PictureGone = "Dieses Bild gibt es nicht mehr.";

    /// <summary>Highest amount of one kind of money, in whole dollars.</summary>
    public const long MaxMoney = 1_000_000_000_000;

    private const int MaxItemName = 200;

    /// <summary>Takes the row lock of a protocol; has to be the first statement of a transaction.</summary>
    internal static Task LockAsync(AppDbContext db, string protocolId, CancellationToken cancellationToken)
        => db.OperationEvidenceProtocols.IgnoreQueryFilters().Where(p => p.Id == protocolId)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.Number, p => p.Number), cancellationToken);

    /// <summary>Everything a deposit draft is made of; its person is visible to the actor.</summary>
    internal sealed record Storable(OperationEvidenceProtocol Protocol, List<ScannedItem> Items, bool Restricted)
    {
        /// <summary>Fingerprint of the protocol and of the operation's restriction.</summary>
        internal string DraftVersion => $"{Version(Protocol, personHidden: false, Items)}-{(Restricted ? 1 : 0)}";
    }

    /// <summary>Reserves a protocol for one deposit; has to be the first call inside a transaction.</summary>
    internal static async Task ClaimAsync(AppDbContext db, string protocolId, string? draftVersion, ClaimsPrincipal actor,
        CancellationToken cancellationToken)
    {
        OperationEvidenceService.RequireWriter(actor);
        await LockAsync(db, protocolId, cancellationToken);
        var stored = await RequireStorableAsync(db, protocolId, actor, cancellationToken);
        if (draftVersion != stored.DraftVersion)
        {
            throw new InvalidOperationException(Changed);
        }
    }

    /// <summary>The protocol, if the actor may deposit it now; missing and invisible give the same message.</summary>
    internal static async Task<Storable> RequireStorableAsync(AppDbContext db, string protocolId, ClaimsPrincipal actor,
        CancellationToken cancellationToken)
    {
        var viewer = ViewerScope.From(actor);
        var protocol = await db.OperationEvidenceProtocols.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == protocolId, cancellationToken) ?? throw OperationEvidenceService.NotFound();
        var gate = await OperationEvidenceService.GateAsync(db, protocol.OperationId, viewer, cancellationToken)
            ?? throw OperationEvidenceService.NotFound();
        if (gate.IsArchived)
        {
            throw new InvalidOperationException(OperationEvidenceService.Archived);
        }
        if (await LiveEntryAsync(db, protocolId, null, cancellationToken) is { } caseNumber)
        {
            throw new InvalidOperationException($"Dieses Protokoll ist schon eingelagert ({caseNumber}).");
        }
        if (protocol.PersonId is { } personId
            && (await RecordVisibility.HiddenRefsAsync(db, [(nameof(Person), personId)], viewer, cancellationToken)).Count > 0)
        {
            throw new InvalidOperationException("Einlagern muss jemand mit Zugriff auf die Personenakte.");
        }
        return new Storable(protocol, await ItemsAsync(db, protocol.Id, cancellationToken),
            DocumentClassificationRules.IsRestricted(gate.Level));
    }

    /// <summary>Items of a protocol in their order.</summary>
    internal static Task<List<ScannedItem>> ItemsAsync(AppDbContext db, string protocolId, CancellationToken cancellationToken)
        => db.OperationEvidenceLines.AsNoTracking()
            .Where(l => l.ProtocolId == protocolId)
            .OrderBy(l => l.Sort).ThenBy(l => l.CreatedAt)
            .Select(l => new ScannedItem(l.Name, l.ItemId, l.Quantity, null))
            .ToListAsync(cancellationToken);

    /// <summary>Case number of a live entry of this protocol, apart from the given one.</summary>
    internal static Task<string?> LiveEntryAsync(AppDbContext db, string protocolId, string? exceptEntryId, CancellationToken cancellationToken)
        => db.EvidenceEntries.Where(e => e.ProtocolId == protocolId && (exceptEntryId == null || e.Id != exceptEntryId))
            .Select(e => e.CaseNumber).FirstOrDefaultAsync(cancellationToken);

    /// <summary>Fingerprint of fields and items; of a hidden person only that there is one.</summary>
    internal static string Version(OperationEvidenceProtocol protocol, bool personHidden, IReadOnlyList<ScannedItem> items)
        => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new object?[]
        {
            protocol.Origin, protocol.LicensePlate, protocol.VehicleName,
            personHidden, personHidden ? null : protocol.PersonId, personHidden ? null : protocol.PersonName,
            protocol.SecuredAt.Ticks, protocol.SecuredById, protocol.Notes, protocol.Cash, protocol.BlackMoney, items,
        })));

    /// <summary>Checked positions, each item once; an id stays while its catalog name or stored line fits.</summary>
    internal static List<ScannedItem> AddUp(IEnumerable<EvidenceLineInput> lines, IReadOnlyDictionary<string, string> catalog,
        IReadOnlyCollection<OperationEvidenceLine> stored)
    {
        var positions = lines.ToList();
        InventoryScanRules.RequireNamed(positions);
        var items = new List<ScannedItem>();
        foreach (var line in positions.Where(l => !InventoryScanRules.IsBlank(l)))
        {
            var itemId = line.ItemId.TrimToNull();
            var known = itemId is null ? null : catalog.GetValueOrDefault(itemId);
            var name = line.ItemName.TrimToNull() ?? known?.Trim()
                ?? throw new InvalidOperationException("Jede Position braucht ein Item.");
            if (name.Length > MaxItemName)
            {
                throw new InvalidOperationException($"Ein Item darf höchstens {MaxItemName} Zeichen lang sein.");
            }
            RequireQuantity(name, line.Quantity);

            // stale ids go
            var fits = itemId is not null && ((known is not null && SameName(known, name))
                || stored.Any(l => l.ItemId == itemId && SameName(l.Name, name)));
            var fitting = fits ? itemId : null;
            var at = items.FindIndex(i => SameName(i.Name, name));
            if (at < 0 && fitting is not null)
            {
                at = items.FindIndex(i => i.ItemId == fitting);
            }
            if (at < 0)
            {
                items.Add(new ScannedItem(name, fitting, line.Quantity));
                continue;
            }
            var sum = items[at].Quantity + line.Quantity;
            RequireQuantity(name, sum);
            items[at] = items[at] with { ItemId = items[at].ItemId ?? fitting, Quantity = sum };
        }
        return items;
    }

    /// <summary>Whether the stored lines hold exactly these items and quantities.</summary>
    internal static bool SameItems(IReadOnlyCollection<OperationEvidenceLine> stored, IReadOnlyCollection<ScannedItem> items)
        => stored.Count == items.Count
            && items.All(i => stored.Any(l => SameName(l.Name, i.Name) && l.Quantity == i.Quantity));

    /// <summary>Equal apart from case and outer spaces.</summary>
    internal static bool SameName(string a, string b)
        => string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);

    /// <summary>LIKE pattern that finds every spelling of a plate key, and a few plates more.</summary>
    internal static string PlatePattern(string key)
        => "%" + string.Concat(key.EnumerateRunes().Select(r => r.ToString() is "%" or "_" or "\\" ? $"\\{r}%" : $"{r}%"));

    private static void RequireQuantity(string name, int quantity)
    {
        if (quantity is < 1 or > InventoryScanRules.MaxQuantity)
        {
            throw new InvalidOperationException(
                $"Die Menge von „{name}“ muss zwischen 1 und {InventoryScanRules.Number(InventoryScanRules.MaxQuantity)} liegen.");
        }
    }
}
