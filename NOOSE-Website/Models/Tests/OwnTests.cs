namespace NOOSE_Website.Models.Tests;

/// <summary>An agent's own tests: the open ones and what was handed in.</summary>
public sealed record OwnTests(IReadOnlyList<AgentTestRow> Open, IReadOnlyList<AgentTestRow> Done)
{
    /// <summary>A running clock goes first, then the nearest day; the newest hand-in leads the finished ones.</summary>
    public static OwnTests Of(IReadOnlyList<AgentTestRow> rows)
        => new(rows.Where(r => r.CompletedAt is null)
                .OrderByDescending(r => r.HasClock)
                .ThenBy(r => r.DueAt ?? DateTime.MaxValue)
                .ThenBy(r => r.AssignedAt)
                .ToList(),
            rows.Where(r => r.CompletedAt is not null).OrderByDescending(r => r.CompletedAt).ToList());

    /// <summary>The verb of the one button.</summary>
    public static string Verb(AgentTestRow row) => row.State switch
    {
        AgentTestState.Offen => "Starten",
        AgentTestState.Laeuft => "Fortsetzen",
        _ => "Ansehen",
    };
}
