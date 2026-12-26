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
    public const string Nameless = "Eine Position hat eine Menge, aber keinen Gegenstand. Bitte ergänzen oder entfernen.";
    public const string NothingFound = "Auf dem Bild war kein Inventar zu erkennen.";

    private const string Twice = "Dieses Inventar kommt doppelt vor, übernimm es nur einmal.";
    private const string SamePlate = "Dieses Kennzeichen kommt mehrfach vor, übernimm nur den aktuellen Stand.";

    /// <summary>Title starts that belong to a vehicle.</summary>
    private static readonly string[] VehicleParts = ["Kofferraum", "Handschuhfach"];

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
            ? new InventoryScanResult(inventories.Select(i => MarkRepeated(i, inventories)).ToList())
            : throw new InvalidOperationException(NothingFound);
    }

    /// <summary>Warns on an inventory or a trunk the same read returned a second time.</summary>
    private static ScannedInventory MarkRepeated(ScannedInventory inventory, List<ScannedInventory> all)
        => HasTwin(inventory, all) ? inventory with { Warnings = [.. inventory.Warnings, Twice] }
            : SharesPlate(inventory, all) ? inventory with { Warnings = [.. inventory.Warnings, SamePlate] }
            : inventory;

    private static bool HasTwin(ScannedInventory inventory, List<ScannedInventory> all)
        => inventory.Items.Count > 0 && all.Any(other => !ReferenceEquals(other, inventory)
            && string.Equals(other.Title, inventory.Title, StringComparison.OrdinalIgnoreCase)
            && Counted(other).SequenceEqual(Counted(inventory)));

    /// <summary>Whether the read holds the same part of the same vehicle again.</summary>
    private static bool SharesPlate(ScannedInventory inventory, IReadOnlyList<ScannedInventory> all)
        => PlateKey(inventory.LicensePlate) is { Length: > 0 } key
            && all.Count(other => PlateKey(other.LicensePlate) == key
                && VehiclePart(other.Title) == VehiclePart(inventory.Title)) > 1;

    private static string? VehiclePart(string? title)
        => VehicleParts.FirstOrDefault(part => title?.Trim().StartsWith(part, StringComparison.OrdinalIgnoreCase) == true);

    private static IEnumerable<(string Name, string? ItemId, int Quantity)> Counted(ScannedInventory inventory)
        => inventory.Items.Select(i => (i.Name, i.ItemId, i.Quantity));

    /// <summary>The text in the last brackets of a vehicle's title; a person's name there is no plate.</summary>
    public static string? PlateFrom(string? title)
    {
        if (title is null || VehiclePart(title) is null)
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

    /// <summary>Whole number in German notation.</summary>
    public static string Number(int value) => value.ToString("N0", German);

    /// <summary>What was read, next to what the picture shows.</summary>
    public static string CountText(ScannedInventory inventory)
        => inventory.ShownCount is { } shown
            ? $"{Number(inventory.Total)} gelesen, {Number(shown)} angezeigt"
            : $"{Number(inventory.Total)} gelesen";

    /// <summary>Money on the picture as a sentence, or null without any.</summary>
    public static string? MoneyText(ScannedInventory inventory)
        => (inventory.Cash > 0, inventory.BlackMoney > 0) switch
        {
            (true, true) => $"Im Bild: {Money.Format(inventory.Cash)} Bargeld und {Money.Format(inventory.BlackMoney)} Schwarzgeld.",
            (true, false) => $"Im Bild: {Money.Format(inventory.Cash)} Bargeld.",
            (false, true) => $"Im Bild: {Money.Format(inventory.BlackMoney)} Schwarzgeld.",
            _ => null,
        };

    /// <summary>Whether there is anything to take over.</summary>
    public static bool HasContent(ScannedInventory inventory)
        => inventory.Items.Count > 0 || inventory.Cash > 0 || inventory.BlackMoney > 0;

    /// <summary>Positions selected right after a read; unchecked ones wait for the agent.</summary>
    public static List<int> Preselect(IReadOnlyList<ScannedInventory> inventories, bool single)
    {
        if (inventories.Count == 1)
        {
            return [0];
        }
        return single
            ? []
            : Enumerable.Range(0, inventories.Count)
                .Where(i => inventories[i].Verified && inventories[i].LicensePlate is not null
                    && !SharesPlate(inventories[i], inventories))
                .ToList();
    }

    /// <summary>What stays open after a take-over: untaken inventories with something in them.</summary>
    public static List<ScannedInventory> Remaining(IReadOnlyList<ScannedInventory> inventories, IReadOnlyCollection<int> taken, bool single)
        => single ? [] : inventories.Where((inventory, i) => !taken.Contains(i) && HasContent(inventory)).ToList();

    /// <summary>How many inventories still wait for the agent.</summary>
    public static string RemainingText(int count)
        => count == 1 ? "1 Inventar ist noch nicht übernommen." : $"{Number(count)} Inventare sind noch nicht übernommen.";

    /// <summary>Stored pictures to read: the choice so far, plus new unread ones while there is room.</summary>
    public static List<string> ChooseImages(IReadOnlyCollection<string> chosen, IReadOnlyCollection<string> known,
        IEnumerable<(string Key, bool AlreadyRead)> images)
    {
        var all = images.ToList();
        var kept = all.Select(i => i.Key).Where(key => chosen.Contains(key));
        var fresh = all.Where(i => !i.AlreadyRead && !known.Contains(i.Key)).Select(i => i.Key);
        return kept.Concat(fresh).Distinct().Take(MaxImages).ToList();
    }

    /// <summary>Whether the message was written for the agent; own refusals wrap nothing, the database does.</summary>
    public static bool IsRefusal(Exception error)
        => error is UnauthorizedAccessException
            or (InvalidOperationException { InnerException: null } and not ObjectDisposedException);

    /// <summary>Own refusals as they are, anything else the fixed sentence.</summary>
    public static string ErrorText(Exception error) => IsRefusal(error) ? error.Message : Unusable;

    /// <summary>A position nobody has touched yet: no item and still one piece.</summary>
    public static bool IsBlank(EvidenceLineInput line) => HasNoItem(line) && line.Quantity == 1;

    private static bool HasNoItem(EvidenceLineInput line)
        => string.IsNullOrWhiteSpace(line.ItemId) && string.IsNullOrWhiteSpace(line.ItemName);

    /// <summary>Refuses a counted position without an item, which would otherwise get lost.</summary>
    public static void RequireNamed(IEnumerable<EvidenceLineInput> lines)
    {
        if (lines.Any(l => HasNoItem(l) && !IsBlank(l)))
        {
            throw new InvalidOperationException(Nameless);
        }
    }

    /// <summary>A changed name lets go of the item the position was linked to.</summary>
    public static void Rename(EvidenceLineInput line, string? name)
    {
        if (!string.Equals(line.ItemName.Trim(), name?.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            line.ItemId = null;
        }
        line.ItemName = name ?? string.Empty;
    }

    /// <summary>Read items as positions; lines that stay remain the same objects. Refuses before changing any.</summary>
    public static List<EvidenceLineInput> Merge(IReadOnlyCollection<EvidenceLineInput> existing, IEnumerable<ScannedItem> items, bool replace)
    {
        if (!replace)
        {
            RequireNamed(existing);
        }
        List<EvidenceLineInput> lines = replace ? [] : existing.Where(l => !IsBlank(l)).ToList();
        var sums = lines.ToDictionary(l => l, l => (long)l.Quantity);
        foreach (var item in items)
        {
            var line = lines.FirstOrDefault(l => IsSame(l, item));
            if (line is null)
            {
                line = new EvidenceLineInput { ItemId = item.ItemId, ItemName = item.Name };
                lines.Add(line);
                sums[line] = 0;
            }
            sums[line] += item.Quantity;
            if (sums[line] > MaxQuantity)
            {
                throw new InvalidOperationException(
                    $"Die Menge von „{line.ItemName.Trim()}“ wird zu groß. Mehr als {Number(MaxQuantity)} gehen nicht.");
            }
        }
        foreach (var line in lines)
        {
            line.Quantity = (int)sums[line];
        }
        return lines;
    }

    /// <summary>Same name, and not two different catalog items.</summary>
    private static bool IsSame(EvidenceLineInput line, ScannedItem item)
        => string.Equals((line.ItemName ?? string.Empty).Trim(), item.Name.Trim(), StringComparison.OrdinalIgnoreCase)
            && (string.IsNullOrWhiteSpace(line.ItemId) || item.ItemId is null || line.ItemId == item.ItemId);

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
