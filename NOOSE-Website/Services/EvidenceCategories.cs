using MudBlazor;

namespace NOOSE_Website.Services;

/// <summary>Category filter sentinel and display label for evidence items.</summary>
public static class EvidenceCategories
{
    /// <summary>Filter value meaning "no category"; impossible as a real value because catalog values are trimmed non-empty.</summary>
    public const string None = "";

    /// <summary>German label for an item's category.</summary>
    public static string Label(string? category)
        => string.IsNullOrWhiteSpace(category) ? "Ohne Kategorie" : category;

    /// <summary>True when the filter asks for items without a category.</summary>
    public static bool IsNone(string? filter) => filter is { Length: 0 };

    // first match wins
    private static readonly (string[] Stems, string Icon)[] Symbols =
    [
        (["waffe", "munition", "pistole", "gewehr", "messer"], Icons.Material.Filled.GpsFixed),
        (["drog", "betäub", "rausch", "narkot"], Icons.Material.Filled.Science),
        (["medizin", "sanität", "verband", "arznei"], Icons.Material.Filled.MedicalServices),
        (["kommunikation", "funk", "telefon", "handy"], Icons.Material.Filled.PhoneAndroid),
        (["elektronik", "computer", "laptop", "datenträger"], Icons.Material.Filled.Devices),
        (["schutz", "weste", "helm"], Icons.Material.Filled.Shield),
        (["verpflegung", "lebensmittel", "essen", "getränk"], Icons.Material.Filled.Restaurant),
        (["wert", "geld", "schmuck", "bargeld"], Icons.Material.Filled.Diamond),
        (["fahrzeug", "kennzeichen", "auto"], Icons.Material.Filled.DirectionsCar),
        (["werkzeug", "einbruch"], Icons.Material.Filled.Handyman),
        (["dokument", "papier", "ausweis", "akte"], Icons.Material.Filled.Description),
        (["kleidung", "textil"], Icons.Material.Filled.Checkroom),
        (["schlüssel"], Icons.Material.Filled.Key),
    ];

    /// <summary>Symbol for a category, matched by word stem; the box when nothing fits.</summary>
    public static string Icon(string? category)
    {
        if (string.IsNullOrWhiteSpace(category))
        {
            return Icons.Material.Filled.Inventory2;
        }
        var lower = category.ToLowerInvariant();
        foreach (var (stems, icon) in Symbols)
        {
            if (stems.Any(lower.Contains))
            {
                return icon;
            }
        }
        return Icons.Material.Filled.Inventory2;
    }

    /// <summary>In-memory twin of the SQL filter; case-insensitive because MySQL's default collation is.</summary>
    public static bool Matches(string? itemCategory, string? filter)
        => filter is null
           || (IsNone(filter)
               ? string.IsNullOrWhiteSpace(itemCategory)
               : string.Equals(itemCategory, filter, StringComparison.OrdinalIgnoreCase));
}
