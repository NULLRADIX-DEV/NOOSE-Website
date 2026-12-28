using System.Globalization;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Scenes;

namespace NOOSE_Website.Models.DrugRoutes;

/// <summary>The pictures of a drug route; stations carry no position, so they are drawn as a path by name.</summary>
public static class RouteScenes
{
    private const int LabelLimit = 40;

    /// <summary>The path through the stations up to the chosen one; -1 walks all of it.</summary>
    public static Scene Way(IReadOnlyList<string> stations, int current = -1)
    {
        if (stations.Count == 0)
        {
            return Scenes.Scenes.Figure("wagen");
        }
        var at = current < 0 || current >= stations.Count ? stations.Count - 1 : current;
        // a long route shows the page holding the chosen station
        var start = at / RecordEntries.DrawnLimit * RecordEntries.DrawnLimit;
        var labels = stations.Skip(start).Take(RecordEntries.DrawnLimit)
            .Select((name, i) => new SceneLabel($"neben still {(i % 2 == 1 ? "u" : "o")}", Short(name)))
            .ToList();
        return Scenes.Scenes.Process(labels, at - start);
    }

    /// <summary>The curve of the averages; first and last carry their value.</summary>
    public static Scene Trend(IReadOnlyList<double> averages)
    {
        if (averages.Count < 2)
        {
            return Scenes.Scenes.Figure("auge");
        }
        var max = averages.Max();
        var german = CultureInfo.GetCultureInfo("de-DE");
        return new Scene("kurve",
            new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["values"] = averages.Select(v => max <= 0 ? 0 : (int)Math.Round(v * 100 / max)).ToList(),
                ["current"] = -1,
            },
            averages.Select((v, i) => new SceneLabel("o", i == 0 || i == averages.Count - 1 ? v.ToString("0.#", german) : ""))
                .ToList());
    }

    private static string Short(string name)
        => name.Length <= LabelLimit
            ? name
            : name[..(char.IsHighSurrogate(name[LabelLimit - 1]) ? LabelLimit - 1 : LabelLimit)].TrimEnd() + "…";
}
