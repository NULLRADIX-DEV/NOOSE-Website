using System.Globalization;
using System.Security.Claims;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Organisations;
using NOOSE_Website.Models.Records;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Lists;

namespace NOOSE_Website.Models.Activities;

/// <summary>Filter of the activity archive; every value also stands in the address.</summary>
public sealed record ActivityFilter(string? Kind = null, string? OwnerId = null, DateTime? From = null, DateTime? To = null)
{
    public ActivityListQuery Query(ListRequest request) => new(request, From, To, OwnerId, Kind);
}

/// <summary>Rows and pages of the activity archive; only of what the service returned.</summary>
public static class ActivityRecord
{
    public const string Address = "/aktivitaeten";

    /// <summary>Page with the whole report.</summary>
    public const string Report = "bericht";

    /// <summary>Order whose rows stand under their month.</summary>
    public const string DefaultOrder = "neu";

    private const int KindLimit = 8;
    private const int LeadLimit = 420;

    public static IReadOnlyList<ListPreset> Orders { get; } =
    [
        new(DefaultOrder, "Die neuesten zuerst"),
        new("alt", "Die ältesten zuerst"),
        new("titel", "Von A bis Z"),
        new("art", "Nach Art"),
        new("agent", "Nach Agent"),
    ];

    public static string KnownOrder(string? key) => Orders.Any(o => o.Key == key) ? key! : DefaultOrder;

    /// <summary>The service sorts the newest first where nothing is asked.</summary>
    public static IReadOnlyList<ListSort> Sorts(string order) => order switch
    {
        "alt" => [new ListSort("datum", false)],
        "titel" or "art" or "agent" => [new ListSort(order, false)],
        _ => [],
    };

    /// <summary>"Alle" and one entry per kind.</summary>
    public static IReadOnlyList<FilterPreset<ActivityFilter>> Presets(IReadOnlyList<string> kinds)
        => [new("alle", "Alle", new()), .. kinds.Take(KindLimit).Select(k => new FilterPreset<ActivityFilter>($"art:{k}", k, new(k)))];

    public static IEnumerable<(string Name, string? Value)> Pairs(ActivityFilter filter) =>
    [
        ("art", filter.Kind),
        ("ag", filter.OwnerId),
        ("von", Day(filter.From)),
        ("bis", Day(filter.To)),
    ];

    /// <summary>A day as the address holds it.</summary>
    public static string? Day(DateTime? day) => day?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static DateTime? Day(string? value)
        => DateTime.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : null;

    public static string AddressOf(string id) => $"{Address}/{Uri.EscapeDataString(id)}";

    public static string Owner(string name) => name is "" or "—" ? "unbekannt" : name;

    public static string OrgHref(AgentActivityOrgRef org)
        => $"{(org.TargetType == nameof(Faction) ? "/fraktionen" : "/personengruppen")}/{Uri.EscapeDataString(org.TargetId)}";

    public static RowView View(ActivityListRow row, bool grouped)
        => new(row.Id, AddressOf(row.Id), row.Title, MonthWords.Day(row.ActivityDate), Owner(row.OwnerName), null, row.Kind, false,
            grouped ? MonthWords.Month(row.ActivityDate) : null, Picture(row.Orgs, -1),
            new PreviewView(row.Title, null,
            [
                ("Wann", KnownTime.Text(row.ActivityDate, KnownTime.Of(row.ActivityDate, null))),
                ("Agent", Owner(row.OwnerName)),
                ("Akten", string.Join(", ", row.Orgs.Select(o => o.DisplayName))),
            ]) { Agents = NamedAgent.Of(row.OwnerId, row.OwnerName) });

    /// <summary>The web of its factions and groups; a written page without any.</summary>
    private static Scenes.Scene Picture(IReadOnlyList<AgentActivityOrgRef> orgs, int current)
        => orgs.Count == 0
            ? Scenes.Scenes.Figure("schrift")
            : RecordEntries.Web(orgs.Select(o => (o.DisplayName, (string?)OrgHref(o))).ToList(), current);

    public static IReadOnlyList<SectionLink> Sections(string id)
        =>
        [
            new(OrgSections.List, "Alle Aktivitäten", string.Empty, string.Empty, Address),
            new(OrgSections.Overview, "Überblick", "Aktivität", string.Empty, AddressOf(id)),
            new(Report, "Ganzer Bericht", "Aktivität", string.Empty, $"{AddressOf(id)}?tab={Report}"),
        ];

    /// <summary>The first sentence and what follows it; a long one stays with the rest.</summary>
    /// <param name="text">The report as plain text.</param>
    public static (string? First, string? After) Split(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return (null, null);
        }
        var length = ListWording.SentenceLength(text);
        // or the first line
        var line = text.IndexOf('\n');
        if (line >= 0 && (length is 0 || line < length))
        {
            length = line;
        }
        if (length is 0 && text.Length <= ListWording.SummaryLimit)
        {
            return (text, null);
        }
        if (length is 0 or > ListWording.SummaryLimit)
        {
            return (null, RecordEntries.Plain(text, LeadLimit));
        }
        return (text[..length].TrimEnd(), RecordEntries.Plain(text[length..], LeadLimit));
    }

    public static IReadOnlyList<FactView> Facts(AgentActivityDetailView view)
        =>
        [
            new("Agent", Owner(view.OwnerName)) { Agents = NamedAgent.Of(view.Activity.CreatedById, view.OwnerName) },
            new("Wann", KnownTime.Text(view.Activity.ActivityDate, KnownTime.Of(view.Activity.ActivityDate, null))),
            new("Art", view.Activity.Kind),
        ];

    /// <param name="after">What follows the first sentence of the report.</param>
    public static IReadOnlyList<OverviewTopic> Topics(AgentActivityDetailView view, string? after, IReadOnlyList<Tag> tags)
    {
        var way = Sections(view.Activity.Id).First(l => l.Slug == Report);
        var orgs = view.Orgs.Select((o, i) => new EntryView(o.DisplayName, o.TargetType == nameof(Faction) ? "Fraktion" : "Gruppe",
            Href: OrgHref(o), Scene: Picture(view.Orgs, i))).ToList();
        List<EntryView> profile = [.. OverviewTopics.Lines(Facts(view).Where(f => !string.IsNullOrWhiteSpace(f.Value)))];
        if (tags.Count > 0)
        {
            profile.Add(FileRecordEntries.TagEntry(tags));
        }
        return
        [
            new(Report, "Bericht", [], after is null ? "Mehr steht nicht im Bericht." : string.Empty, Scenes.Scenes.Figure("schrift"), way, Lead: after),
            new("akten", "Fraktionen und Gruppen", orgs, "Keine Fraktion und keine Gruppe verknüpft.", Picture(view.Orgs, -1)),
            new(OverviewTopics.Profile, "Eckdaten", profile, string.Empty, Scenes.Scenes.Figure("klammer")),
        ];
    }

    /// <summary>Creator or leadership, never who only reads.</summary>
    public static bool MayManage(AgentActivityDetailView view, ClaimsPrincipal user)
        => user.MayWrite() && (user.IsLeadership() || (user.GetAgentId() is { } me && view.Activity.CreatedById == me));
}
