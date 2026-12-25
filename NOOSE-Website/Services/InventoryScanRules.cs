using System.Globalization;
using System.Text.Json;
using NOOSE_Website.Models.Evidence;

namespace NOOSE_Website.Services;

/// <summary>Adds up tiles read from screenshots and checks them against the shown totals.</summary>
public static class InventoryScanRules
{
    public const int MaxImages = 5;

    /// <summary>Highest quantity one tile may carry.</summary>
    public const int MaxQuantity = 1_000_000;

    public const string Unusable = "Screenshot konnte nicht gelesen werden, bitte von Hand eintragen.";
    public const string NothingFound = "Auf dem Bild war kein Inventar zu erkennen.";

    private const string Twice = "Dieses Inventar kommt doppelt vor, übernimm es nur einmal.";

    private const int MaxName = 200;
    private const int MaxPlate = 32;
    private const decimal MaxNumber = 1_000_000_000_000m;

    /// <summary>Rounding allowed per tile, and once for the shown total.</summary>
    private const decimal WeightTolerance = 0.05m;

    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    /// <summary>Counted items per inventory; throws a readable refusal without any.</summary>
    public static InventoryScanResult Evaluate(string json, IReadOnlyList<InventoryCatalogItem> catalog, int imageCount)
    {
        List<ScannedInventory> inventories;
        try
        {
            using var document = JsonDocument.Parse(json);
            inventories = document.RootElement.GetProperty("inventare").EnumerateArray()
                .Select(source => Read(source, catalog, imageCount))
                .OfType<ScannedInventory>()
                .ToList();
        }
        // broken or misshapen
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or OverflowException)
        {
            throw new InvalidOperationException(Unusable);
        }
        return inventories.Count > 0
            ? new InventoryScanResult(inventories.Select(i => MarkTwin(i, inventories)).ToList())
            : throw new InvalidOperationException(NothingFound);
    }

    /// <summary>Warns on an inventory the same read returned a second time.</summary>
    private static ScannedInventory MarkTwin(ScannedInventory inventory, List<ScannedInventory> all)
        => inventory.Items.Count > 0 && all.Any(other => !ReferenceEquals(other, inventory)
                && string.Equals(other.Title, inventory.Title, StringComparison.OrdinalIgnoreCase)
                && Counted(other).SequenceEqual(Counted(inventory)))
            ? inventory with { Warnings = [.. inventory.Warnings, Twice] }
            : inventory;

    private static IEnumerable<(string Name, string? ItemId, int Quantity)> Counted(ScannedInventory inventory)
        => inventory.Items.Select(i => (i.Name, i.ItemId, i.Quantity));

    /// <summary>The text in the last brackets of a title.</summary>
    public static string? PlateFrom(string? title)
    {
        if (title is null)
        {
            return null;
        }
        var open = title.LastIndexOf('(');
        var close = open < 0 ? -1 : title.IndexOf(')', open);
        if (close < 0)
        {
            return null;
        }
        var plate = Cut(title[(open + 1)..close].Trim(), MaxPlate);
        return plate.Length == 0 ? null : plate;
    }

    /// <summary>Comparable form of a plate: upper case, no spaces, no hyphens.</summary>
    public static string PlateKey(string? plate)
        => string.Concat((plate ?? string.Empty).Where(c => !char.IsWhiteSpace(c) && c != '-')).ToUpperInvariant();

    private static ScannedInventory? Read(JsonElement source, IReadOnlyList<InventoryCatalogItem> catalog, int imageCount)
    {
        var sums = new Dictionary<string, ScannedItem>(StringComparer.OrdinalIgnoreCase);
        var readAs = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        var tiles = 0;
        var unreadable = 0;
        var weight = 0m;
        var weighed = 0;
        foreach (var tile in source.GetProperty("kacheln").EnumerateArray())
        {
            tiles++;
            if (Number(tile, "gewicht_kg") is { } kg)
            {
                weight += kg;
                weighed++;
            }
            if (Text(tile, "name") is not { } name
                || Whole(tile, "menge") is not { } quantity
                || quantity is < 1 or > MaxQuantity)
            {
                unreadable++;
                continue;
            }

            // suggestion comes second
            var known = Find(catalog, name) ?? Find(catalog, Text(tile, "katalogname"));
            var item = known is null
                ? new ScannedItem(Cut(name, MaxName), null, (int)quantity)
                : new ScannedItem(known.Name, known.Id, (int)quantity);
            var key = known is null ? "name:" + item.Name : "id:" + known.Id;
            sums[key] = sums.TryGetValue(key, out var seen)
                ? seen with { Quantity = checked(seen.Quantity + item.Quantity) }
                : item;
            if (known is not null && !string.Equals(known.Name.Trim(), name, StringComparison.OrdinalIgnoreCase))
            {
                if (!readAs.TryGetValue(key, out var names))
                {
                    readAs[key] = names = [];
                }
                var read = Cut(name, MaxName);
                if (!names.Contains(read, StringComparer.OrdinalIgnoreCase))
                {
                    names.Add(read);
                }
            }
        }

        var cash = Whole(source, "bargeld") ?? 0;
        var blackMoney = Whole(source, "schwarzgeld") ?? 0;
        int? shownCount = Whole(source, "gesamtzahl") is { } count and <= int.MaxValue ? (int)count : null;
        if (tiles == 0 && cash == 0 && blackMoney == 0 && (shownCount ?? 0) == 0)
        {
            return null;
        }

        var items = sums
            .Select(s => readAs.TryGetValue(s.Key, out var names) ? s.Value with { ReadAs = string.Join(", ", names) } : s.Value)
            .OrderByDescending(i => i.Quantity)
            .ThenBy(i => i.Name, StringComparer.Create(German, ignoreCase: true))
            .ToList();
        var total = items.Sum(i => i.Quantity);
        var shownWeight = Number(source, "gesamtgewicht_kg");

        var warnings = new List<string>();
        if (unreadable > 0)
        {
            warnings.Add(unreadable == 1
                ? "1 Kachel war nicht lesbar und fehlt in der Liste."
                : string.Create(German, $"{unreadable:N0} Kacheln waren nicht lesbar und fehlen in der Liste."));
        }
        if (shownCount is null)
        {
            warnings.Add("Keine Gesamtzahl zu sehen, also ohne Kontrollsumme.");
            if (imageCount > 1)
            {
                warnings.Add("Mehrere Bilder ohne Gesamtzahl: Gegenstände können doppelt gezählt sein.");
            }
        }
        else if (shownCount != total)
        {
            warnings.Add(string.Create(German, $"Summe passt nicht: {total:N0} gelesen, {shownCount:N0} angezeigt."));
        }
        if (tiles > 0 && weighed == tiles && shownWeight is { } shown
            && Math.Abs(shown - weight) > WeightTolerance * (tiles + 1))
        {
            warnings.Add(string.Create(German, $"Gewicht passt nicht: {weight:#,0.##} kg gelesen, {shown:#,0.##} kg angezeigt."));
        }

        var title = Text(source, "titel");
        return new ScannedInventory(title is null ? null : Cut(title, MaxName), PlateFrom(title), items,
            shownCount, shownWeight, weight, cash, blackMoney, unreadable, warnings);
    }

    /// <summary>Catalog entry of that name; the exact spelling wins.</summary>
    private static InventoryCatalogItem? Find(IReadOnlyList<InventoryCatalogItem> catalog, string? name)
        => name is null
            ? null
            : catalog.FirstOrDefault(i => string.Equals(i.Name.Trim(), name, StringComparison.Ordinal))
                ?? catalog.FirstOrDefault(i => string.Equals(i.Name.Trim(), name, StringComparison.OrdinalIgnoreCase));

    private static string Cut(string text, int max) => text.Length <= max ? text : text[..max].TrimEnd();

    private static string? Text(JsonElement source, string name)
    {
        var text = source.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()?.Trim()
            : null;
        return string.IsNullOrEmpty(text) ? null : text;
    }

    private static decimal? Number(JsonElement source, string name)
    {
        if (source.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number
            && value.TryGetDecimal(out var number) && number >= 0 && number <= MaxNumber)
        {
            return number;
        }
        return null;
    }

    /// <summary>A whole number, written as 50 or 50.0.</summary>
    private static long? Whole(JsonElement source, string name)
        => Number(source, name) is { } number && number == decimal.Truncate(number) ? (long)number : null;
}
