using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Models.Scenes;

/// <summary>Pictures of the Administration: pigeonholes with what waits, a scale, the dome of the parliament. Figures only.</summary>
public static class WorkspaceScenes
{
    /// <summary>Holes one drawing has room for.</summary>
    public const int HoleLimit = 9;

    /// <summary>One hole per section with a sheet for each open item.</summary>
    /// <param name="current">The hole pointed at.</param>
    public static Scene Pigeonholes(IReadOnlyList<int> counts, int current = -1)
        => Draw("faecher", ("zahlen", counts.Take(HoleLimit).ToArray()), ("current", current < HoleLimit ? current : -1));

    /// <summary>The scale swings while a proceeding runs, rests while it is suspended and comes down on one side at its end.</summary>
    public static Scene Scale(DisciplinaryStatus status)
        => Draw("waage", ("stand", status switch
        {
            DisciplinaryStatus.Suspended => "ruht",
            DisciplinaryStatus.Discontinued => "leicht",
            DisciplinaryStatus.Decided => "schwer",
            _ => "pendelt",
        }));

    /// <summary>The dome; its columns fill up while the time for an answer runs out.</summary>
    /// <param name="answered">All columns stand and a flag flies.</param>
    public static Scene Dome(DateTime receivedUtc, DateTime dueUtc, bool answered, DateTime nowUtc)
    {
        var whole = (dueUtc - receivedUtc).TotalMinutes;
        var share = answered || whole <= 0 ? 100 : (int)Math.Round(100 * Math.Clamp((nowUtc - receivedUtc).TotalMinutes / whole, 0d, 1d));
        return Draw("kuppel", ("anteil", share), ("fertig", answered));
    }

    private static Scene Draw(string picture, params (string Key, object? Value)[] values)
    {
        var data = new Dictionary<string, object?>(StringComparer.Ordinal) { ["bild"] = picture };
        foreach (var (key, value) in values)
        {
            data[key] = value;
        }
        return new Scene("statistik", data);
    }
}
