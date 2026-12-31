using System.Globalization;
using NOOSE_Website.Data.Entities;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Operations;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Investigations;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Records;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Models.Timeline;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Operations;

/// <summary>A log line with its mentions resolved under the viewer's rights.</summary>
public sealed record OperationLogLine(OperationLogEntry Entry, IReadOnlyList<MentionSegment> Segments);

/// <summary>What an operation page has loaded beside the record itself; null is still loading or never asked.</summary>
public sealed class OperationRecordData
{
    public IReadOnlyList<UrgentView>? Urgent { get; set; }

    /// <summary>Oldest first.</summary>
    public IReadOnlyList<OperationLogLine>? Log { get; set; }

    /// <summary>The viewer may write into the log now.</summary>
    public bool MayReport { get; set; }

    public IReadOnlyList<OperationAgent>? Agents { get; set; }
    public IReadOnlyList<LinkDisplay>? Links { get; set; }
    public IReadOnlyList<InvestigationLinkView>? Investigations { get; set; }
    public IReadOnlyList<EvidenceProtocolView>? Protocols { get; set; }
    public IReadOnlyList<TimelineEntry>? Timeline { get; set; }

    /// <summary>False while <see cref="Timeline"/> holds only the newest entries.</summary>
    public bool TimelineComplete { get; set; }

    public IReadOnlyList<Comment>? Comments { get; set; }
    public IReadOnlyList<FollowupItem>? Followups { get; set; }
    public IReadOnlyList<Source>? Sources { get; set; }
    public RecencyLevel? Recency { get; set; }

    /// <summary>Loads that did not work out, by their key.</summary>
    public HashSet<string> Failed { get; } = new(StringComparer.Ordinal);
}

/// <summary>What facts, pictures and search of an operation may use: only the viewer's sections.</summary>
public sealed class OperationPicture
{
    private OperationPicture()
    {
    }

    public string? Type { get; private init; }
    public OperationStatus Status { get; private init; }
    public DateTime? Start { get; private init; }
    public DateTime? End { get; private init; }

    /// <summary>Set with the section "stammdaten", like all texts below.</summary>
    public string? Place { get; private init; }

    public string? Expiry { get; private init; }
    public string? Result { get; private init; }
    public string? Remarks { get; private init; }
    public string? Agencies { get; private init; }
    public string? Evidence { get; private init; }

    /// <summary>Internal viewers only.</summary>
    public string? Legitimation { get; private init; }

    /// <summary>The record's texts are shown to the viewer.</summary>
    public bool Master { get; private init; }

    public static OperationPicture For(Operation operation, OperationBody? body, IReadOnlyList<SectionLink> links, bool isPartner)
    {
        var master = links.Any(l => l.Slug == OperationSections.Master);
        return new OperationPicture
        {
            Type = operation.Type,
            Status = operation.Status,
            Start = operation.Start,
            End = operation.End,
            Master = master,
            Place = master ? operation.Location : null,
            Expiry = master ? body?.Expiry : null,
            Result = master ? body?.Result : null,
            Remarks = master ? body?.Remarks : null,
            Agencies = master ? body?.InvolvedAgencies : null,
            Evidence = master ? body?.Evidence : null,
            Legitimation = master && !isPartner ? body?.Legitimation : null,
        };
    }

    /// <summary>The figure of the operation's kind.</summary>
    public Scene Figure => OperationScenes.For(Type);

    /// <summary>The one sentence under the name: the course, else how it ended.</summary>
    public string? Summary => ListWording.Summary(Expiry) ?? ListWording.Summary(Result);

    /// <summary>The course in full, unless the one sentence says it all.</summary>
    public string? Course => RecordEntries.Plain(Expiry) is { } text && text != Summary ? text : null;
}

/// <summary>Turns what an operation page has loaded into entries with their pictures; plain text only.</summary>
public static class OperationEntries
{
    /// <summary>Entries a chapter lists before the rest is only named.</summary>
    public const int ChapterLimit = OverviewTopics.RowLimit;

    /// <summary>Organisations first, then the accused, victims, everyone else.</summary>
    public static int Rank(LinkDisplay link) => link.OtherType != nameof(Person) ? 0
        : OperationInvolvedRoles.Group(link.Label) switch
        {
            OperationRoleGroup.Accused => 1,
            OperationRoleGroup.Victim => 2,
            _ => 3,
        };

    public static List<LinkDisplay> Ordered(IReadOnlyList<LinkDisplay> links)
        => links.OrderBy(Rank).ThenBy(l => l.OtherDesignation).ToList();

    /// <summary>People and organisations in page order, each with the web lighting it.</summary>
    public static List<EntryView> Involved(IReadOnlyList<LinkDisplay> links, int take = int.MaxValue)
    {
        var ordered = Ordered(links);
        var contacts = ordered.Select(l => (l.Shown, Scene.LocalAddress(l.Href))).ToList();
        return ordered.Take(take)
            .Select((l, i) => new EntryView(l.Shown, RecordTypeDisplay.Name(l.OtherType), l.Label,
                Href: Scene.LocalAddress(l.Href), Scene: RecordEntries.Web(contacts, i)))
            .ToList();
    }

    public static List<EntryView> Agents(IReadOnlyList<OperationAgent> agents, int take = int.MaxValue)
        => agents.Take(take)
            .Select(a => new EntryView(a.Agent?.Codename ?? "?", a.IsInvestigationLead ? "Ermittlungsleitung" : null,
                RankOf(a.Agent), Scene: Scenes.Scenes.Figure("gruppe")) { Agents = [NamedAgent.From(a.AgentId, a.Agent)] })
            .ToList();

    public static List<NamedAgent> Leads(IReadOnlyList<OperationAgent>? agents)
        => (agents ?? []).Where(a => a.IsInvestigationLead).Select(a => NamedAgent.From(a.AgentId, a.Agent)).ToList();

    /// <summary>"Heute, 15:20" or "22.12., 09:15".</summary>
    public static string LogMoment(DateTime utc)
    {
        var local = DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime();
        var time = local.ToString("HH:mm", CultureInfo.InvariantCulture);
        return local.Date == DateTime.Today ? $"Heute, {time}" : $"{RecordEntries.Date(utc)}, {time}";
    }

    /// <summary>The words of one line: title and, when long, the rest.</summary>
    public static (string Title, string? More) LogWords(OperationLogLine line)
    {
        var parts = NoteText.Split(line.Segments);
        var title = Flat(parts.Title);
        var rest = Flat(parts.Rest);
        if (title.Length == 0)
        {
            return (OperationLogKindDisplay.Name(line.Entry.Kind), rest.Length == 0 ? null : rest);
        }
        return (title, rest.Length == 0 ? null : rest);
    }

    /// <summary>Kind, author, addendum and place of a line.</summary>
    public static string LogSub(OperationLogEntry entry)
        => string.Join(", ", new[]
        {
            OperationLogKindDisplay.Name(entry.Kind),
            string.IsNullOrWhiteSpace(entry.AuthorName) ? "Unbekannt" : entry.AuthorName,
            entry.IsAddendum ? "Nachtrag" : null,
            entry.Location,
        }.Where(x => !string.IsNullOrWhiteSpace(x)));

    /// <summary>Newest first; the path has one knot per line.</summary>
    public static List<EntryView> Log(IReadOnlyList<OperationLogLine> lines, int take = int.MaxValue)
    {
        var shown = lines.Reverse().Take(take).ToList();
        var dates = shown.Select(l => LogMoment(l.Entry.CreatedAt)).ToList();
        return shown.Select((line, i) =>
        {
            var (title, more) = LogWords(line);
            return new EntryView(title, dates[i], LogSub(line.Entry), more, Scene: RecordEntries.Path(dates, i)) { Agents = NamedAgent.Of(line.Entry.CreatedById, line.Entry.AuthorName) };
        }).ToList();
    }

    /// <summary>The newest reports for the overview: the kind at the end of the line, who and where on the stage.</summary>
    public static List<EntryView> Recent(IReadOnlyList<OperationLogLine> lines, int take = ChapterLimit)
        => Log(lines, take).Select(e =>
        {
            var words = (e.Sub ?? string.Empty).Split(", ", 2);
            return e with { Sub = words[0], More = OverviewTopics.Sentences(e.More, words.Length > 1 ? words[1] : null) };
        }).ToList();

    /// <summary>Items and money of a protocol as things for the stage.</summary>
    public static IReadOnlyList<SceneThing> ProtocolThings(EvidenceProtocolView protocol)
    {
        var things = protocol.Items.Select(i => new SceneThing(i.Name, $"{InventoryScanRules.Number(i.Quantity)} Stück")).ToList();
        if (protocol.Cash > 0)
        {
            things.Add(new SceneThing("Bargeld", Money.Format(protocol.Cash)));
        }
        if (protocol.BlackMoney > 0)
        {
            things.Add(new SceneThing("Schwarzgeld", Money.Format(protocol.BlackMoney)));
        }
        return things;
    }

    /// <summary>Everything secured, the pointed protocol in front; one without items shows its picture.</summary>
    public static Scene ProtocolsScene(IReadOnlyList<EvidenceProtocolView> protocols, int current = -1)
    {
        var things = protocols.Select(ProtocolThings).ToList();
        return current >= 0 && things[current].Count == 0
            ? ProtocolScene(protocols[current])
            : ThingScenes.Groups(things, current, current < 0 ? null : protocols[current].Photos.FirstOrDefault()?.Url);
    }

    /// <summary>The preview of one of a protocol's pictures, else the crate.</summary>
    public static Scene ProtocolScene(EvidenceProtocolView protocol, int photo = 0)
        => protocol.Photos.Count > photo
            ? Scenes.Scenes.Photo(protocol.Photos[photo].Url, protocol.Photos[photo].OriginalName, $"Protokoll {protocol.Number}")
            : Scenes.Scenes.Figure("kiste");

    public static string ProtocolTitle(EvidenceProtocolView protocol)
        => $"Protokoll {protocol.Number}, {EvidenceOriginDisplay.Name(protocol.Origin)}";

    /// <summary>The vehicle, else the person.</summary>
    public static string? ProtocolSubject(EvidenceProtocolView protocol)
    {
        if (protocol.Origin != EvidenceOrigin.Vehicle)
        {
            return protocol.PersonDisplay.TrimToNull();
        }
        return string.IsNullOrWhiteSpace(protocol.LicensePlate) && string.IsNullOrWhiteSpace(protocol.VehicleName)
            ? null
            : EvidenceProtocolText.Vehicle(protocol.LicensePlate, protocol.VehicleName);
    }

    private static string? ProtocolContent(EvidenceProtocolView protocol)
    {
        var items = EvidenceProtocolText.Total(protocol.Items) is { } total
            ? $"{total}: {EvidenceProtocolText.Items(protocol.Items, EvidenceProtocolText.ShownItems)} {EvidenceProtocolText.More(protocol.Items)}".TrimEnd()
            : null;
        var text = string.Join(". ", new[] { items, EvidenceProtocolText.MoneyLine(protocol.Cash, protocol.BlackMoney) }
            .Where(x => !string.IsNullOrWhiteSpace(x)));
        return text.Length == 0 ? null : text;
    }

    /// <summary>Each protocol leads to where it is kept.</summary>
    public static List<EntryView> Protocols(string operationId, IReadOnlyList<EvidenceProtocolView> protocols, int take = int.MaxValue)
    {
        var address = $"/operationen/{Uri.EscapeDataString(operationId)}?tab={OperationSections.Protocols}";
        return protocols.Take(take)
            .Select((p, i) => new EntryView(ProtocolTitle(p), RecordEntries.Moment(p.SecuredAt), ProtocolSubject(p), ProtocolContent(p),
                address, Scene: ProtocolsScene(protocols, i)))
            .ToList();
    }

    /// <summary>"Was kam dabei heraus?": outcome, grounds, agencies and the notes.</summary>
    public static List<EntryView> Result(OperationPicture picture, IReadOnlyList<Tag> tags)
    {
        var entries = new List<EntryView>();
        if (picture.Master)
        {
            entries.Add(new EntryView("Ergebnis", More: RecordEntries.Plain(picture.Result) ?? "Steht noch nicht fest."));
            Add("Grundlage", picture.Legitimation);
            Add("Beteiligte Behörden", picture.Agencies);
            Add("Beweismittel", picture.Evidence);
            Add("Bemerkungen", picture.Remarks);
        }
        if (tags.Count > 0)
        {
            entries.Add(new EntryView("Tags", More: string.Join(", ", tags.Select(t => t.Name))));
        }
        return entries;

        void Add(string name, string? text)
        {
            if (RecordEntries.Plain(text) is { } plain)
            {
                entries.Add(new EntryView(name, More: plain));
            }
        }
    }

    /// <summary>The short values of "Stammdaten".</summary>
    public static List<EntryView> Master(OperationPicture picture)
    {
        var entries = new List<EntryView>();
        if (!picture.Master)
        {
            return entries;
        }
        Add("Art", picture.Type);
        Add("Status", OperationStatusDisplay.Name(picture.Status));
        Add("Ort", picture.Place);
        Add("Beginn", OperationFacts.Moment(picture.Start));
        Add("Ende", OperationFacts.Moment(picture.End));
        return entries;

        void Add(string name, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                entries.Add(new EntryView(name, value, Scene: picture.Figure));
            }
        }
    }

    /// <summary>Numbers behind the side list, read off the loaded lists; a section without its data has none.</summary>
    public static Dictionary<string, int> Counts(OperationRecordData data, IReadOnlyList<ClassificationHistory>? history,
        IReadOnlyList<SectionLink> links)
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        void Add(string slug, int? count)
        {
            if (count is { } value && links.Any(l => l.Slug == slug))
            {
                counts[slug] = value;
            }
        }

        Add("einstufung", history?.Count);
        Add(OperationSections.Log, data.Log?.Count);
        // partial count misleads
        Add(OperationSections.Timeline, data.TimelineComplete ? data.Timeline?.Count : null);
        Add("kommentare", data.Comments?.Count);
        Add("wiedervorlagen", data.Followups?.Count(w => !w.Done));
        Add(OperationSections.Agents, data.Agents?.Count);
        Add(OperationSections.Involved, data.Links?.Count + (data.Investigations?.Count ?? 0));
        Add(OperationSections.Protocols, data.Protocols?.Count);
        Add("quellen", data.Sources?.Count);
        return counts;
    }

    /// <summary>Entries of every section that has its data loaded and is shown, for the search inside the record.</summary>
    public static IReadOnlyList<SectionEntries> BySection(string operationId, OperationPicture picture, OperationRecordData data,
        IReadOnlyList<ClassificationHistory>? history, IReadOnlyList<Tag> tags, IReadOnlyList<SectionLink> links)
    {
        var sections = new Dictionary<string, List<EntryView>>(StringComparer.Ordinal)
        {
            [OperationSections.Master] = [.. Master(picture), .. Result(picture, tags), .. Text("Ablauf", picture.Expiry)],
        };
        if (history is not null)
        {
            sections["einstufung"] = history.Select(h => new EntryView(ClassificationDisplay.Name(h.Value),
                RecordEntries.Moment(h.Timestamp), RecordEntries.Plain(h.Justification))).ToList();
        }
        if (data.Log is { } log)
        {
            sections[OperationSections.Log] = Log(log);
        }
        if (data.Timeline is { } timeline)
        {
            sections[OperationSections.Timeline] = RecordEntries.Timeline(timeline);
        }
        if (data.Comments is { } comments)
        {
            sections["kommentare"] = RecordEntries.Comments(comments);
        }
        if (data.Followups is { } followups)
        {
            sections["wiedervorlagen"] = RecordEntries.Followups(followups);
        }
        if (data.Agents is { } agents)
        {
            sections[OperationSections.Agents] = Agents(agents);
        }
        if (data.Links is { } linked)
        {
            sections[OperationSections.Involved] =
            [
                .. Involved(linked),
                .. (data.Investigations ?? []).Select(v => new EntryView(PageText.Commas(v.Display), v.Label, Href: Scene.LocalAddress(v.Href))),
            ];
        }
        if (data.Protocols is { } protocols)
        {
            sections[OperationSections.Protocols] = Protocols(operationId, protocols);
        }
        if (data.Sources is { } sources)
        {
            sections["quellen"] = RecordEntries.Sources(sources);
        }

        // visible sections only
        return links.Where(l => sections.ContainsKey(l.Slug))
            .Select(l => new SectionEntries(l, sections[l.Slug]))
            .ToList();
    }

    private static IEnumerable<EntryView> Text(string name, string? text)
        => RecordEntries.Plain(text, int.MaxValue) is { } plain ? [new EntryView(name, More: plain)] : [];

    private static string RankOf(Agent? agent)
        => agent?.PartnerAgency is { } agency
            ? PageText.Commas(PartnerUnitDisplay.OfAccount(agency, agent.PartnerUnitId))
            : RankDisplay.Name(agent?.Rank);

    private static string Flat(IReadOnlyList<MentionSegment> segments)
        => string.Join(' ', string.Concat(segments.Select(s => s.Hidden ? MentionService.ClassifiedLabel : s.Text))
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
