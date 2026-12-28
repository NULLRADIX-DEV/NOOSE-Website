using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Organisations;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Records;

/// <summary>One chapter of a file's overview; null entries are still loading.</summary>
public sealed record FileChapter(string Key, string Name, string Heading, Scene Scene, IReadOnlyList<EntryView>? Entries,
    string Empty, IReadOnlyList<SectionLink> Links, string? Lead = null);

/// <summary>What the overview of a file shows, built from what the viewer may see.</summary>
public sealed record FileView(Scene Scene, string Alias, string? Summary, IReadOnlyList<FactView> Facts)
{
    /// <summary>Agents named in the summary.</summary>
    public IReadOnlyList<NamedAgent> Agents { get; init; } = [];
}

/// <summary>Turns what a file page has loaded into entries, counts and the search inside the record; plain text only.</summary>
public static class FileRecordEntries
{
    /// <summary>Entries a chapter lists before the rest is only named.</summary>
    public const int ChapterLimit = OverviewTopics.RowLimit;

    /// <summary>A chapter's entries; a failed load shows none instead of loading for ever.</summary>
    public static IReadOnlyList<EntryView>? Settled(IReadOnlyList<EntryView>? entries, bool failed)
    {
        if (entries is not null)
        {
            return entries;
        }
        if (failed)
        {
            return [];
        }
        return null;
    }

    /// <summary>The tags as one entry.</summary>
    public static EntryView TagEntry(IReadOnlyList<Tag> tags) => new("Tags", More: string.Join(", ", tags.Select(t => t.Name)));

    // people and organisations first, files after them
    private static readonly string[] _typeOrder =
    [
        "Person", "PersonDoc", "Observation", "Operation", "Case", "Document", "Taskforce", "Faction",
        "PersonGroup", "Party", "DrugRoute", "Law", "Warrant", "RegulationParagraph", "Agent", "Job", "Bewerbung",
        "Meeting", "MeetingAgendaItem", "Hinweis", "Ticket", "Presentation",
    ];

    /// <summary>Links in the order of their record types.</summary>
    public static List<LinkDisplay> Ordered(IEnumerable<LinkDisplay> links)
        => links.Where(l => !l.Automatic)
            .OrderBy(l => Array.IndexOf(_typeOrder, l.OtherType) is var i && i >= 0 ? i : int.MaxValue)
            .ThenBy(l => l.OtherType, StringComparer.Ordinal)
            .ToList();

    /// <summary>The web around the file with every linked record, the chosen one lit.</summary>
    public static Scene Web(IReadOnlyList<LinkDisplay> links, int current)
        => RecordEntries.Web(links.Select(l => (l.OtherDesignation, Scene.LocalAddress(l.Href))).ToList(), current);

    /// <summary>Linked records, each lighting its place in the web.</summary>
    public static List<EntryView> Links(IReadOnlyList<LinkDisplay> ordered, int take = int.MaxValue)
        => ordered.Take(take)
            .Select((l, i) => new EntryView(l.OtherDesignation, RecordTypeDisplay.Name(l.OtherType), l.Label,
                Href: Scene.LocalAddress(l.Href), Scene: Web(ordered, i)))
            .ToList();

    /// <summary>Numbers behind the side list; a section without its data has none.</summary>
    public static Dictionary<string, int> Counts(FileRecordData data, IReadOnlyList<ClassificationHistory>? history,
        IReadOnlyList<SectionLink> links, IReadOnlyDictionary<string, int?> own)
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        void Add(string slug, int? count)
        {
            if (count is { } value && links.Any(l => l.Slug == slug))
            {
                counts[slug] = value;
            }
        }

        foreach (var (slug, count) in own)
        {
            Add(slug, count);
        }
        Add(OrgSections.Classification, history?.Count);
        Add("quellen", data.Sources?.Count);
        Add("kommentare", data.Comments?.Count);
        // what is still to do
        Add("wiedervorlagen", data.Followups?.Count(w => !w.Done));
        // the newest few say nothing about the number
        Add(OrgSections.Timeline, data.TimelineComplete ? data.Timeline?.Count : null);
        return counts;
    }

    /// <summary>Entries of every shown section that has its data, for the search inside the record.</summary>
    /// <param name="own">Sections only this record type has.</param>
    public static IReadOnlyList<SectionEntries> BySection(FileRecordData data, IReadOnlyList<ClassificationHistory>? history,
        IReadOnlyList<SectionLink> links, IReadOnlyDictionary<string, List<EntryView>> own)
    {
        var sections = new Dictionary<string, List<EntryView>>(own, StringComparer.Ordinal);
        if (history is not null)
        {
            sections[OrgSections.Classification] = history.Select(h => new EntryView(ClassificationDisplay.Name(h.Value),
                RecordEntries.Moment(h.Timestamp), RecordEntries.Plain(h.Justification))).ToList();
        }
        if (data.Comments is { } comments)
        {
            sections["kommentare"] = RecordEntries.Comments(comments);
        }
        if (data.Followups is { } followups)
        {
            sections["wiedervorlagen"] = RecordEntries.Followups(followups);
        }
        if (data.Sources is { } sources)
        {
            sections["quellen"] = RecordEntries.Sources(sources);
        }
        if (data.Timeline is { } timeline)
        {
            sections[OrgSections.Timeline] = RecordEntries.Timeline(timeline);
        }

        // a section the viewer does not get is never searched
        return links.Where(l => sections.ContainsKey(l.Slug))
            .Select(l => new SectionEntries(l, sections[l.Slug]))
            .ToList();
    }

    /// <summary>The links of one side-list group, a section cut short named with its number.</summary>
    public static List<SectionLink> Group(IReadOnlyList<SectionLink> links, string group,
        params (string Slug, int Total, string Word)[] cut)
        => links.Where(l => l.Group == group && l.Slug != OrgSections.Edit)
            .Select(l =>
            {
                var more = cut.FirstOrDefault(c => c.Slug == l.Slug && c.Total > ChapterLimit);
                return more.Slug is null ? l : l with { Name = $"Alle {more.Total} {more.Word}" };
            })
            .ToList();
}
