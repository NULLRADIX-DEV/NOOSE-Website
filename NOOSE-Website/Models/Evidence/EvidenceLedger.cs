using System.Globalization;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Evidence;

/// <summary>Filters of the list of deposits and withdrawals.</summary>
public sealed record EvidenceLedgerFilter(EvidenceEntryType? Type = null, string? Category = null);

/// <summary>Filters, orders and rows of the ledger; only what the service listed for the viewer.</summary>
public static class EvidenceLedger
{
    public const string DefaultOrder = "neu";

    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    public static IReadOnlyList<FilterPreset<EvidenceLedgerFilter>> Presets { get; } =
    [
        new("alle", "Alles", new()),
        new("ein", "Einlagerungen", new(EvidenceEntryType.Deposit)),
        new("aus", "Herausnahmen", new(EvidenceEntryType.Withdrawal)),
    ];

    public static IReadOnlyList<ListPreset> Orders { get; } =
    [
        new(DefaultOrder, "Die neuesten zuerst"),
        new("alt", "Die ältesten zuerst"),
    ];

    public static string KnownOrder(string? key) => Orders.Any(o => o.Key == key) ? key! : DefaultOrder;

    public static bool Matches(EvidenceEntryDisplay row, EvidenceLedgerFilter filter, string? search)
    {
        if (filter.Type is { } type && row.Entry.Type != type)
        {
            return false;
        }
        if (string.IsNullOrWhiteSpace(search))
        {
            return true;
        }
        var term = search.Trim();
        return new[] { row.Entry.CaseNumber, row.OwnerDisplay, row.HandlerCodename }
            .Concat(row.Lines.Select(l => l.ItemName))
            .Any(v => v.Contains(term, StringComparison.OrdinalIgnoreCase));
    }

    public static IReadOnlyList<EvidenceEntryDisplay> Ordered(IEnumerable<EvidenceEntryDisplay> rows, string order)
        => (KnownOrder(order) == "alt"
            ? rows.OrderBy(r => r.Entry.Timestamp)
            : rows.OrderByDescending(r => r.Entry.Timestamp)).ToList();

    /// <summary>What moved, short enough for the name of a row.</summary>
    public static string What(EvidenceEntryDisplay row) => row.Lines.Count switch
    {
        0 => row.Entry.CaseNumber,
        1 => $"{row.Lines[0].Quantity}× {row.Lines[0].ItemName}",
        _ => $"{row.Lines[0].ItemName} und {row.Lines.Count - 1} weitere",
    };

    public static RowView View(EvidenceEntryDisplay row)
    {
        var local = DateTime.SpecifyKind(row.Entry.Timestamp, DateTimeKind.Utc).ToLocalTime();
        var type = EvidenceEntryTypeDisplay.Name(row.Entry.Type);
        var scene = RecordEntries.Web(row.Lines.Select(l => (l.ItemName, (string?)EvidenceRoomSections.ItemAddress(l.ItemId))).ToList(), -1);
        var preview = new PreviewView(EvidenceDisplay.ItemsSummary(row), null,
        [
            ("Besitzer", row.OwnerDisplay),
            ("Bearbeiter", row.HandlerCodename),
            ("Aktenzeichen", row.Entry.CaseNumber),
        ]) { Agents = NamedAgent.Of(row.Entry.HandlerAgentId, row.HandlerCodename) };
        return new RowView(row.Entry.Id, EvidenceRoomSections.EntryAddress(row.Entry.Id), What(row), type, row.OwnerDisplay,
            new LevelView(row.Entry.CaseNumber, 0, 0), local.ToString("dd.MM. HH:mm", CultureInfo.InvariantCulture), false,
            local.ToString("MMMM yyyy", German), scene, preview)
        {
            // the row has it
            Short = string.Empty,
        };
    }
}
