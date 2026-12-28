using NOOSE_Website.Services.Lists;

namespace NOOSE_Website.Models.Tests;

/// <summary>Filters, search and orders of the assignments; for the Administration and the supervision.</summary>
public static class AssignmentRows
{
    /// <summary>The address value the filter stands in.</summary>
    public const string Address = "stand";

    /// <summary>What waits for points is the page's first view.</summary>
    public const AgentTestFilter First = AgentTestFilter.ZuKorrigieren;

    public const string ByAgent = "agent";
    public const string ByTest = "test";
    public const string ByDay = "faellig";

    /// <summary>The filters in the order they stand above the table.</summary>
    public static IReadOnlyList<(string Key, string Label, AgentTestFilter Slice)> Filters { get; } =
    [
        ("offen", "Offen", AgentTestFilter.Offen),
        ("korrigieren", "Zu korrigieren", AgentTestFilter.ZuKorrigieren),
        ("ueberfaellig", "Überfällig", AgentTestFilter.Ueberfaellig),
        ("korrigiert", "Korrigiert", AgentTestFilter.Erledigt),
        ("alle", "Alle", AgentTestFilter.Alle),
    ];

    public static string KeyOf(AgentTestFilter slice) => Filters.First(f => f.Slice == slice).Key;

    public static AgentTestFilter Read(string? key) => Filters.Where(f => f.Key == key).Select(f => (AgentTestFilter?)f.Slice).FirstOrDefault() ?? First;

    /// <summary>The filters with the numbers that are read anyway.</summary>
    public static IReadOnlyList<(string Key, string Label)> Labels(int open, int waiting, int late)
        => Filters.Select(f => (f.Key, f.Slice switch
            {
                AgentTestFilter.Offen => $"{f.Label} ({open})",
                AgentTestFilter.ZuKorrigieren => $"{f.Label} ({waiting})",
                AgentTestFilter.Ueberfaellig => $"{f.Label} ({late})",
                _ => f.Label,
            }))
            .ToList();

    public static bool Found(AgentTestRow row, string? search)
        => string.IsNullOrWhiteSpace(search)
            || new[] { row.AgentCodename, row.TestTitle, row.AssignedByName }
                .Any(t => t?.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase) == true);

    /// <summary>The order of a heading; without one the service's own, which goes by urgency.</summary>
    public static IReadOnlyList<AgentTestRow> Ordered(IEnumerable<AgentTestRow> rows, ListSort? sort)
    {
        var ordered = sort?.Key switch
        {
            ByAgent => rows.OrderBy(r => r.AgentCodename, StringComparer.CurrentCultureIgnoreCase).ToList(),
            ByTest => rows.OrderBy(r => r.TestTitle, StringComparer.CurrentCultureIgnoreCase).ThenBy(r => r.AgentCodename, StringComparer.CurrentCultureIgnoreCase).ToList(),
            ByDay => rows.OrderBy(r => r.DueAt ?? DateTime.MaxValue).ToList(),
            _ => rows.ToList(),
        };
        if (sort is { Descending: true })
        {
            ordered.Reverse();
        }
        return ordered;
    }
}
