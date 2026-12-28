using System.Text.Json;
using NOOSE_Website.Components.Common.Shared;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Evidence;

/// <summary>One category as a shelf of the room.</summary>
/// <param name="Key">Address value, <see cref="EvidenceStock.NoCategoryKey"/> without a category.</param>
/// <param name="Items">Every item from A to Z; the first ones have a place.</param>
/// <param name="Bays">Cabinets standing side by side.</param>
public sealed record VaultShelf(string Key, string Name, IReadOnlyList<EvidenceItemDisplay> Items, int Bays)
{
    /// <summary>Items without a place of their own; the list beside the picture still names them.</summary>
    public int More => Math.Max(0, Items.Count - Bays * EvidenceVault.Places);
}

/// <summary>Where one stands in the room, as the address carries it.</summary>
public sealed record VaultSpot(string? Shelf = null, string? Item = null, string? Search = null, bool ShowZero = false);

/// <summary>The evidence store as a room: which shelf holds what. Same rows as the list, nothing added.</summary>
public static class EvidenceVault
{
    /// <summary>Compartments of a full cabinet; kammer-raum.js counts with the same number.</summary>
    public const int Places = 20;

    /// <summary>Cabinets one category gets at most.</summary>
    public const int MostBays = 4;

    public const string ViewKey = "ansicht";
    public const string RoomView = "raum";
    public const string ListView = "liste";
    public const string ShelfKey = "regal";
    public const string ItemKey = "gegenstand";

    /// <summary>
    /// True for the room, false for the list, null while the screen is not known. The address wins, then the agent's
    /// own choice; a phone starts with the list.
    /// </summary>
    public static bool? ShowsRoom(string? asked, bool atPlace, bool keepsList, bool? phone)
        => asked switch
        {
            ListView => false,
            RoomView => true,
            _ when atPlace => true,
            _ when keepsList => false,
            _ => !phone,
        };

    /// <summary>One shelf per category that holds something, from A to Z, items without a category last.</summary>
    public static IReadOnlyList<VaultShelf> Arrange(IEnumerable<EvidenceItemDisplay> rows, bool showZero)
    {
        var comparer = StringComparer.CurrentCultureIgnoreCase;
        var filter = new EvidenceStockFilter(ShowZero: showZero);
        return rows.Where(r => EvidenceStock.Matches(r, filter, null))
            // the database does not tell upper from lower case either
            .GroupBy(r => string.IsNullOrWhiteSpace(r.Item.Category) ? EvidenceCategories.None : r.Item.Category.Trim(),
                StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                // of two spellings always the same one
                var category = g.Select(r => r.Item.Category?.Trim() ?? EvidenceCategories.None).Min(StringComparer.Ordinal)!;
                var items = g.OrderBy(r => r.Item.Name, comparer).ThenBy(r => r.Item.Id, StringComparer.Ordinal).ToList();
                return new VaultShelf(EvidenceStock.CategoryKey(category)!, EvidenceCategories.Label(category), items,
                    Math.Min(MostBays, (items.Count + Places - 1) / Places));
            })
            .OrderBy(s => s.Key == EvidenceStock.NoCategoryKey).ThenBy(s => s.Name, comparer).ToList();
    }

    public static VaultShelf? Find(IReadOnlyList<VaultShelf> shelves, string? key)
        => string.IsNullOrEmpty(key) ? null : shelves.FirstOrDefault(s => string.Equals(s.Key, key, StringComparison.OrdinalIgnoreCase));

    public static VaultShelf? ShelfOf(IReadOnlyList<VaultShelf> shelves, string itemId)
        => shelves.FirstOrDefault(s => s.Items.Any(i => i.Item.Id == itemId));

    /// <summary>What a search finds, shelf by shelf.</summary>
    public static IReadOnlyList<EvidenceItemDisplay> Hits(IReadOnlyList<VaultShelf> shelves, string search)
        => shelves.SelectMany(s => s.Items).Where(r => EvidenceStock.Matches(r, new(ShowZero: true), search)).ToList();

    /// <summary>The drawing: shelves with id, name, symbol and stock of each thing that has a place.</summary>
    public static string Drawing(IReadOnlyList<VaultShelf> shelves)
        => JsonSerializer.Serialize(new
        {
            regale = shelves.Select(s => new
            {
                k = s.Key, n = s.Name, z = s.Items.Count, f = s.Bays, mehr = s.More,
                d = s.Items.Take(s.Bays * Places).Select(Thing),
            }),
        });

    /// <summary>What is open, and which things a search found.</summary>
    public static string State(VaultShelf? shelf, EvidenceItemDisplay? item, IReadOnlyList<EvidenceItemDisplay>? hits)
        => JsonSerializer.Serialize(new
        {
            regal = shelf?.Key,
            ding = item?.Item.Id,
            // one that found no place comes along by itself
            extra = item is null ? null : Thing(item),
            treffer = hits?.Select(h => h.Item.Id),
        });

    private static object[] Thing(EvidenceItemDisplay row)
        => [row.Item.Id, row.Item.Name, EvidenceSymbols.Of(row.Item.Name, row.Item.Category), row.OnHand];

    /// <summary>The address of a place; the room says its name, else a phone would show the list.</summary>
    public static string Address(VaultSpot at)
        => QueryState.BuildRoute(EvidenceRoomSections.Address,
            (ViewKey, at.Shelf is null && at.Item is null ? RoomView : null), (ShelfKey, at.Shelf), (ItemKey, at.Item),
            ("q", at.Search), ("leere", at.ShowZero ? "1" : null));

    /// <summary>The list with the same search.</summary>
    public static string ListAddress(VaultSpot at)
        => QueryState.BuildRoute(EvidenceRoomSections.Address,
            (ViewKey, ListView), ("q", at.Search), ("kategorie", at.Shelf), ("leere", at.ShowZero ? "1" : null));

    public static string Amount(EvidenceItemDisplay row) => row.OnHand == 0 ? "leer" : $"{row.OnHand}";

    public static string Sentence(VaultShelf shelf)
    {
        var pieces = shelf.Items.Where(i => i.OnHand > 0).Sum(i => i.OnHand);
        return $"{pieces} Stück in {(shelf.Items.Count == 1 ? "einer Sorte" : $"{shelf.Items.Count} Sorten")}.";
    }

    public static string Found(int hits) => hits switch
    {
        0 => "Dazu liegt nichts in der Kammer.",
        1 => "Ein Gegenstand passt dazu.",
        _ => $"{hits} Gegenstände passen dazu.",
    };
}
