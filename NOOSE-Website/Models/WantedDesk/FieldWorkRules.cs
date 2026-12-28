using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.People;

namespace NOOSE_Website.Models.WantedDesk;

/// <summary>A list with nothing to filter but the search.</summary>
public sealed record NoFilter;

/// <summary>Orders and rows of the observations of all persons.</summary>
public static class ObservationRules
{
    public static IReadOnlyList<FilterPreset<NoFilter>> Presets { get; } = [new("alle", "Alle", new())];

    public static IReadOnlyList<ListPreset> Orders { get; } =
    [
        new("neu", "Die neuesten zuerst"),
        new("name", "Nach Person"),
        new("agent", "Nach Agent"),
        new("ort", "Nach Ort"),
    ];

    public static bool Matches(ObservationDisplay row, string? search)
        => string.IsNullOrWhiteSpace(search)
            || new[] { row.Obs.Person?.Name, row.Obs.Person?.CaseNumber, row.Obs.Location, row.AgentCodename }
                .Any(v => v?.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase) == true);

    public static IReadOnlyList<ObservationDisplay> Ordered(IEnumerable<ObservationDisplay> rows, string order)
        => (order switch
        {
            "name" => rows.OrderBy(r => r.Obs.Person?.Name, StringComparer.CurrentCultureIgnoreCase),
            "agent" => rows.OrderBy(r => r.AgentCodename ?? "~", StringComparer.CurrentCultureIgnoreCase),
            "ort" => rows.OrderBy(r => string.IsNullOrWhiteSpace(r.Obs.Location) ? "~" : r.Obs.Location, StringComparer.CurrentCultureIgnoreCase),
            _ => rows.OrderByDescending(r => r.Obs.Start),
        }).ToList();

    public static bool Running(ObservationDisplay row, DateTime nowUtc) => row.Obs.End is null || row.Obs.End > nowUtc;

    public static RowView View(ObservationDisplay row, string? sighting, bool grouped, DateTime nowUtc)
    {
        var obs = row.Obs;
        var running = Running(row, nowUtc);
        var preview = new PreviewView(sighting, null,
        [
            ("Beginn", MonthWords.Moment(obs.Start)),
            ("Ende", obs.End is { } end ? KnownTime.Text(end, KnownTime.Of(end, obs.EndHasTime)) : string.Empty),
            ("Beobachtet von", row.AgentCodename ?? string.Empty),
        ]) { Agents = NamedAgent.Of(obs.ObservingAgentId, row.AgentCodename) };
        return new RowView(obs.Id, WantedPages.Entry(WantedPages.Observations, obs.Id), obs.Person?.Name ?? string.Empty,
            row.AgentCodename, obs.Location ?? string.Empty, null,
            running ? "Läuft" : $"Bis {MonthWords.Day(obs.End!.Value)}", running,
            grouped ? MonthWords.Month(obs.Start) : null, Scenes.Scenes.Figure("auge"), preview)
        {
            Short = sighting ?? MonthWords.Moment(obs.Start),
        };
    }
}

/// <summary>Orders and rows of the doks of all persons.</summary>
public static class DocListRules
{
    public static IReadOnlyList<FilterPreset<NoFilter>> Presets { get; } = [new("alle", "Alle", new())];

    public static IReadOnlyList<ListPreset> Orders { get; } =
    [
        new("neu", "Die neuesten zuerst"),
        new("name", "Nach Person"),
        new("ausgang", "Nach Ausgang"),
        new("fraktion", "Nach Fraktion"),
    ];

    public static bool Matches(PersonDocDisplay row, string? search)
        => string.IsNullOrWhiteSpace(search)
            || new[] { row.Doc.Person?.Name, row.Doc.Person?.CaseNumber, row.OrgName, row.Doc.Faction, row.CreatedByCodename }
                .Any(v => v?.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase) == true);

    private static string? Faction(PersonDocDisplay row) => row.OrgName ?? row.Doc.Faction;

    public static IReadOnlyList<PersonDocDisplay> Ordered(IEnumerable<PersonDocDisplay> rows, string order)
        => (order switch
        {
            "name" => rows.OrderBy(r => r.Doc.Person?.Name, StringComparer.CurrentCultureIgnoreCase),
            "ausgang" => rows.OrderBy(r => MeasureOutcomeDisplay.Name(r.Doc.Outcome), StringComparer.CurrentCultureIgnoreCase),
            "fraktion" => rows.OrderBy(r => string.IsNullOrWhiteSpace(Faction(r)) ? "~" : Faction(r), StringComparer.CurrentCultureIgnoreCase),
            _ => rows.OrderByDescending(r => r.Doc.Timestamp),
        }).ToList();

    public static RowView View(PersonDocDisplay row, string? reason, bool grouped)
    {
        var doc = row.Doc;
        var marks = string.Join(", ", new[] { doc.TruthSerum ? "mit Wahrheitsserum" : null, doc.MemoryDeleted ? "mit Gedächtnisverlust" : null }
            .Where(m => m is not null));
        var preview = new PreviewView(reason, marks.Length > 0 ? marks : null,
        [
            ("Zeitpunkt", MonthWords.Moment(doc.Timestamp)),
            ("Erfasst von", row.CreatedByCodename ?? string.Empty),
            ("Aktenzeichen", doc.Person?.CaseNumber ?? string.Empty),
        ]) { Agents = NamedAgent.Of(doc.CreatedById, row.CreatedByCodename) };
        return new RowView(doc.Id, WantedPages.Entry(WantedPages.Docs, doc.Id), doc.Person?.Name ?? string.Empty,
            MeasureOutcomeDisplay.Name(doc.Outcome), Faction(row) ?? string.Empty, null, MonthWords.Day(doc.Timestamp), false,
            grouped ? MonthWords.Month(doc.Timestamp) : null, Scenes.Scenes.Figure("schrift"), preview)
        {
            Short = reason ?? MeasureOutcomeDisplay.Name(doc.Outcome),
        };
    }
}
