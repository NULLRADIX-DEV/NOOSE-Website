using NOOSE_Website.Models.Recruiting;
using NOOSE_Website.Services.Lists;

namespace NOOSE_Website.Models.Tests;

/// <summary>Cells and orders of the tests agents can get.</summary>
public static class TestCatalogRows
{
    public const string ByName = "titel";
    public const string ByTime = "zeit";
    public const string ByState = "status";

    public static string Address(TestCatalogRow row) => $"/bewerbungs-tests/{Uri.EscapeDataString(row.Test.Id)}";

    public static string Questions(TestCatalogRow row)
        => row.DrawCount is { } drawn ? $"{drawn} zufällig aus {row.QuestionCount}" : $"{row.QuestionCount}";

    /// <summary>What one attempt can bring and from where it is passed.</summary>
    public static string Points(TestCatalogRow row)
        => (row.LeastPoints == row.MaxPoints ? ApplicationProcess.Count(row.MaxPoints, "Punkt", "Punkte") : $"{row.LeastPoints} bis {row.MaxPoints} Punkte je nach Ziehung")
            + (row.Test.PassPercent is { } pass ? $", ab {pass}\u00a0%" : string.Empty);

    public static IReadOnlyList<TestCatalogRow> Ordered(IEnumerable<TestCatalogRow> rows, ListSort? sort)
    {
        var ordered = sort?.Key switch
        {
            ByName => rows.OrderBy(r => r.Test.Title, StringComparer.CurrentCultureIgnoreCase).ToList(),
            ByTime => rows.OrderBy(r => r.Test.TimeLimitMinutes ?? int.MaxValue).ToList(),
            ByState => rows.OrderByDescending(r => r.Test.IsActive).ToList(),
            _ => rows.ToList(),
        };
        if (sort is { Descending: true })
        {
            ordered.Reverse();
        }
        return ordered;
    }
}
