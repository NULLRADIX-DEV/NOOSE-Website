namespace NOOSE_Website.Models.Scenes;

/// <summary>Pictures of the settings: a mixing desk whose switches and faders stand like the settings beside it, and a wall of slips.</summary>
public static class SettingsScenes
{
    /// <summary>Faders and switches one desk draws.</summary>
    public const int Limit = 12;

    /// <summary>A desk at rest with one fader per entry; the one pointed at stands up.</summary>
    public static Scene Desk(int faders, int current = -1)
        => Draw(Enumerable.Range(0, Math.Clamp(faders, 1, Limit)).Select(i => Rest[i % Rest.Length]).ToList(), [], current);

    /// <summary>The desk as it is set: a fader per number, a lamp per switch.</summary>
    /// <param name="faders">Each from 0 to 1 of what is allowed.</param>
    public static Scene Desk(IReadOnlyList<double> faders, IReadOnlyList<bool> switches, int current = -1)
        => Draw(faders.Take(Limit).Select(f => (int)Math.Round(100 * Math.Clamp(double.IsNaN(f) ? 0 : f, 0, 1))).ToList(), switches.Take(Limit).ToList(), current);

    /// <summary>Slips on a wall, one per entry; the one pointed at comes forward.</summary>
    public static Scene Slips(int count, int current = -1)
        => new("statistik", new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["bild"] = "zettelwand",
            ["zettel"] = Math.Clamp(count, 0, 40),
            ["current"] = current is >= 0 and < 40 ? current : -1,
        });

    /// <summary>How far a number is on its way from the least to the most.</summary>
    public static double Share(double value, double least, double most) => most <= least ? 0 : (value - least) / (most - least);

    private static readonly int[] Rest = [62, 34, 78, 50, 24, 68, 42, 86];

    private static Scene Draw(IReadOnlyList<int> faders, IReadOnlyList<bool> switches, int current)
        => new("statistik", new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["bild"] = "pult",
            ["regler"] = faders,
            ["schalter"] = switches,
            ["current"] = current < faders.Count ? current : -1,
        });
}
