using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Nr;

namespace NOOSE_Website.Models.Investigations;

/// <summary>The filters of the investigation list: the kind of the file and its stage.</summary>
public sealed record InvestigationListFilter(InvestigationKind Kind = InvestigationKind.Investigation,
    string Status = InvestigationListRules.Running);

/// <summary>Filters, orders and rows of the investigation list; only what the service listed for the viewer.</summary>
public static class InvestigationListRules
{
    public const string Running = "offen";
    public const string All = "alle";
    public const string DefaultOrder = "neu";

    public static IReadOnlyList<(string Key, string Label)> Statuses { get; } =
    [
        (Running, "Laufende"), (All, "Alle"), .. InvestigationDisplay.Statuses.Select(s => (s.ToString(), InvestigationDisplay.Name(s))),
    ];

    public static string KnownStatus(string? status) => Statuses.Any(s => s.Key == status) ? status! : Running;

    public static IReadOnlyList<FilterPreset<InvestigationListFilter>> Presets(InvestigationKind kind)
        => Statuses.Select(s => new FilterPreset<InvestigationListFilter>(s.Key, s.Label, new(kind, s.Key))).ToList();

    public static IReadOnlyList<ListPreset> Orders { get; } =
    [
        new(DefaultOrder, "Die neuesten zuerst"),
        new("name", "Von A bis Z"),
        new("nummer", "Nach Aktenzeichen"),
        new("status", "Nach Status"),
        new("taskforce", "Nach Taskforce"),
    ];

    public static string KnownOrder(string? key) => Orders.Any(o => o.Key == key) ? key! : DefaultOrder;

    public static bool Matches(InvestigationListItem row, InvestigationListFilter filter, string? search)
        => row.Kind == filter.Kind
            && (filter.Status switch
            {
                Running => InvestigationDisplay.IsOpen(row.Status),
                All => true,
                _ => row.Status.ToString() == filter.Status,
            })
            && (string.IsNullOrWhiteSpace(search)
                || new[] { row.CaseNumber, row.Title, row.SidCaseNumber, row.TaskforceName }
                    .Any(v => v?.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase) == true));

    public static IReadOnlyList<InvestigationListItem> Ordered(IEnumerable<InvestigationListItem> rows, string order)
        => (KnownOrder(order) switch
        {
            "name" => rows.OrderBy(r => r.Title, StringComparer.CurrentCultureIgnoreCase),
            "nummer" => rows.OrderBy(r => r.CaseNumber, StringComparer.Ordinal),
            "status" => rows.OrderBy(r => r.Status).ThenByDescending(r => r.OpenedAt),
            "taskforce" => rows.OrderBy(r => r.TaskforceName is null).ThenBy(r => r.TaskforceName, StringComparer.CurrentCultureIgnoreCase),
            _ => rows.OrderByDescending(r => r.OpenedAt),
        }).ToList();

    public static RowView View(InvestigationListItem row)
    {
        var opened = InvestigationEntries.Day(row.OpenedAt);
        var status = InvestigationDisplay.Name(row.Status);
        var sid = string.IsNullOrWhiteSpace(row.SidCaseNumber) ? null : $"Az. SID {row.SidCaseNumber}";
        var preview = new PreviewView($"Eröffnet am {opened}", null,
        [
            ("Staatsanwalt", row.Prosecutors.Count == 0 ? "Noch nicht eingetragen" : string.Join(", ", row.Prosecutors)),
            ("Eröffnet", opened),
            ("Az. SID", row.SidCaseNumber ?? string.Empty),
        ]);
        var scene = Scenes.Scenes.Figure(row.Status == InvestigationStatus.Closed ? "haken" : InvestigationRecord.Figure(row.Kind));
        return new RowView(row.Id, InvestigationSections.Address(row.Id), row.Title, row.CaseNumber, row.TaskforceName ?? string.Empty,
            new LevelView(status, 0, 0), sid, false, null, scene, preview);
    }
}
