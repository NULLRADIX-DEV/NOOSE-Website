using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Personnel;

/// <summary>Filter of the report list as the address keeps it; the period is in local days.</summary>
public sealed record FirearmFilter(string? AgentId = null, Division? Division = null, DateTime? From = null, DateTime? To = null)
{
    /// <summary>What the service is asked: "Bis" is an inclusive whole day.</summary>
    public FirearmUseFilter Query => new(AgentId, Division, From?.Date.ToUniversalTime(), To?.Date.AddDays(1).ToUniversalTime());
}

/// <summary>Orders, rows and entries of firearm-use reports; only what the service returned.</summary>
public static class FirearmUseViews
{
    private const int PlaceLimit = 70;

    public static IReadOnlyList<FilterPreset<FirearmFilter>> Presets { get; } =
    [
        new("alle", "Alle", new()),
        .. DivisionDisplay.All.Select(d => new FilterPreset<FirearmFilter>(d.ToString(), DivisionDisplay.Name(d), new(Division: d))),
    ];

    public static IReadOnlyList<ListPreset> Orders { get; } = [new("neu", "Die neuesten zuerst"), new("agent", "Nach Agent")];

    public static bool Matches(FirearmUseRow row, string? search)
        => string.IsNullOrWhiteSpace(search)
            || row.CoAgents.Append(row.Codename).Append(row.Reason)
                .Any(v => v.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase));

    public static IReadOnlyList<FirearmUseRow> Ordered(IEnumerable<FirearmUseRow> rows, string order)
        => (order == "agent"
            ? rows.OrderBy(r => r.Codename, StringComparer.CurrentCultureIgnoreCase).ThenByDescending(r => r.Timestamp)
            : rows.OrderByDescending(r => r.Timestamp)).ToList();

    public static string Unit(FirearmUseRow row)
        => row.Home is null ? string.Empty : DivisionRules.Label(new OrgUnit(row.Home, row.IsBoard));

    public static string With(FirearmUseRow row)
        => row.CoAgents.Count == 0 ? string.Empty : $"gemeinsam mit {FirearmUseRules.NameList(row.CoAgents)}";

    public static string Address(string id) => $"{FirearmUseService.OverviewRoute}?meldung={Uri.EscapeDataString(id)}";

    public static RowView View(FirearmUseRow row, bool grouped)
    {
        var line = row.Reason.ReplaceLineEndings(" ");
        var place = line.Length <= PlaceLimit ? line : RecordEntries.Plain(line, PlaceLimit) ?? string.Empty;
        var preview = new PreviewView(RecordEntries.Plain(row.Reason, 240), With(row) is { Length: > 0 } others ? others : null,
        [
            ("Zeitpunkt", MonthWords.Moment(row.Timestamp)),
            ("Abteilung", Unit(row)),
        ]) { Agents = row.With };
        return new RowView(row.Id, Address(row.Id), row.Codename, RankDisplay.Name(row.Rank, row.Home), place, null,
            MonthWords.Day(row.Timestamp), false, grouped ? MonthWords.Month(row.Timestamp) : null,
            Scenes.Scenes.Figure("waffe"), preview);
    }

    public static EntryView Entry(FirearmUseRow row)
        => new(row.Codename, MonthWords.Moment(row.Timestamp),
            string.Join(", ", new[] { RankDisplay.Name(row.Rank, row.Home), Unit(row), With(row) }.Where(x => !string.IsNullOrWhiteSpace(x))),
            row.Reason, $"/personal/{row.AgentId}", Scene: Scenes.Scenes.Figure("waffe")) { Agents = row.With };
}
