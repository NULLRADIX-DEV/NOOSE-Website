using NOOSE_Website.Data.Entities;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Investigations;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.People;
using NOOSE_Website.Models.Records;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Models.Timeline;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Organisations;

/// <summary>The head columns the record frame reads of any organisation.</summary>
public sealed record OrgHead(string Id, string Name, string CaseNumber, Classification Classification,
    DocumentClassification Secrecy, bool Archived, DateTime? ArchivedAt, string? ArchiveReason, bool AgingDisabled,
    DateTime Changed);

/// <summary>The long texts of a person group or a party; only parties have remarks.</summary>
public sealed record OrgTexts(string? Targets, string? Description, string? Remarks = null);

/// <summary>What an organisation page has loaded beside the record itself; null is still loading or never asked.</summary>
public class OrgRecordData
{
    public IReadOnlyList<UrgentView>? Urgent { get; set; }

    /// <summary>In hierarchy order.</summary>
    public IReadOnlyList<OrgMember>? Members { get; set; }

    public IReadOnlyList<OrgAgent>? Agents { get; set; }
    public IReadOnlyList<LinkDisplay>? Conflicts { get; set; }
    public IReadOnlyList<LinkDisplay>? Alliances { get; set; }
    public IReadOnlyList<InvestigationLinkView>? Investigations { get; set; }
    public IReadOnlyList<PersonDocDisplay>? Docs { get; set; }
    public IReadOnlyList<TimelineEntry>? Timeline { get; set; }

    /// <summary>False while <see cref="Timeline"/> holds only the newest entries.</summary>
    public bool TimelineComplete { get; set; }

    public IReadOnlyList<Comment>? Comments { get; set; }
    public IReadOnlyList<FollowupItem>? Followups { get; set; }
    public IReadOnlyList<Source>? Sources { get; set; }
    public RecencySettings? Recency { get; set; }

    /// <summary>Loads that did not work out, by their key.</summary>
    public HashSet<string> Failed { get; } = new(StringComparer.Ordinal);
}

/// <summary>What facts, pictures and the search of an organisation may be made of: only what the viewer's sections show.</summary>
public abstract class OrgPicture
{
    /// <summary>Record type behind the photo addresses.</summary>
    public abstract string EntityType { get; }

    public string Name { get; init; } = string.Empty;
    public string? Kind { get; init; }
    public string? Colour { get; init; }
    public Classification Classification { get; init; }

    /// <summary>Set with the section "stammdaten", like all texts below.</summary>
    public bool Master { get; init; }

    public string? Targets { get; init; }
    public string? Description { get; init; }

    /// <summary>Title image first; empty without the section "fotos".</summary>
    public IReadOnlyList<OrgPhoto> Photos { get; init; } = [];

    /// <summary>Set with the section "mitglieder".</summary>
    public bool Members { get; init; }

    public int? Estimated { get; init; }

    /// <summary>Listed members; null where the viewer may not know the number or while loading.</summary>
    public int? MemberCount { get; init; }

    /// <summary>The title image inside the line, else the group figure.</summary>
    public Scene Image => OrgEntries.Picture(EntityType, Photos, MemberCount);

    /// <summary>The one sentence under the name: the description, else the targets.</summary>
    public string? Summary => ListWording.Summary(Description) ?? ListWording.Summary(Targets);

    /// <summary>The short values of "Stammdaten" as the viewer reads them.</summary>
    public abstract List<EntryView> MasterEntries();

    protected static void AddEntry(List<EntryView> entries, string name, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            entries.Add(new EntryView(name, More: value));
        }
    }
}

/// <summary>Turns what an organisation page has loaded into counts and the search inside the record.</summary>
public static class OrgRecordEntries
{
    /// <summary>Entries a chapter lists before the rest is only named.</summary>
    public const int ChapterLimit = OverviewTopics.RowLimit;

    public static List<EntryView> Investigations(IReadOnlyList<InvestigationLinkView> rows)
        => rows.Select(v => new EntryView(PageText.Commas(v.Display), v.Label, Href: Scene.LocalAddress(v.Href),
                Scene: Scenes.Scenes.Figure("lupe")))
            .ToList();

    /// <summary>Numbers behind the side list, read off the loaded lists; a section without its data has none.</summary>
    public static Dictionary<string, int> Counts(OrgPicture picture, OrgRecordData data,
        IReadOnlyList<ClassificationHistory>? history, IReadOnlyList<SectionLink> links)
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        void Add(string slug, int? count)
        {
            if (count is { } value && links.Any(l => l.Slug == slug))
            {
                counts[slug] = value;
            }
        }

        Add(OrgSections.Members, data.Members?.Count);
        Add(OrgSections.Agents, data.Agents?.Count);
        Add(OrgSections.Classification, history?.Count);
        Add(OrgSections.Photos, picture.Photos.Count);
        Add(OrgSections.Docs, data.Docs?.Count);
        Add(OrgSections.Relations, data.Conflicts?.Count + data.Alliances?.Count + (data.Investigations?.Count ?? 0));
        Add("quellen", data.Sources?.Count);
        Add("kommentare", data.Comments?.Count);
        // what is still to do
        Add("wiedervorlagen", data.Followups?.Count(w => !w.Done));
        // the newest few say nothing about the number
        Add(OrgSections.Timeline, data.TimelineComplete ? data.Timeline?.Count : null);
        return counts;
    }

    /// <summary>Entries of every section that has its data loaded and is shown, for the search inside the record.</summary>
    /// <param name="own">Sections only this record type has.</param>
    public static IReadOnlyList<SectionEntries> BySection(OrgPicture picture, OrgRecordData data,
        IReadOnlyList<ClassificationHistory>? history, IReadOnlyList<Tag> tags, IReadOnlyList<SectionLink> links,
        IReadOnlyDictionary<string, List<EntryView>>? own = null)
    {
        var master = picture.MasterEntries();
        if (tags.Count > 0)
        {
            master.Add(new EntryView("Tags", More: string.Join(", ", tags.Select(t => t.Name))));
        }
        var sections = new Dictionary<string, List<EntryView>>(StringComparer.Ordinal)
        {
            [OrgSections.Master] = master,
        };
        foreach (var (slug, entries) in own ?? new Dictionary<string, List<EntryView>>())
        {
            sections[slug] = entries;
        }
        if (history is not null)
        {
            sections[OrgSections.Classification] = history.Select(h => new EntryView(ClassificationDisplay.Name(h.Value),
                RecordEntries.Moment(h.Timestamp), RecordEntries.Plain(h.Justification))).ToList();
        }
        if (data.Members is { } members)
        {
            sections[OrgSections.Members] = SearchMembers(members);
        }
        if (data.Agents is { } agents)
        {
            sections[OrgSections.Agents] = OrgEntries.Agents(agents);
        }
        if (data.Conflicts is { } conflicts && data.Alliances is { } alliances)
        {
            sections[OrgSections.Relations] =
            [
                .. OrgEntries.Relations(conflicts, alliances),
                .. Investigations(data.Investigations ?? []),
            ];
        }
        if (data.Docs is { } docs)
        {
            sections[OrgSections.Docs] = OrgEntries.Docs(docs);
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

    // hundreds of members: no web per hit
    private static List<EntryView> SearchMembers(IReadOnlyList<OrgMember> members)
        => members.Select(m => new EntryView(m.Name, m.Rank,
                string.Join(", ", new[] { m.IsLead ? "Leitung" : null, m.Suspected ? "Verdacht" : null, m.CaseNumber }
                    .Where(x => !string.IsNullOrWhiteSpace(x))),
                Href: MemberList.Address(m)))
            .ToList();
}
