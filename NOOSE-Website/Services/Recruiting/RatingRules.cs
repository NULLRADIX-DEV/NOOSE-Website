using NOOSE_Website.Models.Recruiting;

namespace NOOSE_Website.Services;

/// <summary>Scale, seed categories, averages and validation of rating sheets.</summary>
public static class RatingRules
{
    public const int Min = 1;
    public const int Max = 10;

    public static IReadOnlyList<RatingCategory> Defaults { get; } =
    [
        new("auftreten", "Auftreten", 0, false),
        new("kommunikation", "Kommunikation", 1, false),
        new("motivation", "Motivation", 2, false),
        new("fachwissen", "Fachwissen", 3, false),
        new("rollenspiel", "Rollenspiel", 4, false),
    ];

    /// <summary>Average every known category that has values; total over the active ones.</summary>
    public static RatingSummary Summarize(IReadOnlyList<IReadOnlyDictionary<string, int>> sheets,
        IReadOnlyList<RatingCategory> categories)
    {
        var scores = new List<RatingCategoryScore>();
        foreach (var category in categories.OrderBy(c => c.Order))
        {
            var values = sheets
                .Where(s => s.ContainsKey(category.Id))
                .Select(s => s[category.Id])
                .ToList();
            if (values.Count > 0)
            {
                scores.Add(new RatingCategoryScore(category.Id, category.Name, category.Archived, values.Average(), values.Count));
            }
        }

        var active = scores.Where(s => !s.Archived).ToList();
        double? total = active.Count == 0
            ? null
            : Math.Round(active.Average(s => s.Average), 1, MidpointRounding.AwayFromZero);
        return new RatingSummary(scores, total, sheets.Count);
    }

    /// <summary>Keep the active categories only and require each of them within the scale.</summary>
    public static IReadOnlyDictionary<string, int> RequireValid(IReadOnlyDictionary<string, int> scores,
        IReadOnlyList<RatingCategory> categories)
    {
        var result = new Dictionary<string, int>();
        foreach (var category in categories.Where(c => !c.Archived))
        {
            if (!scores.TryGetValue(category.Id, out var value))
            {
                throw new InvalidOperationException($"Bitte „{category.Name}“ bewerten.");
            }
            if (value is < Min or > Max)
            {
                throw new InvalidOperationException($"„{category.Name}“ muss zwischen {Min} und {Max} liegen.");
            }
            result[category.Id] = value;
        }
        return result;
    }
}
