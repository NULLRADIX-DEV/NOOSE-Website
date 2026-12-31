using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Scenes;

namespace NOOSE_Website.Models.Nr;

/// <summary>One group of a catalogue.</summary>
public sealed record ShelfView(string Key, string Name, IReadOnlyList<ShelfLine> Lines);

/// <summary>One position of a catalogue; everything else unfolds below its line.</summary>
/// <param name="Text">What somebody wrote about it, plain text.</param>
/// <param name="Way">The record behind the position, a local address.</param>
public sealed record ShelfLine(string Id, EntryView Entry, IReadOnlyList<FactView> Facts, string? Text = null, (string Label, string Href)? Way = null);

/// <summary>One agent's glass: how much of a limit is used up.</summary>
/// <param name="Figure">What is left, in front of the name.</param>
/// <param name="End">A short remark behind the name.</param>
public sealed record GlassLine(string AgentId, string Name, string Figure, string End, double Used, double Limit, bool Urgent, string Href,
    PreviewView Preview)
{
    /// <summary>Set for food and drink: an apple or a glass of whole pieces.</summary>
    public FoodKind? Kind { get; init; }
}

/// <summary>One kind of glass, each with its own rows.</summary>
public sealed record GlassTopic(string Key, string Name, IReadOnlyList<GlassLine> Lines);

/// <summary>Finds and pages the glasses of a page.</summary>
public static class GlassPaging
{
    /// <summary>Glasses beside each other.</summary>
    public const int PageSize = 7;

    public static IReadOnlyList<GlassLine> Found(GlassTopic topic, string? search)
        => string.IsNullOrWhiteSpace(search) ? topic.Lines
            : topic.Lines.Where(l => l.Name.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();

    public static int Pages(int lines) => Math.Max(1, (lines + PageSize - 1) / PageSize);

    /// <summary>The glasses of one page, the chosen one lit.</summary>
    public static Scene Draw(IReadOnlyList<GlassLine> page, int current = -1)
        => page.Count == 0 ? AnalysisScenes.Quiet
            : page.All(l => l.Kind is not null)
                ? MoneyScenes.Larder(page.Select(l => new LarderPart(l.Name, (int)(l.Limit - l.Used), (int)l.Limit, l.Kind == FoodKind.Drink)).ToList(), current)
            : AnalysisScenes.Left(page.Select(l => (l.Name, l.Used, l.Limit)).ToList(), current);
}

/// <summary>One line of a request while it is decided.</summary>
/// <param name="Note">Price or kind, a short remark.</param>
public sealed record DecisionLine(string Id, string Name, string Note, int Requested);

/// <summary>What the chosen quantities would mean.</summary>
/// <param name="TooMuch">Goes beyond budget or limit and needs a reason.</param>
/// <param name="Nothing">Not one piece is left.</param>
public sealed record DecisionVerdict(string Sentence, bool TooMuch, bool Nothing);

/// <summary>The decision as the sheet hands it on.</summary>
public sealed record DecisionDraft(bool Approved, Dictionary<string, int> Quantities, string? Note, string? OverrunReason);

/// <summary>What waits next on a request, for who may do it.</summary>
public enum RequestStep
{
    None,
    /// <summary>Approve or reject.</summary>
    Decide,
    /// <summary>Approve what was rejected.</summary>
    DecideAgain,
    /// <summary>Pay or hand out.</summary>
    Fulfil,
    /// <summary>The requester may still add something.</summary>
    AddNote,
}
