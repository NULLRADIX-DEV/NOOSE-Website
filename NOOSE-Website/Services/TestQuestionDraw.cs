namespace NOOSE_Website.Services;

/// <summary>A pool question as the draw sees it.</summary>
/// <param name="Id">Question id.</param>
/// <param name="Category">Pool group; null never matches a rule.</param>
/// <param name="Drawable">False for a choice question without a flagged answer.</param>
public sealed record DrawCandidate(string Id, string? Category, bool Drawable);

/// <summary>One rule of a pool test: draw this many questions of this category, or of all when empty.</summary>
public sealed record DrawRuleSpec(string Category, int Count)
{
    /// <summary>Draws from every question, category or not.</summary>
    public bool IsAny => string.IsNullOrWhiteSpace(Category);
}

/// <summary>Draws one pool attempt, weighted against questions seen before.</summary>
public static class TestQuestionDraw
{
    /// <summary>Upper bound per rule against typos.</summary>
    public const int MaxPerRule = 200;

    /// <summary>Relative chance after <paramref name="seen"/> earlier attempts.</summary>
    public static double Weight(int seen) => 1.0 / ((1 + Math.Max(0, seen)) * (1.0 + Math.Max(0, seen)));

    /// <summary>Same comparison everywhere a category is matched.</summary>
    public static string Normalize(string? category) => (category ?? string.Empty).Trim().ToUpperInvariant();

    /// <summary>How many questions a rule can hand out at most.</summary>
    public static int Available(IEnumerable<DrawCandidate> pool, string? category)
        => string.IsNullOrWhiteSpace(category)
            ? pool.Count(q => q.Drawable)
            : pool.Count(q => q.Drawable && !string.IsNullOrWhiteSpace(q.Category) && Normalize(q.Category) == Normalize(category));

    /// <summary>Question ids in display order: rule by rule, shuffled within a rule.</summary>
    /// <remarks>Category rules go first; an all-questions rule fills up the rest.</remarks>
    public static IReadOnlyList<string> Draw(IEnumerable<DrawCandidate> pool, IEnumerable<DrawRuleSpec> rules,
        IReadOnlyDictionary<string, int> seen, Random random)
    {
        var drawable = pool.Where(q => q.Drawable).ToList();
        var byCategory = drawable
            .Where(q => !string.IsNullOrWhiteSpace(q.Category))
            .GroupBy(q => Normalize(q.Category))
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);
        var taken = new HashSet<string>(StringComparer.Ordinal);
        var result = new List<string>();

        foreach (var rule in rules.OrderBy(r => r.IsAny))
        {
            var count = Math.Clamp(rule.Count, 0, MaxPerRule);
            List<DrawCandidate>? candidates;
            if (rule.IsAny)
            {
                candidates = drawable;
            }
            else if (!byCategory.TryGetValue(Normalize(rule.Category), out candidates))
            {
                continue;
            }
            if (count == 0)
            {
                continue;
            }
            // Efraimidis-Spirakis, log space
            var picked = candidates
                .Where(c => !taken.Contains(c.Id))
                .Select(c => (c.Id, Key: Math.Log(1.0 - random.NextDouble()) / Weight(seen.GetValueOrDefault(c.Id))))
                .OrderByDescending(k => k.Key)
                .Take(count)
                .Select(k => k.Id)
                .ToList();
            // hide the weighting
            Shuffle(picked, random);
            foreach (var id in picked)
            {
                taken.Add(id);
                result.Add(id);
            }
        }
        return result;
    }

    private static void Shuffle(List<string> items, Random random)
    {
        for (var i = items.Count - 1; i > 0; i--)
        {
            var j = random.Next(i + 1);
            (items[i], items[j]) = (items[j], items[i]);
        }
    }
}
