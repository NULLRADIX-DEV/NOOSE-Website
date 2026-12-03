namespace NOOSE_Website.Infrastructure;

/// <summary>Fixed lists for the rank renumbering, checked against the model.</summary>
public static class RankCutover
{
    /// <summary>Every <c>Rank</c> column.</summary>
    public static IReadOnlyList<(string Table, string[] Columns)> RankColumns { get; } =
    [
        ("AspNetUsers", ["Dienstgrad"]),
        ("AgentDienstgradVerlaeufe", ["Alt", "Neu"]),
        ("AgentBefoerderungsantraege", ["ZielDienstgrad"]),
        ("Ehrungen", ["Dienstgrad", "UnterzeichnerDienstgrad"]),
        ("Ankuendigungen", ["MinDienstgrad"]),
        ("Praesentationen", ["MindestDienstgrad"]),
        ("Finanzierungspositionen", ["MindestDienstgrad", "MindestDienstgradCtd", "MindestDienstgradHrt"]),
        ("Finanzierungsbudgetperioden", ["DienstgradBeiAbschluss"]),
        ("KiKontingentperioden", ["DienstgradBeiAbschluss"]),
        ("Anordnungen", ["EntscheiderDienstgrad"]),
        ("Disziplinarverfahren", ["DienstgradBeiAbschluss"]),
        ("Dienstzeugnisse", ["Dienstgrad"]),
    ];

    /// <summary>Old and new value of every moved rank.</summary>
    public static IReadOnlyList<(int Old, int New)> Map { get; } = [(4, 5), (5, 7), (6, 8), (7, 9), (8, 10)];

    /// <summary>Starter budget of the two new ranks.</summary>
    public static IReadOnlyList<(int Rank, int BaseMonthly, int CarryOverPercent)> FinancingStarters { get; } =
        [(4, 150_000, 50), (6, 165_000, 50)];

    /// <summary>Starter AI quota of the two new ranks.</summary>
    public static IReadOnlyList<(int Rank, int BaseWeekly, int CarryOverPercent, int DailyPercent)> QuotaStarters { get; } =
        [(4, 80_000, 50, 40), (6, 95_000, 50, 40)];
}
