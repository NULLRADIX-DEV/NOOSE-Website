using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Recruiting;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;

namespace NOOSE_Website.Models.Recruiting;

/// <summary>What the page of an application shows besides the application itself.</summary>
/// <param name="Sources">Null when they failed to load.</param>
public sealed record ApplicationTopicData(IReadOnlyList<BewerbungTestAssignment> Attempts, ApplicationRatingView? Rating,
    IReadOnlyList<Source>? Sources, string? DecisionNote, IReadOnlyList<ApplicationHint> Hints);

/// <summary>What happened to an application so far.</summary>
public static class ApplicationTopics
{
    /// <summary>Every step with its moment, newest first.</summary>
    public static IReadOnlyList<EntryView> Course(Bewerbung b, ApplicationTopicData data)
    {
        var steps = new List<(DateTime At, string Title, string? By, string? More)> { (b.SubmittedAt, "Bewerbung eingegangen", null, null) };
        foreach (var a in data.Attempts)
        {
            var title = a.Test?.Title ?? "Test";
            steps.Add((a.CreatedAt, "Test zugewiesen", a.AssignedByName, title));
            if (a.CompletedAt is { } done)
            {
                steps.Add((done, "Test abgegeben", null, title));
            }
            if (a.GradedAt is { } graded)
            {
                steps.Add((graded, "Test korrigiert", a.GradedByName, title));
            }
        }
        if (BewerbungStatusDisplay.IsTerminal(b.Status) && b.DecidedAt is { } decided)
        {
            steps.Add((decided, $"Bewerbung {BewerbungStatusDisplay.Name(b.Status).ToLowerInvariant()}", b.DecidedByName, data.DecisionNote));
        }
        return steps.OrderByDescending(s => s.At)
            .Select(s => new EntryView(s.Title, RecordEntries.Moment(s.At), s.By, s.More))
            .ToList();
    }
}
