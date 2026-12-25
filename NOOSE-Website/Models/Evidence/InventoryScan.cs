namespace NOOSE_Website.Models.Evidence;

/// <summary>One live catalog item a read name can be matched to.</summary>
public sealed record InventoryCatalogItem(string Id, string Name);

/// <summary>One item added up over its tiles; no id means it is new to the catalog.</summary>
/// <param name="ReadAs">Names on the tiles when only the suggested catalog name led here.</param>
public sealed record ScannedItem(string Name, string? ItemId, int Quantity, string? ReadAs = null);

/// <summary>One inventory read from screenshots, with what the picture itself claims to hold.</summary>
public sealed record ScannedInventory(
    string? Title,
    string? LicensePlate,
    IReadOnlyList<ScannedItem> Items,
    int? ShownCount,
    decimal? ShownWeight,
    decimal ReadWeight,
    long Cash,
    long BlackMoney,
    int Unreadable,
    IReadOnlyList<string> Warnings)
{
    public int Total => Items.Sum(i => i.Quantity);

    /// <summary>Every tile was readable and the shown totals match.</summary>
    public bool Verified => Unreadable == 0 && ShownCount == Total && Warnings.Count == 0;
}

/// <summary>Everything one read found, one entry per inventory.</summary>
public sealed record InventoryScanResult(IReadOnlyList<ScannedInventory> Inventories);
