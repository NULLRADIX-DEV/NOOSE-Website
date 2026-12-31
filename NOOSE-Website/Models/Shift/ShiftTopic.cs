using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Scenes;

namespace NOOSE_Website.Models.Shift;

/// <summary>One topic of the shift; null lines are still loading.</summary>
/// <param name="Number">Number behind the name.</param>
/// <param name="Pressing">How many of them press.</param>
/// <param name="Total">Entries there are, for the word about the ones not shown.</param>
/// <param name="Way">The list holding all of it.</param>
/// <param name="Lead">Sentence above the lines.</param>
public sealed record ShiftTopic(string Key, string Name, IReadOnlyList<ShiftLine>? Lines, int Number, int Pressing, int Total,
    string Empty, Scene Scene, (string Name, string Href) Way, string? Lead = null)
{
    /// <summary>The lines the first screen has room for; a sentence above takes the place of one.</summary>
    public IReadOnlyList<ShiftLine>? Shown => Lines?.Take(Lead is null ? ShiftPlan.LineLimit : ShiftPlan.LineLimit - 1).ToList();

    public int Hidden => Math.Max(0, Total - (Shown?.Count ?? 0));

    /// <summary>Things as lines, each lighting its knot.</summary>
    public static List<ShiftLine> Of(ShiftPlan plan, IReadOnlyList<ShiftThing> things)
        => things.Select(t => new ShiftLine($"{t.Kind}:{t.Id}",
                new EntryView(t.Title, t.Mark, t.Word, OverviewTopics.Sentences(t.When, t.Note), t.Href, t.Pressing, plan.Path(t)), Thing: t))
            .ToList();
}
