using NOOSE_Website.Data.Entities;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.DrugRoutes;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Investigations;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Organisations;
using NOOSE_Website.Models.People;
using NOOSE_Website.Models.Records;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Models.Timeline;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Factions;

/// <summary>What a faction page has loaded beside the record itself; null is still loading or never asked.</summary>
public sealed class FactionRecordData
{
    public IReadOnlyList<UrgentView>? Urgent { get; set; }

    /// <summary>In hierarchy order.</summary>
    public IReadOnlyList<OrgMember>? Members { get; set; }

    public IReadOnlyList<OrgAgent>? Agents { get; set; }
    public IReadOnlyList<DrugRoute>? Routes { get; set; }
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

/// <summary>What facts, pictures and the search of a faction may be made of: only what the viewer's sections show.</summary>
public sealed class FactionPicture
{
    private FactionPicture()
    {
    }

    public string Name { get; private init; } = string.Empty;
    public string? Kind { get; private init; }
    public string? Colour { get; private init; }
    public Classification Classification { get; private init; }

    /// <summary>Set with the section "stammdaten", like all texts below.</summary>
    public string? Radio { get; private init; }

    public string? Darkchat { get; private init; }
    public string? IssuingTimes { get; private init; }
    public string? Estate { get; private init; }
    public string? Targets { get; private init; }
    public string? Description { get; private init; }
    public IReadOnlyList<string> Ranks { get; private init; } = [];
    public bool Master { get; private init; }

    /// <summary>Set with the section "bestaende".</summary>
    public IReadOnlyList<OrgStock> Weapons { get; private init; } = [];

    public IReadOnlyList<OrgStock> Inventory { get; private init; } = [];

    /// <summary>Title image first; empty without the section "fotos".</summary>
    public IReadOnlyList<OrgPhoto> Photos { get; private init; } = [];

    /// <summary>Set with the section "gefaehrdung".</summary>
    public bool Hazard { get; private init; }

    public int? Score { get; private init; }
    public int? Confidence { get; private init; }

    /// <summary>Set with the section "mitglieder".</summary>
    public bool Members { get; private init; }

    public int? Estimated { get; private init; }

    /// <summary>Listed members; null without the section or while loading.</summary>
    public int? MemberCount { get; private init; }

    public static FactionPicture For(Faction faction, FactionBody? body, IReadOnlyList<SectionLink> links, int? listed = null)
    {
        bool Shows(string slug) => links.Any(l => l.Slug == slug);
        var master = Shows(FactionSections.Master);
        var stock = Shows(FactionSections.Stock);
        var hazard = Shows(FactionSections.Hazard);
        var members = Shows(FactionSections.Members);
        return new FactionPicture
        {
            Name = faction.Name,
            Kind = faction.Kind,
            Colour = FactionFieldFormat.IsColour(faction.RecognitionColor) ? faction.RecognitionColor?.Trim() : null,
            Classification = faction.Classification,
            Master = master,
            Radio = master ? faction.Radio : null,
            Darkchat = master ? faction.Darkchat : null,
            IssuingTimes = master ? faction.IssuingTimes : null,
            Estate = master ? body?.Estate : null,
            Targets = master ? body?.Targets : null,
            Description = master ? body?.Description : null,
            Ranks = master ? (body?.Ranks ?? []).OrderBy(r => r.Order).Select(r => r.Designation).ToList() : [],
            Weapons = stock ? (body?.WeaponStock ?? []).Select(w => new OrgStock(w.Designation, w.Quantity)).ToList() : [],
            Inventory = stock ? (body?.Inventory ?? []).Select(i => new OrgStock(i.Designation, i.Quantity)).ToList() : [],
            Photos = Shows(FactionSections.Photos)
                ? faction.Photos.OrderByDescending(p => p.IsTitleImage).ThenBy(p => p.CreatedAt)
                    .Select(p => new OrgPhoto(p.Id, p.OriginalName, p.CreatedAt, p.IsTitleImage)).ToList()
                : [],
            Hazard = hazard,
            Score = hazard && !faction.IsStateFaction ? faction.ThreatScore : null,
            Confidence = hazard && !faction.IsStateFaction ? faction.ThreatConfidence : null,
            Members = members,
            Estimated = members ? faction.EstimatedMemberCount : null,
            MemberCount = members ? listed : null,
        };
    }

    /// <summary>The title image inside the line, else the group figure.</summary>
    public Scene Image => OrgEntries.Picture(nameof(Faction), Photos, MemberCount);

    /// <summary>The one sentence under the name: the description, else the targets.</summary>
    public string? Summary => ListWording.Summary(Description) ?? ListWording.Summary(Targets);
}

/// <summary>Turns what a faction page has loaded into entries with their pictures; plain text only.</summary>
public static class FactionEntries
{
    /// <summary>Entries a chapter lists before the rest is only named.</summary>
    public const int ChapterLimit = 8;

    public static List<OrgMember> Members(IEnumerable<FactionMember> members)
        => members.Select(m => new OrgMember(m.Id, m.PersonId, m.Person?.Name ?? "?", m.Person?.CaseNumber ?? string.Empty,
                m.Rank, m.IsLead, m.Status == FactionMemberStatus.Suspected, m.CreatedAt))
            .ToList();

    public static List<OrgAgent> Agents(IEnumerable<FactionAgent> agents)
        => agents.Select(a => new OrgAgent(a.Id, a.AgentId, a.Agent?.Codename ?? "?", RankName(a.Agent), a.IsInvestigationLead))
            .ToList();

    private static string RankName(Agent? agent)
        => agent?.PartnerAgency is { } agency
            ? PartnerUnitDisplay.OfAccount(agency, agent.PartnerUnitId)
            : RankDisplay.Name(agent?.Rank);

    /// <summary>The short values of "Stammdaten" as the viewer reads them.</summary>
    public static List<EntryView> Master(FactionPicture picture)
    {
        var entries = new List<EntryView>();
        if (!picture.Master)
        {
            return entries;
        }
        Add("Art", picture.Kind);
        Add("Funk", picture.Radio);
        Add("Darkchat", picture.Darkchat);
        Add("Aufstellungszeiten", picture.IssuingTimes);
        Add("Anwesen", RecordEntries.Plain(picture.Estate));
        Add("Ziele", RecordEntries.Plain(picture.Targets));
        Add("Beschreibung", RecordEntries.Plain(picture.Description));
        if (picture.Ranks.Count > 0)
        {
            entries.Add(new EntryView("Ränge", More: string.Join(", ", picture.Ranks)));
        }
        return entries;

        void Add(string name, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                entries.Add(new EntryView(name, More: value));
            }
        }
    }

    public static List<EntryView> Stock(FactionPicture picture, IReadOnlyList<DrugRoute>? routes)
        =>
        [
            .. OrgEntries.Stock(picture.Weapons, "Waffe"),
            .. OrgEntries.Stock(picture.Inventory, "Gegenstand"),
            .. OrgEntries.Routes(routes ?? []),
        ];

    public static List<EntryView> Investigations(IReadOnlyList<InvestigationLinkView> rows)
        => rows.Select(v => new EntryView(v.Display, v.Label, Href: Scene.LocalAddress(v.Href), Scene: Scenes.Scenes.Figure("lupe")))
            .ToList();

    /// <summary>Numbers behind the side list, read off the loaded lists; a section without its data has none.</summary>
    public static Dictionary<string, int> Counts(FactionPicture picture, FactionRecordData data,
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

        Add(FactionSections.Members, data.Members?.Count);
        Add(FactionSections.Agents, data.Agents?.Count);
        Add(FactionSections.Stock, data.Routes is { } routes ? picture.Weapons.Count + picture.Inventory.Count + routes.Count : null);
        Add(FactionSections.Classification, history?.Count);
        Add(FactionSections.Photos, picture.Photos.Count);
        Add(FactionSections.Docs, data.Docs?.Count);
        Add(FactionSections.Relations, data.Conflicts?.Count + data.Alliances?.Count + (data.Investigations?.Count ?? 0));
        Add("quellen", data.Sources?.Count);
        Add("kommentare", data.Comments?.Count);
        // what is still to do
        Add("wiedervorlagen", data.Followups?.Count(w => !w.Done));
        // the newest few say nothing about the number
        Add(FactionSections.Timeline, data.TimelineComplete ? data.Timeline?.Count : null);
        return counts;
    }

    /// <summary>Entries of every section that has its data loaded and is shown, for the search inside the record.</summary>
    public static IReadOnlyList<SectionEntries> BySection(FactionPicture picture, FactionRecordData data,
        IReadOnlyList<ClassificationHistory>? history, IReadOnlyList<Tag> tags, IReadOnlyList<SectionLink> links)
    {
        var master = Master(picture);
        if (tags.Count > 0)
        {
            master.Add(new EntryView("Tags", More: string.Join(", ", tags.Select(t => t.Name))));
        }
        var sections = new Dictionary<string, List<EntryView>>(StringComparer.Ordinal)
        {
            [FactionSections.Master] = master,
            [FactionSections.Stock] = Stock(picture, data.Routes),
        };
        if (history is not null)
        {
            sections[FactionSections.Classification] = history.Select(h => new EntryView(ClassificationDisplay.Name(h.Value),
                RecordEntries.Date(h.Timestamp), RecordEntries.Plain(h.Justification))).ToList();
        }
        if (data.Members is { } members)
        {
            sections[FactionSections.Members] = SearchMembers(members);
        }
        if (data.Agents is { } agents)
        {
            sections[FactionSections.Agents] = OrgEntries.Agents(agents);
        }
        if (data.Conflicts is { } conflicts && data.Alliances is { } alliances)
        {
            sections[FactionSections.Relations] =
            [
                .. OrgEntries.Relations(conflicts, alliances),
                .. Investigations(data.Investigations ?? []),
            ];
        }
        if (data.Docs is { } docs)
        {
            sections[FactionSections.Docs] = OrgEntries.Docs(docs);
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
            sections[FactionSections.Timeline] = RecordEntries.Timeline(timeline);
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
