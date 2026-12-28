using System.Globalization;
using NOOSE_Website.Data.Entities.DrugRoutes;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Organisations;
using NOOSE_Website.Models.Records;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Statistics;

namespace NOOSE_Website.Models.DrugRoutes;

/// <summary>What a drug route page has loaded beside the record itself.</summary>
public sealed class RouteRecordData : FileRecordData
{
    /// <summary>In route order.</summary>
    public IReadOnlyList<DrugRouteStation>? Stations { get; set; }

    public IReadOnlyList<DrugRoutePerson>? People { get; set; }

    /// <summary>Sightings of the last <see cref="RouteEntries.SightingDays"/> days, newest first; internal only.</summary>
    public IReadOnlyList<DrugRouteSightingRow>? Sightings { get; set; }
}

/// <summary>What facts, pictures and the search of a drug route may be made of: only what the viewer's sections show.</summary>
public sealed class RoutePicture
{
    private RoutePicture()
    {
    }

    public string Name { get; private init; } = string.Empty;
    public string? Substance { get; private init; }
    public string? Category { get; private init; }
    public string? FactionId { get; private init; }

    /// <summary>Null while the faction is unknown or closed to the viewer.</summary>
    public string? FactionName { get; private init; }

    public Classification Classification { get; private init; }

    /// <summary>Set with the section "uebersicht", like the texts below.</summary>
    public bool Master { get; private init; }

    public string? Description { get; private init; }
    public string? Findings { get; private init; }
    public string? Remarks { get; private init; }

    /// <summary>With the section "stationen"; null without it or while loading.</summary>
    public IReadOnlyList<DrugRouteStation>? Stations { get; private init; }

    /// <summary>Title image first; empty without the section "stationen".</summary>
    public IReadOnlyList<OrgPhoto> Photos { get; private init; } = [];

    /// <summary>With the section "personen".</summary>
    public IReadOnlyList<DrugRoutePerson>? People { get; private init; }

    /// <summary>With the section "aktivitaet", which partners never get.</summary>
    public IReadOnlyList<DrugRouteSightingRow>? Sightings { get; private init; }

    /// <summary>With the section "verknuepfungen".</summary>
    public IReadOnlyList<LinkDisplay>? Links { get; private init; }

    public IReadOnlyList<string> StationNames => (Stations ?? []).Select(s => s.Location).ToList();

    public Scene Image => RouteScenes.Way(StationNames);

    /// <summary>"unbekannt", "nicht einsehbar" or the name.</summary>
    public string FactionWord => FactionName ?? (FactionId is null ? "unbekannt" : "nicht einsehbar");

    public string? Sentence => ListWording.Summary(Description) ?? ListWording.Summary(Findings);

    public static RoutePicture For(DrugRoute route, DrugRouteBody? body, IReadOnlyList<SectionLink> links, RouteRecordData data)
    {
        bool Shows(string slug) => links.Any(l => l.Slug == slug);
        var master = Shows(RouteSections.Master);
        var stations = Shows(RouteSections.Stations);
        return new RoutePicture
        {
            Name = route.Designation,
            Substance = route.Substance,
            Category = route.Category?.Name,
            FactionId = route.FactionId,
            FactionName = route.Faction?.Name,
            Classification = route.Classification,
            Master = master,
            Description = master ? body?.Description : null,
            Findings = master ? body?.Findings : null,
            Remarks = master ? body?.Remarks : null,
            Stations = stations ? data.Stations : null,
            Photos = stations
                ? route.Photos.OrderByDescending(p => p.IsTitleImage).ThenBy(p => p.CreatedAt)
                    .Select(p => new OrgPhoto(p.Id, p.Caption ?? p.OriginalName, p.CreatedAt, p.IsTitleImage)).ToList()
                : [],
            People = Shows(RouteSections.People) ? data.People : null,
            Sightings = Shows(RouteSections.Activity) ? data.Sightings : null,
            Links = Shows(RouteSections.Links) && data.Links is { } all ? FileRecordEntries.Ordered(all) : null,
        };
    }

    /// <summary>The short values as the viewer reads them.</summary>
    public List<EntryView> MasterEntries()
    {
        var entries = new List<EntryView>();
        if (!Master)
        {
            return entries;
        }
        Add("Bezeichnung", Name);
        Add("Kategorie", Category);
        Add("Ware", Substance);
        Add("Fraktion", FactionWord);
        Add("Beschreibung", RecordEntries.Plain(Description));
        Add("Erkenntnisse", RecordEntries.Plain(Findings));
        Add("Bemerkungen", RecordEntries.Plain(Remarks));
        return entries;

        void Add(string name, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                entries.Add(new EntryView(name, More: value));
            }
        }
    }
}

/// <summary>Turns what a drug route page has loaded into entries with their pictures; plain text only.</summary>
public static class RouteEntries
{
    /// <summary>Days of sightings the overview and the search read.</summary>
    public const int SightingDays = 30;

    public static List<EntryView> Stations(IReadOnlyList<DrugRouteStation> stations, int take = int.MaxValue)
    {
        var names = stations.Select(s => s.Location).ToList();
        return stations.Take(take)
            .Select((s, i) => new EntryView(s.Location, DrugRouteStationKindDisplay.Name(s.Kind), RecordEntries.Plain(s.Description),
                Scene: RouteScenes.Way(names, i)))
            .ToList();
    }

    public static List<EntryView> People(IReadOnlyList<DrugRoutePerson> people, int take = int.MaxValue)
    {
        var contacts = people.Select(p => (p.Person?.Name ?? "Unbekannt", (string?)$"/personen/{p.PersonId}")).ToList();
        return people.Take(take)
            .Select((p, i) => new EntryView(p.Person?.Name ?? "Unbekannt", p.Role, p.Person?.CaseNumber,
                Href: $"/personen/{p.PersonId}", Scene: RecordEntries.Web(contacts, i)))
            .ToList();
    }

    public static string Heads(int count) => count == 1 ? "1 Person" : $"{count} Personen";

    public static List<EntryView> Sightings(IReadOnlyList<DrugRouteSightingRow> rows, int take = int.MaxValue)
        => rows.Take(take)
            .Select(r => new EntryView(Heads(r.PersonCount), Moment(r.SeenAt),
                string.Join(", ", new[] { r.Station, r.AgentName }.Where(x => !string.IsNullOrWhiteSpace(x))),
                RecordEntries.Plain(r.Note), Scene: Scenes.Scenes.Figure("auge")) { Agents = NamedAgent.Of(r.AgentId, r.AgentName) })
            .ToList();

    public static string Moment(DateTime utc)
        => DrugRouteActivityCalculator.Local(utc).ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture);
}

/// <summary>The head facts of a drug route.</summary>
public static class RouteFacts
{
    public static IReadOnlyList<FactView> For(DrugRoute route, RoutePicture picture, OrgFreshness? freshness, bool partner,
        DateTime nowUtc)
        => FactSelection.Take(Candidates(route, picture, freshness, partner, nowUtc));

    // the order is the priority: what no longer fits drops from the end
    private static IEnumerable<FactView?> Candidates(DrugRoute route, RoutePicture picture, OrgFreshness? freshness,
        bool partner, DateTime nowUtc)
    {
        yield return new FactView("Kategorie", picture.Category);
        yield return new FactView("Ware", picture.Substance);
        yield return new FactView("Fraktion", picture.FactionWord,
            Href: picture.FactionName is null ? null : $"/fraktionen/{picture.FactionId}");
        if (picture.Classification != Classification.Unknown)
        {
            yield return new FactView("Einstufung", ClassificationDisplay.Name(picture.Classification));
        }
        // partners never learn the numbers
        if (!partner)
        {
            yield return new FactView("Stationen", picture.Stations is { } stations ? $"{stations.Count}" : null);
            yield return new FactView("Personen", picture.People is { } people ? $"{people.Count}" : null);
            yield return new FactView("Zuletzt gesichtet",
                picture.Sightings is { Count: > 0 } seen ? RouteEntries.Moment(seen[0].SeenAt) : null);
        }
        if (freshness is { } fresh)
        {
            var value = fresh.Level == RecencyLevel.Fresh
                ? RecencyLevelDisplay.Name(fresh.Level)
                : $"{RecencyLevelDisplay.Name(fresh.Level)}, {ListWording.Since(fresh.Reference, nowUtc)}";
            yield return new FactView("Stand", value, Urgent: fresh.Level == RecencyLevel.Stale);
        }
        yield return OrgFacts.Secrecy(route.SecrecyLevel, partner);
    }
}
