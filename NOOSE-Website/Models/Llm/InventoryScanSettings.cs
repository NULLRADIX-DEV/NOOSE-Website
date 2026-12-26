namespace NOOSE_Website.Models.Llm;

/// <summary>Monthly budget for reading inventory screenshots, set by the AI owner.</summary>
public sealed record InventoryScanSettings
{
    public const decimal MaxMonthlyUsd = 500m;

    public bool Enabled { get; init; } = true;

    /// <summary>Spend up to which screenshots are read, for everyone together.</summary>
    public decimal MonthlyUsd { get; init; } = 10m;
}

/// <summary>Whether the actor may read a screenshot right now, and if not, why.</summary>
public sealed record InventoryScanState(bool Available, string? Reason);
