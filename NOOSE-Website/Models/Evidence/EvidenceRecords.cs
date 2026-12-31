using System.Globalization;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Scenes;

namespace NOOSE_Website.Models.Evidence;

/// <summary>What the pages of one entry and one item show, from what the service returned to this viewer.</summary>
public static class EvidenceRecords
{
    /// <summary>Lines an overview chapter lists before the rest is only named.</summary>
    public const int OverviewLimit = 5;

    public static string Moment(DateTime utc)
        => DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime().ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture);

    /// <summary>"2× Pistole" or "14 Stück in 3 Positionen".</summary>
    public static string Amount(IReadOnlyList<EvidenceLineDisplay> lines)
        => lines.Count == 1
            ? $"{lines[0].Quantity}× {lines[0].ItemName}"
            : $"{lines.Sum(l => l.Quantity)} Stück in {lines.Count} Positionen";

    public static string Sentence(EvidenceEntryDisplay entry)
        => entry.Entry.Type == EvidenceEntryType.Withdrawal
            ? $"{Amount(entry.Lines)}, herausgegeben an {entry.OwnerDisplay}."
            : $"{Amount(entry.Lines)}, eingelagert von {entry.OwnerDisplay}.";

    public static IReadOnlyList<FactView> Facts(EvidenceEntryDisplay entry) =>
    [
        new("Besitzer", entry.OwnerDisplay, Href: entry.OwnerHref),
        FactView.Agent("Bearbeiter", entry.Entry.HandlerAgentId, entry.HandlerCodename),
        new("Datum", Moment(entry.Entry.Timestamp)),
    ];

    public static List<EntryView> Lines(EvidenceEntryDisplay entry, int take = int.MaxValue)
    {
        var things = Things(entry);
        return entry.Lines.Take(take)
            .Select((l, i) => new EntryView(l.ItemName, $"{l.Quantity} Stück", Href: EvidenceRoomSections.ItemAddress(l.ItemId),
                Scene: ThingScenes.All(things, i)))
            .ToList();
    }

    /// <summary>The positions of an entry as things for the stage.</summary>
    public static IReadOnlyList<SceneThing> Things(EvidenceEntryDisplay entry)
        => entry.Lines.Select(l => new SceneThing(l.ItemName, $"{l.Quantity} Stück")).ToList();

    /// <summary>What the stage draws for an entry: its positions side by side.</summary>
    public static Scene Picture(EvidenceEntryDisplay entry) => ThingScenes.All(Things(entry));

    public static Scene Picture(EvidenceItemDisplay item)
        => ThingScenes.One(new SceneThing(item.Item.Name, $"{item.OnHand} Stück", item.Item.Category),
            item.HasImage ? EvidenceRoomSections.ImageAddress(item.Item.Id) : null);

    /// <summary>Where the item is and who got it last.</summary>
    public static string Sentence(EvidenceItemDisplay item, IReadOnlyList<EvidenceEntryDisplay>? moves)
    {
        var stock = item.OnHand switch
        {
            1 => "Ein Stück liegt in der Kammer.",
            > 0 => $"{item.OnHand} Stück liegen in der Kammer.",
            0 => "Gerade liegt nichts davon in der Kammer.",
            _ => $"Der Bestand steht bei {item.OnHand}, es wurde mehr entnommen als eingelagert.",
        };
        var last = moves?.OrderByDescending(m => m.Entry.Timestamp).FirstOrDefault();
        return last is { Entry.Type: EvidenceEntryType.Withdrawal } ? $"{stock} Zuletzt ging etwas an {last.OwnerDisplay}." : stock;
    }

    public static IReadOnlyList<FactView> Facts(EvidenceItemDisplay item, IReadOnlyList<EvidenceEntryDisplay>? moves)
    {
        var last = moves?.OrderByDescending(m => m.Entry.Timestamp).FirstOrDefault();
        return
        [
            new("Bestand", $"{item.OnHand} Stück", Urgent: item.OnHand < 0),
            new("Kategorie", item.Item.Category),
            new("Zuletzt bewegt", last is null ? null : Moment(last.Entry.Timestamp)),
        ];
    }

    /// <summary>Who brought it in last, as the service names them to this viewer.</summary>
    public static FactView? Origin(IReadOnlyList<EvidenceEntryDisplay>? moves)
        => moves?.Where(m => m.Entry.Type == EvidenceEntryType.Deposit).OrderByDescending(m => m.Entry.Timestamp).FirstOrDefault() is { } last
            ? new FactView("Zuletzt von", last.OwnerHref is null ? last.OwnerDisplay : Unnumbered(last.OwnerDisplay), Href: last.OwnerHref)
            : null;

    // the link leads to the number
    private static string Unnumbered(string owner)
        => owner.EndsWith(')') && owner.LastIndexOf(" (", StringComparison.Ordinal) is var at and > 0 ? owner[..at] : owner;

    /// <summary>Newest first, on the path while it is short.</summary>
    public static List<EntryView> Moves(IReadOnlyList<EvidenceEntryDisplay> moves, string itemId, int take = int.MaxValue)
    {
        var shown = moves.OrderByDescending(m => m.Entry.Timestamp).Take(take).ToList();
        var dates = shown.Select(m => RecordEntries.Moment(m.Entry.Timestamp)).ToList();
        return shown.Select((m, i) =>
        {
            var quantity = m.Lines.Where(l => l.ItemId == itemId).Sum(l => l.Quantity);
            var word = m.Entry.Type == EvidenceEntryType.Withdrawal ? "herausgenommen" : "eingelagert";
            return new EntryView($"{quantity} {word}", dates[i],
                $"{m.OwnerDisplay}, {m.HandlerCodename}, {m.Entry.CaseNumber}",
                Href: EvidenceRoomSections.EntryAddress(m.Entry.Id), Scene: RecordEntries.Path(dates, i)) { Agents = NamedAgent.Of(m.Entry.HandlerAgentId, m.HandlerCodename) };
        }).ToList();
    }
}
