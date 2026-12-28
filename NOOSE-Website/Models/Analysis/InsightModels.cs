using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Scenes;

namespace NOOSE_Website.Models.Analysis;

/// <summary>One short line beside the drawing: the figure, what it counts and a remark at the end.</summary>
/// <param name="Href">Local address; without one the line is text.</param>
public sealed record InsightRow(string Figure, string Name, string? End = null, string? Href = null, PreviewView? Preview = null,
    bool Urgent = false, Scene? Scene = null);

/// <summary>Every line of a topic as a list of its own.</summary>
public sealed record InsightList(string Title, string Way, string Placeholder, IReadOnlyList<RowView> Rows);

/// <summary>One look at a page's question: a sentence, the drawing and a few lines.</summary>
/// <param name="Scenes">The drawing with nothing pointed at, one per page of lines or one for all.</param>
public sealed record InsightTopic(string Key, string Name, string Sentence, IReadOnlyList<InsightRow> Rows, IReadOnlyList<Scene> Scenes)
{
    public PreviewView? Preview { get; init; }

    /// <summary>A quiet line below the rows.</summary>
    public string? Note { get; init; }

    /// <summary>Figures all drawings of the topic share.</summary>
    public string? Stock { get; init; }

    /// <summary>Figures are amounts of money.</summary>
    public bool Wide { get; init; }

    public InsightList? All { get; init; }

    /// <summary>Leads out of the statistics.</summary>
    public (string Label, string Href)? Way { get; init; }

    public int Pages => Math.Max(1, (Rows.Count + Insight.PageSize - 1) / Insight.PageSize);

    public Scene SceneOf(int page) => Scenes[Math.Clamp(page, 0, Scenes.Count - 1)];

    /// <summary>The lines of one page with their place in the whole.</summary>
    public IEnumerable<(int Index, InsightRow Row)> RowsOf(int page)
        => Rows.Select((row, i) => (Index: i, Row: row)).Skip(page * Insight.PageSize).Take(Insight.PageSize);
}

/// <summary>A page of statistics: its question and the looks at it.</summary>
public sealed record InsightView(string Question, IReadOnlyList<InsightTopic> Topics)
{
    /// <summary>The topic of a <c>?thema=</c> value, else the first.</summary>
    public InsightTopic Topic(string? key) => Topics.FirstOrDefault(t => t.Key == key) ?? Topics[0];
}

/// <summary>Puts lines and drawings together.</summary>
public static class Insight
{
    /// <summary>Lines beside one drawing.</summary>
    public const int PageSize = 7;

    /// <summary>One drawing holds every line.</summary>
    public static InsightTopic Whole(string key, string name, string sentence, IReadOnlyList<InsightRow> rows, Func<int, Scene> draw)
        => new(key, name, sentence, rows.Select((row, i) => row with { Scene = draw(i) }).ToList(), [draw(-1)]);

    /// <summary>One drawing per page of lines; <paramref name="draw"/> gets the page's items, the chosen one and the first place.</summary>
    public static InsightTopic Paged<T>(string key, string name, string sentence, IReadOnlyList<T> items, Func<T, InsightRow> line,
        Func<IReadOnlyList<T>, int, int, Scene> draw)
    {
        var rows = new List<InsightRow>(items.Count);
        var scenes = new List<Scene>();
        for (var from = 0; from < items.Count; from += PageSize)
        {
            var page = items.Skip(from).Take(PageSize).ToList();
            scenes.Add(draw(page, -1, from));
            rows.AddRange(page.Select((item, i) => line(item) with { Scene = draw(page, i, from) }));
        }
        return scenes.Count == 0 ? Nothing(key, name, sentence) : new InsightTopic(key, name, sentence, rows, scenes);
    }

    /// <summary>Zero is a sentence, not an empty drawing.</summary>
    public static InsightTopic Nothing(string key, string name, string sentence) => new(key, name, sentence, [], [AnalysisScenes.Quiet]);
}
