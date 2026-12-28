using System.Text.Json;
using NOOSE_Website.Data.Entities.Personnel;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Personnel;

namespace NOOSE_Website.Models.Scenes;

/// <summary>Pictures of the personnel area: the ladder of ranks, the house as a tree, the race for points. Figures only, names where the page shows them.</summary>
public static class StaffScenes
{
    /// <summary>Badges one drawing holds.</summary>
    private const int MedalLimit = 24;

    private static Scene Drawing(string name, params (string Key, object? Value)[] values)
    {
        var data = new Dictionary<string, object?>(StringComparer.Ordinal) { ["bild"] = name };
        foreach (var (key, value) in values)
        {
            data[key] = value;
        }
        return new Scene("statistik", data);
    }

    /// <summary>The stairs of all ranks with the step from one to the other.</summary>
    public static Scene Ladder(Rank? from, Rank to)
        => Drawing("aufstieg", ("stufen", RankDisplay.All.Count), ("von", from is { } start ? (int)start : 0), ("nach", (int)to), ("name", RankDisplay.Name(to)));

    /// <summary>One stone per module, the finished ones full.</summary>
    public static Scene Progress(IReadOnlyList<AgentModuleStatus>? modules, int current = -1)
        => modules is not { Count: > 0 } ? Scenes.Figure("schrift")
            : Drawing("bausteine", ("fertig", modules.Select(m => m.IsCompleted ? 1 : 0).ToArray()), ("current", current));

    /// <summary>The grades in order of time, the best on top.</summary>
    public static Scene Grades(IReadOnlyList<AgentEvaluation>? newestFirst, int current = -1)
        => newestFirst is not { Count: > 0 } ? Scenes.Figure("schrift")
            : Drawing("noten", ("noten", newestFirst.Reverse().Select(e => (int)e.Grade).ToArray()),
                ("current", current < 0 ? -1 : newestFirst.Count - 1 - current));

    /// <summary>What is left of an amount.</summary>
    public static Scene Left(decimal left, decimal of)
    {
        var share = of <= 0 ? 0 : (int)Math.Round(100 * Math.Clamp(left / of, 0m, 1m), MidpointRounding.AwayFromZero);
        return Drawing("vorrat", ("rest", share));
    }

    /// <summary>One medal per badge.</summary>
    public static Scene Medals(int count, int current = -1)
        => count == 0 ? Scenes.Figure("schild") : Drawing("orden", ("zahl", Math.Min(count, MedalLimit)), ("current", current < MedalLimit ? current : -1));

    /// <summary>The agent's figure beside the team's, line by line.</summary>
    public static Scene Pairs(IReadOnlyList<(double? Own, double? Team)> rows, int current)
        => Drawing("vergleich", ("reihen", rows.Select(r => new[] { r.Own, r.Team }).ToArray()), ("current", current));

    /// <summary>The house; the tree itself stands once on the page.</summary>
    /// <param name="lit">Agents that light up together.</param>
    /// <param name="open">The part that gets the room while the rest steps back; -1 for the whole house.</param>
    public static Scene Tree(int current, IReadOnlyList<int>? lit = null, int open = -1)
        => Drawing("baum", ("current", current), ("hell", lit is { Count: > 0 } ? lit : null), ("offen", open < 0 ? null : open));

    /// <summary>The first three on their steps.</summary>
    public static Scene Podium(IReadOnlyList<(string Name, int Points)> best)
        => Drawing("podest", ("plaetze", best.Take(3).Select(b => new object[] { b.Name, b.Points }).ToArray()));

    /// <summary>One lane per runner, how far in relation to the first.</summary>
    public static Scene Race(IReadOnlyList<(string Name, int Points)> runners, int best, int current)
        => Drawing("rennen", ("laeufer", runners.Select(r => new object[] { r.Name, r.Points }).ToArray()), ("ziel", best), ("current", current));

    /// <summary>Tree data for the page's shared stock.</summary>
    public static string Stock(OrgTree tree) => JsonSerializer.Serialize(tree.ToData());
}
