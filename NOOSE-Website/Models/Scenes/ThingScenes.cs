using NOOSE_Website.Models.Evidence;

namespace NOOSE_Website.Models.Scenes;

/// <summary>One thing on the stage; its category helps to find its model when the name says nothing.</summary>
/// <param name="Amount">How much of it, as the row says it.</param>
public sealed record SceneThing(string Name, string? Amount = null, string? Category = null);

/// <summary>Stocks and evidence as the models of the evidence room, side by side; dinge-bild.js draws them.</summary>
public static class ThingScenes
{
    public const string Picture = "dinge";

    /// <summary>Things one drawing holds; the rest is named in words.</summary>
    public const int Limit = 12;

    /// <summary>The crate where nothing is kept.</summary>
    public static Scene Nothing => Scenes.Figure(EvidenceSymbols.Box);

    /// <param name="photo">Address of its picture, opened by a click.</param>
    public static Scene One(SceneThing thing, string? photo = null) => Draw([Row(thing)], -1, photo: photo);

    /// <summary>A thing per row; the pointed one steps forward. Later rows turn to a later dozen.</summary>
    public static Scene All(IReadOnlyList<SceneThing> things, int current = -1)
    {
        if (things.Count == 0)
        {
            return Nothing;
        }
        // always a full dozen
        var from = current < Limit ? 0 : Math.Min(current / Limit * Limit, things.Count - Limit);
        return Draw(things.Skip(from).Take(Limit).Select(Row).ToList(), current < 0 ? -1 : current - from, from: from, all: things.Count);
    }

    /// <summary>Rows that hold several things each: all of them together, those of the pointed row in front.</summary>
    /// <param name="photo">Address of a picture that belongs to the pointed row.</param>
    public static Scene Groups(IReadOnlyList<IReadOnlyList<SceneThing>> rows, int current = -1, string? photo = null)
    {
        var all = rows.SelectMany((things, row) => things.Select(thing => (Thing: thing, Row: row))).ToList();
        var lit = Enumerable.Range(0, all.Count).Where(i => all[i].Row == current).ToList();
        if (all.Count == 0 || (current >= 0 && lit.Count == 0))
        {
            return Nothing;
        }
        // no place among the first
        if (lit.Count > 0 && lit[^1] >= Limit)
        {
            return Draw(rows[current].Take(Limit).Select(Row).ToList(), -1, all: rows[current].Count, photo: photo);
        }
        return Draw(all.Take(Limit).Select(x => new object?[] { x.Thing.Name, Symbol(x.Thing), x.Thing.Amount ?? string.Empty, x.Row }).ToList(), -1,
            lit.Count > 0 ? lit : null, all: all.Count, photo: photo);
    }

    private static string Symbol(SceneThing thing) => EvidenceSymbols.Of(thing.Name, thing.Category);

    private static object?[] Row(SceneThing thing) => [thing.Name, Symbol(thing), thing.Amount ?? string.Empty];

    private static Scene Draw(IReadOnlyList<object?[]> things, int current, IReadOnlyList<int>? lit = null, int from = 0, int all = 0, string? photo = null)
    {
        var data = new Dictionary<string, object?>(StringComparer.Ordinal) { ["bild"] = Picture, ["dinge"] = things, ["current"] = current };
        void Add(string key, object? value)
        {
            if (value is not null)
            {
                data[key] = value;
            }
        }
        Add("hell", lit);
        Add("von", from > 0 ? from : null);
        Add("gesamt", all > things.Count ? all : null);
        Add("foto", Scene.LocalAddress(photo));
        return new Scene("statistik", data);
    }
}
