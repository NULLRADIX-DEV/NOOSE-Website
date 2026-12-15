using System.Security.Claims;
using System.Text.RegularExpressions;
using NOOSE_Website.Models.Navigation;

namespace NOOSE_Website.Services.Usage;

/// <summary>What a load timing measures: a page change, a section switch, or a full page load.</summary>
public enum LoadTimeKind
{
    Page = 1,
    Section = 2,
    FullLoad = 3,
}

/// <summary>Limits, time bands and percentiles of the anonymous load timings.</summary>
public static partial class LoadTimeRules
{
    /// <summary>Days a timing row is kept.</summary>
    public const int RetentionDays = 180;

    /// <summary>A measurement longer than this is a hung page, not a slow one, and is dropped.</summary>
    public const int MaxMs = 20_000;

    /// <summary>Longest stored key; a longer one is dropped.</summary>
    public const int MaxKeyLength = 120;

    /// <summary>Lower bound of each time band in ms; the last band runs to <see cref="MaxMs"/>.</summary>
    public static readonly int[] Bands =
    [
        0, 50, 75, 100, 150, 200, 250, 300, 400, 500, 650, 800, 1000, 1250, 1500, 2000, 2500, 3000, 4000, 5000,
        6500, 8000, 10000, 13000, 16000,
    ];

    /// <summary>Band index of a ready time.</summary>
    public static int BandOf(int ms)
    {
        var band = 0;
        for (var i = 1; i < Bands.Length && ms >= Bands[i]; i++)
        {
            band = i;
        }
        return band;
    }

    /// <summary>Upper bound of a band in ms.</summary>
    public static int UpperOf(int band) => band + 1 < Bands.Length ? Bands[band + 1] : MaxMs;

    /// <summary>Estimated percentile in ms from band counts, interpolated inside the band; null without data.</summary>
    public static int? Percentile(IReadOnlyDictionary<int, long> counts, double share)
    {
        var total = counts.Values.Sum();
        if (total <= 0)
        {
            return null;
        }
        var target = share * total;
        double seen = 0;
        foreach (var (band, count) in counts.Where(c => c.Value > 0).OrderBy(c => c.Key))
        {
            if (seen + count >= target)
            {
                var lower = Bands[Math.Clamp(band, 0, Bands.Length - 1)];
                var within = (target - seen) / count;
                return (int)Math.Round(lower + within * (UpperOf(band) - lower));
            }
            seen += count;
        }
        return UpperOf(counts.Keys.Max());
    }

    /// <summary>Any signed-in account of the internal area, unless the agent switched the statistics off.</summary>
    public static bool IsCounted(ClaimsPrincipal? user, NavPreferences prefs)
        => user?.Identity?.IsAuthenticated == true && !UsageRules.IsOptedOut(prefs);

    /// <summary>True for a plausible section slug as the rail writes it.</summary>
    public static bool IsSlug(string? slug) => slug is not null && SlugPattern().IsMatch(slug);

    /// <summary>German label of a kind.</summary>
    public static string Label(LoadTimeKind kind) => kind switch
    {
        LoadTimeKind.Page => "Seitenwechsel",
        LoadTimeKind.Section => "Abschnittswechsel",
        LoadTimeKind.FullLoad => "Neu laden",
        _ => kind.ToString(),
    };

    [GeneratedRegex("^[a-z0-9-]{1,40}$")]
    private static partial Regex SlugPattern();
}
