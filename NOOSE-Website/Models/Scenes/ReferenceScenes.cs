namespace NOOSE_Website.Models.Scenes;

/// <summary>The picture of the service regulation: a card index. Figures only.</summary>
public static class ReferenceScenes
{
    /// <summary>Cards one index draws.</summary>
    public const int CardLimit = 18;

    /// <summary>One card per section or paragraph; the one being read stands out.</summary>
    /// <param name="open">Places of the cards that still wait for the reader.</param>
    public static Scene Cards(int cards, int current = -1, IEnumerable<int>? open = null)
        => new("statistik", new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["bild"] = "kartei",
            ["karten"] = Math.Clamp(cards, 1, CardLimit),
            // a long index keeps the card in reach
            ["current"] = current < 0 ? -1 : Math.Min(current, Math.Clamp(cards, 1, CardLimit) - 1),
            ["offen"] = (open ?? []).Where(i => i is >= 0 and < CardLimit).ToArray(),
        });
}
