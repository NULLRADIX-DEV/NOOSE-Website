using System.Globalization;
using NOOSE_Website.Models.Evidence;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Operations;

namespace NOOSE_Website.Services;

/// <summary>Wording of an evidence protocol, shared by card, print and dossier.</summary>
public static class EvidenceProtocolText
{
    /// <summary>Items a card lists before it folds the rest.</summary>
    public const int ShownItems = 8;

    /// <summary>Plate and name of the vehicle, whichever is there.</summary>
    public static string Vehicle(string? plate, string? name)
        => string.Join(", ", new[] { plate.TrimToNull(), name.TrimToNull() }.OfType<string>()) is { Length: > 0 } text ? text : "—";

    /// <summary>Label of the person field: owner of the pockets, or holder of the vehicle.</summary>
    public static string PersonLabel(EvidenceOrigin origin) => origin == EvidenceOrigin.Person ? "Person" : "Halter";

    public static string Item(ScannedItem item) => $"{InventoryScanRules.Number(item.Quantity)} {item.Name}";

    /// <summary>All items in one line; without a limit every one is named.</summary>
    public static string Items(IReadOnlyCollection<ScannedItem> items, int limit = int.MaxValue)
        => string.Join(", ", items.Take(limit).Select(Item));

    /// <summary>What the fold hides, or null when nothing is left over.</summary>
    public static string? More(IReadOnlyCollection<ScannedItem> items)
        => items.Count > ShownItems ? $"und {items.Count - ShownItems} weitere" : null;

    /// <summary>All pieces together, or null without items.</summary>
    public static string? Total(IReadOnlyCollection<ScannedItem> items)
        => items.Count == 0 ? null : $"{items.Sum(i => (long)i.Quantity).ToString("N0", CultureInfo.GetCultureInfo("de-DE"))} Stück";

    /// <summary>Only the amounts above zero, or null without any.</summary>
    public static string? MoneyLine(long cash, long blackMoney)
        => string.Join(", ", new[]
            {
                cash > 0 ? $"Bargeld {Money.Format(cash)}" : null,
                blackMoney > 0 ? $"Schwarzgeld {Money.Format(blackMoney)}" : null,
            }.OfType<string>()) is { Length: > 0 } text ? text : null;

    /// <summary>Time and agent of the seizure.</summary>
    public static string Secured(DateTime securedAt, string? securedBy)
        => $"{securedAt.ToLocalTime().ToString("dd.MM.yyyy, HH:mm", CultureInfo.InvariantCulture)} Uhr"
            + (securedBy.TrimToNull() is { } name ? $" von {name}" : string.Empty);

    /// <summary>Has items, is not stored yet and may be changed by the viewer.</summary>
    private static bool IsOpenForDeposit(EvidenceProtocolView protocol)
        => protocol.Items.Count > 0 && protocol.EntryId is null && protocol.MayEdit;

    /// <summary>The viewer may deposit it now.</summary>
    public static bool MayDeposit(EvidenceProtocolView protocol) => IsOpenForDeposit(protocol) && !protocol.PersonHidden;

    /// <summary>Only someone who may open the person file can deposit it.</summary>
    public static bool NeedsAccessToDeposit(EvidenceProtocolView protocol) => IsOpenForDeposit(protocol) && protocol.PersonHidden;
}
