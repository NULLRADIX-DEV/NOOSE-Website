using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Evidence;

/// <summary>Filters of the stock list; a null category means every one.</summary>
public sealed record EvidenceStockFilter(string? Category = null, bool ShowZero = false);

/// <summary>Filters, orders and rows of the stock list.</summary>
public static class EvidenceStock
{
    public const string DefaultOrder = "name";

    /// <summary>Address value of "Ohne Kategorie", which is the empty string in the service.</summary>
    public const string NoCategoryKey = "-";

    public static IReadOnlyList<FilterPreset<EvidenceStockFilter>> Presets { get; } =
    [
        new("vorraetig", "Vorrätig", new()),
        new("alle", "Auch leere", new(ShowZero: true)),
    ];

    public static IReadOnlyList<ListPreset> Orders { get; } =
    [
        new(DefaultOrder, "Von A bis Z"),
        new("menge", "Die meisten zuerst"),
        new("kategorie", "Nach Kategorie"),
    ];

    public static string KnownOrder(string? key) => Orders.Any(o => o.Key == key) ? key! : DefaultOrder;

    public static string? CategoryKey(string? category)
        => category is null ? null : EvidenceCategories.IsNone(category) ? NoCategoryKey : category;

    public static string? CategoryOf(string? key)
        => string.IsNullOrWhiteSpace(key) ? null : key == NoCategoryKey ? EvidenceCategories.None : key;

    /// <summary>Empty stock hides unless asked for; a negative one always shows.</summary>
    public static bool Matches(EvidenceItemDisplay row, EvidenceStockFilter filter, string? search)
        => (filter.ShowZero || row.OnHand != 0)
            && (filter.Category is null || EvidenceCategories.Matches(row.Item.Category, filter.Category))
            && (string.IsNullOrWhiteSpace(search)
                || row.Item.Name.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase));

    public static IReadOnlyList<EvidenceItemDisplay> Ordered(IEnumerable<EvidenceItemDisplay> rows, string order)
    {
        var comparer = StringComparer.CurrentCultureIgnoreCase;
        return (KnownOrder(order) switch
        {
            "menge" => rows.OrderByDescending(r => r.OnHand).ThenBy(r => r.Item.Name, comparer),
            "kategorie" => rows.OrderBy(r => string.IsNullOrWhiteSpace(r.Item.Category))
                .ThenBy(r => r.Item.Category, comparer).ThenBy(r => r.Item.Name, comparer),
            _ => rows.OrderBy(r => r.Item.Name, comparer),
        }).ToList();
    }

    /// <summary>One sentence on what the room holds.</summary>
    public static string Sentence(IReadOnlyList<EvidenceItemDisplay> rows)
    {
        var held = rows.Where(r => r.OnHand > 0).ToList();
        var negative = rows.Count(r => r.OnHand < 0);
        var stock = held.Count == 0
            ? "Die Kammer ist leer."
            : $"{held.Sum(r => r.OnHand)} Stück in {(held.Count == 1 ? "einer Sorte" : $"{held.Count} Sorten")} liegen in der Kammer.";
        return negative == 0 ? stock : $"{stock} Bei {negative} stimmt der Bestand nicht (unter null).";
    }

    public static RowView View(EvidenceItemDisplay row)
    {
        var category = string.IsNullOrWhiteSpace(row.Item.Category) ? "Ohne Kategorie" : row.Item.Category;
        var description = RecordEntries.Plain(row.Item.Description, 160);
        var scene = row.HasImage
            ? Scenes.Scenes.Photo(EvidenceRoomSections.ImageAddress(row.Item.Id), row.Item.Name)
            : Scenes.Scenes.Figure("kiste");
        var status = row.OnHand < 0 ? "Bestand unter null" : row.OnHand == 0 ? "Leer" : null;
        return new RowView(row.Item.Id, EvidenceRoomSections.ItemAddress(row.Item.Id), row.Item.Name, null, category,
            new LevelView($"{row.OnHand} Stück", 0, 0), status, row.OnHand < 0, null, scene,
            new PreviewView(description, null, [("Bestand", $"{row.OnHand} Stück"), ("Kategorie", category)]));
    }
}
