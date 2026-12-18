namespace NOOSE_Website.Models.Llm;

/// <summary>Monthly gift budget on Claude, set by the AI owner.</summary>
public sealed record ClaudeGiftSettings
{
    public const decimal MaxMonthlyUsd = 500m;

    public bool Enabled { get; init; } = true;

    /// <summary>Spend up to which every agent rides on Claude for free.</summary>
    public decimal MonthlyUsd { get; init; } = 20m;

    /// <summary>Spend up to which the Board still does; never below the general limit.</summary>
    public decimal BoardMonthlyUsd { get; init; } = 33m;

    public decimal BoardLimit => Math.Max(MonthlyUsd, BoardMonthlyUsd);
}

/// <summary>Gift budget as read paths see it: settings, month spend and whether Claude is reachable.</summary>
public sealed record ClaudeGiftState(ClaudeGiftSettings Settings, decimal SpentUsd, bool Configured)
{
    public bool OpenForAll => Configured && Settings.Enabled && SpentUsd < Settings.MonthlyUsd;

    public bool OpenForBoard => Configured && Settings.Enabled && SpentUsd < Settings.BoardLimit;

    public bool IsOpenFor(bool board) => board ? OpenForBoard : OpenForAll;
}
