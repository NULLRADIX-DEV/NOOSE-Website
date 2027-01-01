using NOOSE_Website.Data.Entities;
using NOOSE_Website.Data.Entities.DrugRoutes;
using NOOSE_Website.Data.Entities.Operations;
using NOOSE_Website.Models.Activities;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Informants;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.People;
using NOOSE_Website.Models.Records;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Organisations;

/// <summary>One allocated agent of an organisation.</summary>
public sealed record OrgAgent(string Id, string AgentId, string Name, string Rank, bool IsLead);

/// <summary>One line of a stock list.</summary>
public sealed record OrgStock(string Designation, string? Quantity);

/// <summary>One gallery photo.</summary>
public sealed record OrgPhoto(string Id, string Name, DateTime CreatedAt, bool IsTitle);

/// <summary>Entries the pages of an organisation build from what they loaded; plain text only.</summary>
public static class OrgEntries
{
    public static List<EntryView> Agents(IReadOnlyList<OrgAgent> agents, int take = int.MaxValue, string lead = "Ermittlungsleitung")
        => agents.Take(take)
            .Select(a => new EntryView(a.Name, a.IsLead ? lead : null, a.Rank, Scene: Scenes.Scenes.Figure("gruppe")) { Agents = [new(a.AgentId, a.Name)] })
            .ToList();

    /// <summary>Rank of an allocated account, a partner's by its agency.</summary>
    public static string RankName(Agent? agent)
        => agent?.PartnerAgency is { } agency
            ? PageText.Commas(PartnerUnitDisplay.OfAccount(agency, agent.PartnerUnitId))
            : RankDisplay.Name(agent?.Rank);

    public static List<NamedAgent> Leads(IReadOnlyList<OrgAgent>? agents)
        => (agents ?? []).Where(a => a.IsLead).Select(a => new NamedAgent(a.AgentId, a.Name)).ToList();

    /// <summary>Conflicts first, then alliances; each lights its place in the web.</summary>
    public static List<EntryView> Relations(IReadOnlyList<LinkDisplay> conflicts, IReadOnlyList<LinkDisplay> alliances,
        int take = int.MaxValue)
    {
        var all = conflicts.Select(l => (Link: l, Kind: "Konflikt"))
            .Concat(alliances.Select(l => (Link: l, Kind: "Bündnis"))).ToList();
        var contacts = all.Select(x => (x.Link.Shown, Scene.LocalAddress(x.Link.Href))).ToList();
        return all.Take(take)
            .Select((x, i) => new EntryView(x.Link.Shown, x.Kind,
                string.Join(", ", new[] { RecordTypeDisplay.Name(x.Link.OtherType), x.Link.Label }
                    .Where(t => !string.IsNullOrWhiteSpace(t))),
                Href: Scene.LocalAddress(x.Link.Href), Scene: RecordEntries.Web(contacts, i)))
            .ToList();
    }

    /// <summary>Docs about members, each with a preview of its sheet; they open in their dialog.</summary>
    public static List<EntryView> Docs(IReadOnlyList<PersonDocDisplay> docs, int take = int.MaxValue)
        => docs.Take(take).Select((d, i) =>
        {
            var title = RecordEntries.Plain(d.Doc.Reason, 120) ?? "Dok";
            var date = RecordEntries.Moment(d.Doc.Timestamp);
            var about = string.Join(", ", new[]
            {
                d.Doc.Person?.Name, d.Doc.Person?.CaseNumber, $"Ausgang: {MeasureOutcomeDisplay.Name(d.Doc.Outcome)}",
            }.Where(x => !string.IsNullOrWhiteSpace(x)));
            var text = RecordEntries.Plain(d.Doc.ReceivedInformation);
            return new EntryView(title, date, about, text,
                Scene: Scenes.Scenes.Paper("Dok", title, $"{date}, {about}", text, i % 2 == 1, null));
        }).ToList();

    public static List<EntryView> Operations(IReadOnlyList<Operation> operations, int take = int.MaxValue)
        => operations.Take(take)
            .Select(o => new EntryView(o.Title, OperationStatusDisplay.Name(o.Status),
                string.Join(", ", new[]
                {
                    o.Type, o.CaseNumber, RecordEntries.Date(OperationLinks.When(o)),
                }.Where(x => !string.IsNullOrWhiteSpace(x))),
                Href: $"/operationen/{o.Id}", Scene: OperationScenes.For(o.Type)))
            .ToList();

    public static List<EntryView> Activities(IReadOnlyList<AgentActivityListItem> activities, int take = int.MaxValue)
        => activities.Take(take)
            .Select(a => new EntryView(a.Title, a.Kind,
                // dash means unknown
                string.Join(", ", new[] { a.OwnerName == "—" ? null : a.OwnerName, RecordEntries.Moment(a.ActivityDate, KnownTime.Of(a.ActivityDate, null)) }.Where(x => !string.IsNullOrWhiteSpace(x))),
                Href: $"/aktivitaeten/{a.Id}", Scene: Scenes.Scenes.Figure("lupe")) { Agents = NamedAgent.Of(a.OwnerId, a.OwnerName) })
            .ToList();

    public static List<EntryView> Informants(IReadOnlyList<InformantFactionEntry> informants)
        => informants.Select(e => new EntryView(e.Name, InformantEnumDisplay.Status(e.Status), e.CaseNumber,
                Href: $"/informanten/{e.InformantId}", Scene: Scenes.Scenes.Figure("maske")))
            .ToList();

    public static List<EntryView> Routes(IReadOnlyList<DrugRoute> routes)
        => routes.Select(r => new EntryView(r.Designation,
                r.IsArchived ? "Archiviert" : null,
                string.Join(", ", new[]
                {
                    r.CaseNumber, r.Category?.Name, r.Substance,
                    r.Stations.Count == 0 ? null : r.Stations.Count == 1 ? "1 Station" : $"{r.Stations.Count} Stationen",
                    DocumentClassificationRules.IsRestricted(r.SecrecyLevel) ? "Eingestuft" : null,
                }.Where(x => !string.IsNullOrWhiteSpace(x))),
                Href: $"/drogenrouten/{r.Id}", Scene: Scenes.Scenes.Figure("wagen")))
            .ToList();

    /// <summary>Weapons, then the inventory, as things for the stage.</summary>
    public static IReadOnlyList<SceneThing> Things(IReadOnlyList<OrgStock> weapons, IReadOnlyList<OrgStock> inventory)
        =>
        [
            .. weapons.Select(w => new SceneThing(w.Designation, w.Quantity, "Waffe")),
            .. inventory.Select(i => new SceneThing(i.Designation, i.Quantity)),
        ];

    /// <param name="things">The whole stock the rows belong to.</param>
    /// <param name="from">Place of the first row among them.</param>
    public static List<EntryView> Stock(IReadOnlyList<OrgStock> rows, string kind, IReadOnlyList<SceneThing> things, int from = 0)
        => rows.Select((r, i) => new EntryView(r.Designation, kind, r.Quantity, Scene: ThingScenes.All(things, from + i)))
            .ToList();

    public static List<EntryView> Photos(IReadOnlyList<OrgPhoto> photos, string entityType)
        => photos.Select(p => new EntryView(p.Name, Added(p),
                Scene: PhotoScene(entityType, p), Large: true)
            {
                Thumb = RecordAvatar.Url(entityType, p.Id) is { } url ? new ThumbView(url) : null,
            })
            .ToList();

    /// <summary>When a photo was added, and that it is the title image.</summary>
    private static string Added(OrgPhoto photo)
        => photo.IsTitle ? $"{RecordEntries.Moment(photo.CreatedAt)}, Titelbild" : RecordEntries.Moment(photo.CreatedAt);

    public static Scene PhotoScene(string entityType, OrgPhoto photo)
        => RecordAvatar.Url(entityType, photo.Id) is { } url
            ? Scenes.Scenes.Photo(url, photo.Name, RecordEntries.Moment(photo.CreatedAt))
            : Scenes.Scenes.Figure("gruppe");

    /// <summary>The title image inside the line, else the group figure with a head per ten members.</summary>
    public static Scene Picture(string entityType, IReadOnlyList<OrgPhoto> photos, int? members = null)
        => photos.FirstOrDefault(p => p.IsTitle) is { } title ? PhotoScene(entityType, title) : Scenes.Scenes.Group(members);
}
