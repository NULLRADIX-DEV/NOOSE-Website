namespace NOOSE_Website.Models.Scenes;

/// <summary>The shift on the stage: one knot for each thing that is due.</summary>
public static class ShiftScenes
{
    /// <summary>Knots one path holds.</summary>
    public const int KnotLimit = 12;

    /// <summary>The path through the shift with the next thing first; without any it closes into a ring.</summary>
    public static Scene Path(IReadOnlyList<string> knots, int current)
    {
        if (knots.Count == 0)
        {
            return Scenes.Ring(100, [100], -1, string.Empty);
        }
        var shown = knots.Take(KnotLimit).ToList();
        return new Scene("weg",
            new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["forward"] = true,
                ["steps"] = shown.Count,
                ["done"] = 0,
                ["current"] = Math.Clamp(current, 0, shown.Count - 1),
            },
            // things of one day share one label, the lit one always has its own
            shown.Select((knot, i) => i > 0 && i != current && knot == shown[i - 1]
                ? new SceneLabel("still", string.Empty)
                : new SceneLabel($"neben {(i % 2 == 1 ? "u" : "o")}", knot)).ToList());
    }
}
