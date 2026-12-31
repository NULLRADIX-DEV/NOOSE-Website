using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Nr;

namespace NOOSE_Website.Models.Taskforces;

/// <summary>One taskforce as the list reads it; the purpose stays empty for a partner.</summary>
public sealed record TaskforceListItem(string Id, string CaseNumber, string Name, TaskforceScope Scope, TaskforceStatus Status,
    bool IsClassified, bool IsArchived, string? Purpose, DateTime Changed, RecencyLevel Level);

/// <summary>The filters of the taskforce list.</summary>
public sealed record TaskforceListFilter(TaskforceStatus? Status = null, ArchiveFilter Archive = ArchiveFilter.Active);

/// <summary>Filters, orders and rows of the taskforce list; only what the service listed for the viewer.</summary>
public static class TaskforceListRules
{
    public const string DefaultOrder = "neu";

    public const string ArchivePreset = "archiv";

    public static IReadOnlyList<FilterPreset<TaskforceListFilter>> Presets { get; } =
    [
        new("alle", "Alle Taskforces", new()),
        new("beantragt", "Beantragte", new(TaskforceStatus.Requested)),
        new("genehmigt", "Genehmigte", new(TaskforceStatus.Approved)),
        new("abgelehnt", "Abgelehnte", new(TaskforceStatus.Rejected)),
        new("aufgeloest", "Aufgelöste", new(TaskforceStatus.Resolved)),
        new(ArchivePreset, "Das Archiv", new(Archive: ArchiveFilter.Only)),
    ];

    public static IReadOnlyList<ListPreset> Orders { get; } =
    [
        new(DefaultOrder, "Die neuesten zuerst"),
        new("name", "Von A bis Z"),
        new("nummer", "Nach Aktenzeichen"),
        new("status", "Nach Status"),
        new("bereich", "Nach Geltungsbereich"),
        new("verschluss", "Verschlusssachen zuerst"),
        new("stand", "Am längsten nicht gepflegt"),
    ];

    public static string KnownOrder(string? key) => Orders.Any(o => o.Key == key) ? key! : DefaultOrder;

    public static bool Matches(TaskforceListItem row, TaskforceListFilter filter, string? search)
        => (filter.Status is not { } status || row.Status == status)
            && (filter.Archive switch
            {
                ArchiveFilter.Active => !row.IsArchived,
                ArchiveFilter.Only => row.IsArchived,
                _ => true,
            })
            && (string.IsNullOrWhiteSpace(search)
                || row.Name.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase)
                || row.CaseNumber.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase));

    public static IReadOnlyList<TaskforceListItem> Ordered(IEnumerable<TaskforceListItem> rows, string order)
        => (KnownOrder(order) switch
        {
            "name" => rows.OrderBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase),
            "nummer" => rows.OrderBy(r => r.CaseNumber, StringComparer.Ordinal),
            "status" => rows.OrderBy(r => r.Status).ThenByDescending(r => r.Changed),
            "bereich" => rows.OrderBy(r => r.Scope).ThenByDescending(r => r.Changed),
            "verschluss" => rows.OrderByDescending(r => r.IsClassified).ThenByDescending(r => r.Changed),
            "stand" => rows.OrderBy(r => r.Changed),
            _ => rows.OrderByDescending(r => r.Changed),
        }).ToList();

    public static string UnreadWords(int unread) => unread == 1 ? "1 neue Nachricht" : $"{unread} neue Nachrichten";

    /// <param name="unread">The viewer's unread chat messages of this taskforce.</param>
    public static RowView View(TaskforceListItem row, int unread)
    {
        var status = unread > 0 ? UnreadWords(unread)
            : row.IsArchived ? "Archiviert"
            : row.IsClassified ? "Verschlusssache"
            : row.Level != RecencyLevel.Fresh ? RecencyLevelDisplay.Name(row.Level)
            : null;
        var preview = new PreviewView(ListWording.Summary(row.Purpose), unread > 0 ? $"{UnreadWords(unread)} im Chat" : null,
        [
            ("Zuletzt", row.Changed.ToLocalTime().ToString("dd.MM.yyyy HH:mm")),
            ("Aktualität", RecencyLevelDisplay.Name(row.Level)),
            ("Freigabe", row.IsClassified ? "Verschlusssache" : string.Empty),
        ]);
        return new RowView(row.Id, $"{TaskforceSections.ListAddress}/{Uri.EscapeDataString(row.Id)}", row.Name,
            TaskforceScopeDisplay.Name(row.Scope), row.CaseNumber, new LevelView(TaskforceStatusDisplay.Name(row.Status), 0, 0),
            status, unread > 0, null, TaskforceRecord.Picture, preview);
    }
}
