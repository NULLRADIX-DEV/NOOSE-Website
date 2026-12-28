using NOOSE_Website.Models.Nr;

namespace NOOSE_Website.Models.Records;

/// <summary>Turns the chapters of a file into the topics of its overview.</summary>
public static class FileTopics
{
    // chapters that take a fixed place
    private static readonly string[] _course = ["verlauf", "ablauf"];
    private static readonly string[] _profile = ["stand", "profil"];
    private const string Tasks = "aufgaben";

    /// <summary>What happened first, what waits second, the profile last; the others keep their order.</summary>
    /// <param name="urgent">Null while loading and where the file has no such lines.</param>
    public static List<OverviewTopic> For(FileView view, IReadOnlyList<FileChapter> chapters, IReadOnlyList<UrgentView>? urgent, bool loaded)
    {
        var rest = OverviewTopics.Split(view.Facts).Others;
        var topics = new List<OverviewTopic>();
        var course = chapters.FirstOrDefault(c => _course.Contains(c.Key));
        if (course is not null)
        {
            topics.Add(OverviewTopics.Happened(course.Entries, course.Empty, view.Scene, Whole(course.Links)));
        }
        var tasks = chapters.FirstOrDefault(c => c.Key == Tasks);
        if (urgent is not null || !loaded || tasks is not null)
        {
            var later = course?.Links.FirstOrDefault(l => l.Slug == "wiedervorlagen");
            var way = tasks?.Links.FirstOrDefault() ?? (later is null ? null : later with { Name = "Alle Wiedervorlagen" });
            // the pressing ones already stand among the lines
            topics.Add(OverviewTopics.Waiting(tasks is not null ? urgent ?? [] : urgent, rest, way, tasks?.Entries?.Where(e => !e.Urgent)));
        }
        topics.AddRange(chapters.Where(c => c != course && c != tasks && !_profile.Contains(c.Key))
            .Select(c => new OverviewTopic(c.Key, c.Name, c.Entries, c.Empty, c.Scene, c.Links.FirstOrDefault(), Lead: c.Lead)));

        var profile = chapters.FirstOrDefault(c => _profile.Contains(c.Key));
        List<EntryView> facts = [.. OverviewTopics.Lines(rest), new EntryView(view.Alias, "Akte")];
        topics.Add(new OverviewTopic(OverviewTopics.Profile, "Eckdaten",
            profile is { Entries: null } ? null : [.. facts, .. profile?.Entries ?? []],
            string.Empty, profile?.Scene ?? view.Scene, profile?.Links.FirstOrDefault()));
        return topics;
    }

    private static SectionLink? Whole(IReadOnlyList<SectionLink> links)
        => links.FirstOrDefault(l => l.Slug == "historie") is { } timeline
            ? timeline with { Name = "Ganzer Zeitstrahl" }
            : links.Count > 0 ? links[0] : null;
}
