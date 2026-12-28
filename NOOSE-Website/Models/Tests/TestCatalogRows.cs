using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Recruiting;

namespace NOOSE_Website.Models.Tests;

/// <summary>Which tests of the catalogue are shown.</summary>
public sealed record TestCatalogFilter(bool? Active = null);

/// <summary>Rows and orders of the tests agents can get.</summary>
public static class TestCatalogRows
{
    private const string ByName = "name";

    public static IReadOnlyList<FilterPreset<TestCatalogFilter>> Presets { get; } =
    [
        new("alle", "Alle Tests", new()),
        new("aktiv", "Aktive", new(true)),
        new("inaktiv", "Inaktive", new(false)),
    ];

    public static IReadOnlyList<ListPreset> Orders { get; } = [new("katalog", "Wie im Katalog"), new(ByName, "Von A bis Z")];

    public static string? KeyOf(TestCatalogFilter filter)
        => filter == Presets[0].Filter ? null : Presets.FirstOrDefault(p => p.Filter == filter)?.Key;

    public static TestCatalogFilter Read(string? key) => Presets.FirstOrDefault(p => p.Key == key)?.Filter ?? Presets[0].Filter;

    public static bool Matches(TestCatalogRow row, TestCatalogFilter filter, string? search)
        => (filter.Active is not { } active || row.Test.IsActive == active)
            && (string.IsNullOrWhiteSpace(search)
                || new[] { row.Test.Title, row.Test.Description }.Any(t => t?.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase) == true));

    public static IReadOnlyList<TestCatalogRow> Ordered(IEnumerable<TestCatalogRow> rows, string order)
        => order == ByName ? rows.OrderBy(r => r.Test.Title, StringComparer.CurrentCultureIgnoreCase).ToList() : rows.ToList();

    public static RowView View(TestCatalogRow row)
    {
        var test = row.Test;
        var questions = row.DrawCount is { } drawn
            ? $"{drawn} zufällig aus {row.QuestionCount}"
            : ApplicationProcess.Count(row.QuestionCount, "Frage", "Fragen");
        var limit = test.TimeLimitMinutes is { } minutes ? TestWords.Minutes(minutes) : "ohne Zeitlimit";
        return new RowView(test.Id, $"/bewerbungs-tests/{Uri.EscapeDataString(test.Id)}", test.Title, questions, limit, null,
            test.IsActive ? test.Usage == TestUsage.Beide ? "Auch für Bewerber" : null : "Inaktiv", false, null, ApplicationProcess.Test(row),
            new PreviewView(ListWording.Summary(test.Description) ?? test.Title, null,
            [
                ("Punkte je Versuch", TestWords.Attainable(row.LeastPoints, row.MaxPoints)),
                ("Bestanden ab", test.PassPercent is { } pass ? $"{pass} %" : string.Empty),
                ("Verwendung", TestUsageDisplay.Name(test.Usage)),
            ]))
        {
            Short = string.Empty,
        };
    }
}
