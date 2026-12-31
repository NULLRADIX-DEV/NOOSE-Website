using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using NOOSE_Website.Models.Scenes;

namespace NOOSE_Website.Tests.Models;

/// <summary>What the pages hand to the drawings of statistics, evidence log and leads.</summary>
public class AnalysisScenesTests
{
    private static JsonElement Data(Scene scene)
    {
        using var document = JsonDocument.Parse(scene.ToAttribute());
        return document.RootElement.GetProperty("data").Clone();
    }

    private static string Script([CallerFilePath] string here = "")
        => File.ReadAllText(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website", "wwwroot", "nr", "analyse-bilder.js"));

    [Fact]
    public void The_script_knows_every_picture()
    {
        var known = Regex.Match(Script(), @"export const BILDER = Object\.fromEntries\(Object\.entries\(\{(?<names>[^}]*)\}").Groups["names"].Value
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        Assert.Equal(AnalysisScenes.Pictures.Order(StringComparer.Ordinal), known.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void A_second_series_and_the_place_of_a_later_page_travel_along()
    {
        var data = Data(AnalysisScenes.Heaps([new ScenePart("Hoch", 4, 2), new ScenePart("Keine", 9)], 1, from: 7));

        Assert.Equal("haufen", data.GetProperty("bild").GetString());
        Assert.Equal("""[["Hoch",4,2],["Keine",9]]""", data.GetProperty("gruppen").GetRawText());
        Assert.Equal(1, data.GetProperty("current").GetInt32());
        Assert.Equal(7, data.GetProperty("von").GetInt32());
        Assert.False(Data(AnalysisScenes.Heaps([new ScenePart("Hoch", 4)])).TryGetProperty("von", out _));
    }

    [Fact]
    public void Every_drawing_names_a_known_picture()
    {
        IReadOnlyList<string> spans = ["Okt", "Nov"];
        IReadOnlyList<SceneSeries> series = [new("Personen", [1, 2])];
        IReadOnlyList<ScenePart> parts = [new("A", 3)];
        IReadOnlyList<int> hours = new int[24];
        Scene[] drawn =
        [
            AnalysisScenes.Dust([("A", 1, 2)]), AnalysisScenes.Rings(spans, series), AnalysisScenes.River(spans, series), AnalysisScenes.Windows(["Mo"], [hours]),
            AnalysisScenes.WindowAt(0, 3), AnalysisScenes.Days([new SceneMonth("Mai", 2, [0, 1])], [(0, 1)]), AnalysisScenes.Swell(spans, [[0, 1], [1, 1], [0, 0], [0, 0], [1, 0]]),
            AnalysisScenes.Mountain(series), AnalysisScenes.Comets([("A", 1, 9)]), AnalysisScenes.Rays([("A", 4)], 40), AnalysisScenes.Cloud([0]),
            AnalysisScenes.Abductions(spans, [("A", SceneFate.Held)], [[1], [0]]), AnalysisScenes.Ties(["A", "B"], [(0, 1, 3)]), AnalysisScenes.Stars(parts), AnalysisScenes.Moves(["A", "B"], [(0, 1, 2)]),
            AnalysisScenes.Roads([("A", 2.4, 3)]), AnalysisScenes.Basin(10, 4, [("A", 6)], [("Rein", "10"), ("Raus", "4"), ("Rest", "6")]), AnalysisScenes.Glasses([("A", 3, 9)]),
            AnalysisScenes.Heads(parts, true), AnalysisScenes.Tracks(parts, silent: true), AnalysisScenes.Runners([("/a", 240, "240 ms")]), AnalysisScenes.Sheets(["Mai"]),
            AnalysisScenes.Thread(0.4, "14:05"), AnalysisScenes.Turn(0), AnalysisScenes.Outbreak(9, 1, 0.2), AnalysisScenes.Print(parts, 0.1), AnalysisScenes.Against(2, 9),
            AnalysisScenes.Wires([(true, 1)]), AnalysisScenes.LooseEnds(0), AnalysisScenes.Doubles(3), AnalysisScenes.Faded, AnalysisScenes.Clash, AnalysisScenes.Heaps(parts),
        ];

        Assert.Equal(AnalysisScenes.Pictures.Order(StringComparer.Ordinal), drawn.Select(s => Data(s).GetProperty("bild").GetString()!).Distinct().Order(StringComparer.Ordinal));
        Assert.Equal(1, Data(AnalysisScenes.Doubles(3)).GetProperty("naehe").GetDouble());
        Assert.Equal(1, Data(AnalysisScenes.Turn(0)).GetProperty("felder").GetInt32());
    }
}
