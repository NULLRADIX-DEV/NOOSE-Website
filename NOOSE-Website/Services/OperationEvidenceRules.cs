using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Operations;
using NOOSE_Website.Models.Evidence;

namespace NOOSE_Website.Services;

/// <summary>Shared rules of evidence protocols: row lock, item list and money limits.</summary>
public static class OperationEvidenceRules
{
    /// <summary>Shown instead of a person the viewer may not open.</summary>
    public const string HiddenPerson = "nicht einsehbar";

    public const string Locked = "Items und Geld sind nach dem Einlagern gesperrt.";

    /// <summary>Highest amount of one kind of money, in whole dollars.</summary>
    public const long MaxMoney = 1_000_000_000_000;

    private const int MaxItemName = 200;

    /// <summary>Takes the row lock of a protocol; has to be the first statement of a transaction.</summary>
    internal static Task LockAsync(AppDbContext db, string protocolId, CancellationToken cancellationToken)
        => db.OperationEvidenceProtocols.IgnoreQueryFilters().Where(p => p.Id == protocolId)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.Number, p => p.Number), cancellationToken);

    /// <summary>Checked positions, each item once; an id stays while its catalog name or stored line fits.</summary>
    internal static List<ScannedItem> AddUp(IEnumerable<EvidenceLineInput> lines, IReadOnlyDictionary<string, string> catalog,
        IReadOnlyCollection<OperationEvidenceLine> stored)
    {
        var items = new List<ScannedItem>();
        foreach (var line in lines.Where(l => !InventoryScanRules.IsBlank(l)))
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
