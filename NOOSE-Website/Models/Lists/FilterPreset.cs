using NOOSE_Website.Models.Nr;

namespace NOOSE_Website.Models.Lists;

/// <summary>One entry under "Zeigen": a name for a set of filters.</summary>
public sealed record FilterPreset<TFilter>(string Key, string Label, TFilter Filter, bool InternalOnly = false);

/// <summary>What every list does with its presets.</summary>
public static class FilterPresets
{
    /// <summary>The presets a viewer is offered.</summary>
    public static IReadOnlyList<FilterPreset<TFilter>> Offered<TFilter>(IReadOnlyList<FilterPreset<TFilter>> all, bool partner)
        => partner ? all.Where(p => !p.InternalOnly).ToList() : all;

    /// <summary>The preset these filters amount to; null for a combination of one's own.</summary>
    public static string? KeyOf<TFilter>(IReadOnlyList<FilterPreset<TFilter>> offered, TFilter filter)
        => offered.FirstOrDefault(p => EqualityComparer<TFilter>.Default.Equals(p.Filter, filter))?.Key;

    /// <summary>The side list entries, with counts where known.</summary>
    public static IReadOnlyList<ListPreset> Choices<TFilter>(IReadOnlyList<FilterPreset<TFilter>> offered,
        IReadOnlyDictionary<string, int> counts)
        => offered.Select(p => new ListPreset(p.Key, p.Label, counts.TryGetValue(p.Key, out var count) ? count : null))
            .ToList();
}
