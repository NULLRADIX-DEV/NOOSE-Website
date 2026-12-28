namespace NOOSE_Website.Services;

/// <summary>Words and limits of the route categories.</summary>
public static class DrugRouteCategoryRules
{
    public const int MaxNameLength = 40;

    /// <summary>Heading and filter of routes that have none yet.</summary>
    public const string NoCategory = "Ohne Kategorie";

    /// <summary>Filter value for <see cref="NoCategory"/>; ids never look like it.</summary>
    public const string NoneKey = "ohne";

    /// <summary>Trimmed name; throws when it says nothing or too much.</summary>
    public static string RequireName(string? name)
    {
        var text = string.Join(' ', (name ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (text.Length == 0)
        {
            throw new InvalidOperationException("Eine Kategorie braucht einen Namen.");
        }
        if (text.Length > MaxNameLength)
        {
            throw new InvalidOperationException($"Ein Kategoriename darf höchstens {MaxNameLength} Zeichen haben.");
        }
        // the heading of the others
        if (string.Equals(text, NoCategory, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"„{NoCategory}“ steht schon für Routen ohne Kategorie.");
        }
        return text;
    }
}
