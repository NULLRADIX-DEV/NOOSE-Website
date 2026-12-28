using System.Text.Json;

namespace NOOSE_Website.Models.Scenes;

/// <summary>One group of a picture: its name, its figure and, where two kinds share it, the second one's part.</summary>
public sealed record ScenePart(string Name, int Count, int? Second = null)
{
    public int Total => Count + (Second ?? 0);
}

/// <summary>One series over the spans of a period.</summary>
public sealed record SceneSeries(string Name, IReadOnlyList<double> Values);

/// <summary>One month of the calendar picture; the first day counts from Monday as 0.</summary>
public sealed record SceneMonth(string Name, int Offset, IReadOnlyList<int> Days, int From = 1);

/// <summary>The strongest and the weakest of a drawing in words.</summary>
public sealed record SceneEnds(string High, string Low);

/// <summary>How an abducted person fared; the script draws each in its own way.</summary>
public enum SceneFate
{
    Back = 0,
    Held = 1,
    Dead = 2,
}

/// <summary>The drawings of statistics, evidence log and leads; names and keys match the script.</summary>
/// <remarks><c>current</c> is the row that is pointed at, -1 for none.</remarks>
public static class AnalysisScenes
{
    /// <summary>Every picture the script knows.</summary>
    public static readonly IReadOnlyList<string> Pictures =
    [
        "haufen", "staub", "ringe", "fluss", "lichter", "tage", "woge", "gebirge", "spruenge", "strahlen", "wolke", "entfuehrt",
        "bund", "sterne", "wechsel", "strassen", "becken", "glaeser", "koepfe", "pfade", "laeufer", "blaetter", "chronik",
        "wende", "ausbruch", "finger", "gegenstrom", "draehte", "enden", "gesichter", "vergilbt", "stoss",
    ];

    /// <summary>What stands on the stage where there is nothing to draw.</summary>
    public static Scene Quiet { get; } = new("knoten");

    /// <summary>One heap per group.</summary>
    public static Scene Heaps(IReadOnlyList<ScenePart> groups, int current = -1, int from = 0)
        => Draw("haufen", ("gruppen", groups.Select(Group).ToList()), ("current", current), ("von", First(from)));

    /// <summary>Blocks that crumble: name, records still fresh, all of them.</summary>
    public static Scene Dust(IReadOnlyList<(string Name, int Fresh, int All)> kinds, int current = -1)
        => Draw("staub", ("arten", kinds.Select(k => new object[] { k.Name, k.Fresh, k.All }).ToList()), ("current", current));

    /// <summary>One ring per span.</summary>
    public static Scene Rings(IReadOnlyList<string> spans, IReadOnlyList<SceneSeries> series, int current = -1)
        => Draw("ringe", ("stufen", spans), ("reihen", series.Select(Series).ToList()), ("current", current));

    /// <summary>A river as wide as the figures of its spans.</summary>
    public static Scene River(IReadOnlyList<string> spans, IReadOnlyList<SceneSeries> series, int current = -1, string? unit = null,
        int from = 0)
        => Draw("fluss", ("stufen", spans), ("reihen", series.Select(Series).ToList()), ("current", current), ("einheit", unit), ("von", First(from)));

    /// <summary>A pillar per column, 24 hours high and as wide as the figure; <paramref name="from"/> is the first row shown.</summary>
    /// <param name="ends">The strongest and the weakest in words.</param>
    /// <param name="sums">False where adding up the hours says nothing.</param>
    public static Scene Windows(IReadOnlyList<string> columns, IReadOnlyList<IReadOnlyList<int>> hours, int current = -1,
        bool people = false, int from = 0, SceneEnds? ends = null, bool sums = true)
        => Draw("lichter", ("spalten", columns), ("werte", hours), ("current", current), ("namen", people ? true : null), ("von", First(from)),
            ("einzeln", sums ? null : true), ("hoch", ends?.High), ("tief", ends?.Low));

    /// <summary>The pillars of <see cref="WindowStock"/> with one hour marked.</summary>
    public static Scene WindowAt(int column, int hour)
        => Draw("lichter", ("vorrat", true), ("current", column), ("stunde", hour), ("namen", true));

    /// <summary>The figures all rows of a list share.</summary>
    public static string WindowStock(IReadOnlyList<string> columns, IReadOnlyList<IReadOnlyList<int>> hours)
        => JsonSerializer.Serialize(new { spalten = columns, werte = hours });

    /// <summary>A sheet per month; <paramref name="strong"/> are the days of the rows as month and day, from 0, the strongest first.</summary>
    public static Scene Days(IReadOnlyList<SceneMonth> months, IReadOnlyList<(int Month, int Day)> strong, int current = -1, SceneEnds? ends = null)
        => Draw("tage", ("monate", months.Select(m => new object[] { m.Name, m.Offset, m.Days, m.From }).ToList()),
            ("stark", strong.Select(d => new[] { d.Month, d.Day }).ToList()), ("current", current), ("hoch", ends?.High), ("tief", ends?.Low));

    /// <summary>Records by hazard over time, from no danger to critical; row 0 is critical.</summary>
    public static Scene Swell(IReadOnlyList<string> spans, IReadOnlyList<IReadOnlyList<int>> bands, int current = -1)
        => Draw("woge", ("stufen", spans), ("baender", bands), ("current", current));

    /// <summary>Ten figures per series over the scale; row 0 covers 80 to 100.</summary>
    public static Scene Mountain(IReadOnlyList<SceneSeries> series, int current = -1)
        => Draw("gebirge", ("werte", series.Select(s => s.Values).ToList()), ("namen", series.Select(s => s.Name).ToList()), ("current", current));

    /// <summary>Comets from an old score to a new one.</summary>
    public static Scene Comets(IReadOnlyList<(string Name, int Before, int Now)> records, int current = -1, int from = 0)
        => Draw("spruenge", ("akten", records.Select(r => new object[] { r.Name, r.Before, r.Now }).ToList()), ("current", current),
            ("von", First(from)));

    /// <summary>One ray per part of a score.</summary>
    public static Scene Rays(IReadOnlyList<(string Name, int Value)> parts, int max)
        => Draw("strahlen", ("teile", parts.Select(p => new object[] { p.Name, p.Value }).ToList()), ("max", Math.Max(1, max)));

    /// <summary>The cloud of <see cref="CloudStock"/>; <paramref name="rows"/> are the points the rows stand for.</summary>
    public static Scene Cloud(IReadOnlyList<int> rows, int current = -1, int from = 0)
        => Draw("wolke", ("zeilen", rows), ("current", current), ("von", First(from)));

    public static string CloudStock(IEnumerable<(int Confidence, int Score, string Name)> points)
        => JsonSerializer.Serialize(points.Select(p => new object[] { p.Confidence, p.Score, p.Name }));

    /// <summary>A figure per abduction, standing in the span it happened in; how it ended shows on the figure.</summary>
    /// <param name="counts">Per span a figure per kind.</param>
    public static Scene Abductions(IReadOnlyList<string> spans, IReadOnlyList<(string Name, SceneFate Fate)> kinds, IReadOnlyList<IReadOnlyList<int>> counts, int current = -1)
        => Draw("entfuehrt", ("stufen", spans), ("arten", kinds.Select(k => new object[] { k.Name, (int)k.Fate }).ToList()), ("werte", counts), ("current", current));

    /// <summary>Kinds and the ties between them, by position.</summary>
    public static Scene Ties(IReadOnlyList<string> kinds, IReadOnlyList<(int From, int To, int Count)> ties, int current = -1)
        => Draw("bund", ("arten", kinds), ("kanten", ties.Select(t => new[] { t.From, t.To, t.Count }).ToList()), ("current", current));

    /// <summary>Stars with as many rays as they count.</summary>
    public static Scene Stars(IReadOnlyList<ScenePart> stars, int current = -1, int from = 0)
        => Draw("sterne", ("sterne", stars.Select(Group).ToList()), ("current", current), ("von", First(from)));

    /// <summary>Records that moved between levels.</summary>
    public static Scene Moves(IReadOnlyList<string> levels, IReadOnlyList<(int From, int To, int Count)> moves, int current = -1)
        => Draw("wechsel", ("stufen", levels), ("wege", moves.Select(m => new[] { m.From, m.To, m.Count }).ToList()), ("current", current));

    /// <summary>Roads as wide as the average, as fast as often seen.</summary>
    public static Scene Roads(IReadOnlyList<(string Name, double Average, int Seen)> roads, int current = -1, int from = 0)
        => Draw("strassen", ("wege", roads.Select(r => new object[] { r.Name, Math.Round(r.Average, 1), r.Seen }).ToList()), ("current", current),
            ("von", First(from)));

    /// <summary>One stream in, one out and the glass between; a text per row, the first two belong to the streams.</summary>
    /// <param name="layers">What lies in the glass; layer 0 belongs to row 2.</param>
    public static Scene Basin(double into, double outOf, IReadOnlyList<(string Name, double Amount)> layers,
        IReadOnlyList<(string Name, string Value)> texts, int current = -1)
        => Draw("becken", ("rein", into), ("raus", outOf),
            ("schichten", layers.Select(l => new object[] { l.Name, Math.Max(0, l.Amount) }).ToList()),
            ("texte", texts.Select(t => new[] { t.Name, t.Value }).ToList()), ("current", current));

    /// <summary>A glass per name, filled as far as its limit is used.</summary>
    public static Scene Glasses(IReadOnlyList<(string Name, double Used, double Limit)> glasses, int current = -1, int from = 0)
        => Draw("glaeser", ("glaeser", glasses.Select(g => new object[] { g.Name, g.Used, g.Limit }).ToList()), ("current", current),
            ("von", First(from)));

    /// <summary>A glass per name with what is left of its limit; one who took too much holds an empty one.</summary>
    public static Scene Left(IReadOnlyList<(string Name, double Used, double Limit)> glasses, int current = -1)
        => Glasses(glasses.Select(g => (g.Name, Math.Max(0, g.Limit - g.Used), g.Limit)).ToList(), current);

    /// <summary>A row of heads per name, or one head per name as large as its figure.</summary>
    public static Scene Heads(IReadOnlyList<ScenePart> rows, bool sized, int current = -1, int from = 0)
        => Draw("koepfe", ("reihen", rows.Select(Group).ToList()), ("gross", sized ? true : null), ("current", current), ("von", First(from)));

    /// <summary>Footprints; silent ones carry no figure.</summary>
    public static Scene Tracks(IReadOnlyList<ScenePart> tracks, int current = -1, bool silent = false, int from = 0)
        => Draw("pfade", ("wege", tracks.Select(Group).ToList()), ("stumm", silent ? true : null), ("current", current), ("von", First(from)));

    /// <summary>Runners by the milliseconds they need.</summary>
    public static Scene Runners(IReadOnlyList<(string Name, int Ms, string Text)> runners, int current = -1, int from = 0)
        => Draw("laeufer", ("bahnen", runners.Select(r => new object[] { r.Name, Math.Max(1, r.Ms), r.Text }).ToList()), ("current", current),
            ("von", First(from)));

    /// <summary>Sheets along a path, the newest in front.</summary>
    public static Scene Sheets(IReadOnlyList<string> names, int current = 0, int from = 0)
        => Draw("blaetter", ("namen", names), ("current", current), ("von", First(from)));

    /// <summary>The thread of <see cref="ThreadStock"/> with one event marked; its place runs from 0 to 1.</summary>
    public static Scene Thread(double at, string text)
        => Draw("chronik", ("at", Math.Round(Math.Clamp(at, 0, 1), 4)), ("text", text));

    /// <param name="fresh">Place from which events are new; 1 for none.</param>
    public static string ThreadStock(IReadOnlyList<int> spans, IReadOnlyList<string> names, double fresh)
        => JsonSerializer.Serialize(new { werte = spans, namen = names, neu = Math.Round(Math.Clamp(fresh, 0, 1), 4) });

    /// <summary>A sheet that turns from before to after.</summary>
    public static Scene Turn(int fields) => Draw("wende", ("felder", Math.Max(1, fields)));

    /// <summary>A calm swarm of agents; the conspicuous ones leave it.</summary>
    public static Scene Outbreak(int agents, int left, double night, int current = -1)
        => Draw("ausbruch", ("agenten", agents), ("weg", left), ("nacht", Math.Round(Math.Clamp(night, 0, 1), 3)), ("current", current));

    /// <summary>A fingerprint whose ridges are habits, broken by the share outside duty hours.</summary>
    public static Scene Print(IReadOnlyList<ScenePart> habits, double broken, int current = -1)
        => Draw("finger", ("arten", habits.Select(Group).ToList()), ("bruch", Math.Round(Math.Clamp(broken, 0, 1), 3)), ("current", current));

    /// <summary>All swim one way, one does not.</summary>
    public static Scene Against(int grade, int place) => Draw("gegenstrom", ("grad", grade), ("platz", place % 7));

    /// <summary>One wire per rule; hits make it vibrate.</summary>
    public static Scene Wires(IReadOnlyList<(bool Active, int Hits)> wires, int current = -1, int from = 0)
        => Draw("draehte", ("draehte", wires.Select(w => new object[] { w.Active, w.Hits }).ToList()), ("current", current), ("von", First(from)));

    /// <summary>Two loose ends that nearly touch.</summary>
    public static Scene LooseEnds(int shared) => Draw("enden", ("gemeinsam", Math.Max(1, shared)));

    /// <summary>Two faces, closer the surer the double is.</summary>
    public static Scene Doubles(double closeness) => Draw("gesichter", ("naehe", Math.Round(Math.Clamp(closeness, 0, 1), 2)));

    /// <summary>A sheet that crumbles.</summary>
    public static Scene Faded { get; } = Draw("vergilbt");

    /// <summary>Two fronts run into each other.</summary>
    public static Scene Clash { get; } = Draw("stoss");

    private static object[] Group(ScenePart part)
        => part.Second is { } second ? [part.Name, part.Count, second] : [part.Name, part.Count];

    private static object[] Series(SceneSeries series) => [series.Name, series.Values];

    private static int? First(int from) => from == 0 ? null : from;

    private static Scene Draw(string picture, params (string Key, object? Value)[] entries)
    {
        var data = new Dictionary<string, object?>(StringComparer.Ordinal) { ["bild"] = picture };
        foreach (var (key, value) in entries)
        {
            if (value is not null)
            {
                data[key] = value;
            }
        }
        return new Scene("statistik", data);
    }
}
