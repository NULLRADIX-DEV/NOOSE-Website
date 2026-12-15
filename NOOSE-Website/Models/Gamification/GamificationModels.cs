namespace NOOSE_Website.Models.Gamification;

/// <summary>Per-agent contribution counters and the points they earned.</summary>
/// <remarks>Points come from <c>ScoringRules</c>: a base per contribution plus a text bonus.</remarks>
public sealed record AgentStats(
    int Records, int Reports, int Operations, int Docs, int Links, int Classifications, int Observations,
    int SolvedCases, int Photos, int Points, int TextPoints, int Badges)
{
    public static readonly AgentStats Empty = new(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
}

/// <summary>One leaderboard row: the points and the counters behind them.</summary>
/// <remarks>Position 0 means "no place": an out-of-competition row carries it and no surface may render it.</remarks>
public sealed record LeaderboardEntry(
    int Position, string AgentId, string Codename, int Points, int TextPoints,
    int Records, int Reports, int Operations, int Docs, int Links, int Classifications, int Observations,
    int SolvedCases, int Photos);

/// <summary>A leaderboard in two slices. Leadership is listed but never placed, so it cannot hold a medal.</summary>
/// <remarks>Two slices instead of a flag on the row: rendering a place for leadership becomes structurally impossible.</remarks>
public sealed record LeaderboardView(
    IReadOnlyList<LeaderboardEntry> Ranked, IReadOnlyList<LeaderboardEntry> OutOfCompetition)
{
    public static readonly LeaderboardView Empty = new([], []);
}

/// <summary>An earned badge resolved against the catalog for display.</summary>
public sealed record BadgeView(string Key, string Label, string Icon, string Description, DateTime AwardedAt);
