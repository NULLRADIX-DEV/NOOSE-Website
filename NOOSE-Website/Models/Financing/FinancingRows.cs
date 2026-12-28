using NOOSE_Website.Data.Entities.Financing;
using NOOSE_Website.Models.Analysis;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Financing;

/// <summary>Filter of the requests; null shows every stage.</summary>
public sealed record FinancingFilter(FinancingStatus? Status = null);

/// <summary>Requests, budgets and catalogue as rows; only what the services returned.</summary>
public static class FinancingRows
{
    public const string OpenFirst = "offen";

    public static string Stage(FinancingStatus status) => status switch
    {
        FinancingStatus.Requested => "Warten auf eine Entscheidung",
        FinancingStatus.Approved => "Warten auf die Auszahlung",
        _ => FinancingStatusDisplay.Name(status),
    };

    public static IReadOnlyList<FilterPreset<FinancingFilter>> Presets { get; } =
    [
        new("alle", "Alle", new()),
        .. FinancingStatusDisplay.All.Select(s => new FilterPreset<FinancingFilter>(s.ToString(), FinancingStatusDisplay.Name(s), new(s))),
    ];

    public static IReadOnlyList<ListPreset> Orders { get; } =
        [new(OpenFirst, "Was wartet, zuerst"), new("neu", "Die neuesten zuerst"), new("betrag", "Die höchsten zuerst"), new("name", "Nach Agent")];

    public static bool Matches(FinancingRequestDisplay row, FinancingFilter filter, string? search)
        => (filter.Status is null || row.Request.Status == filter.Status)
            && (string.IsNullOrWhiteSpace(search) || row.Request.Lines.Select(l => l.ItemName).Append(row.AgentCodename).Append(row.Request.CaseNumber)
                .Any(v => v.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase)));

    // waits for a decision, then for the money, then the rest
    private static int Turn(FinancingStatus status) => status switch { FinancingStatus.Requested => 0, FinancingStatus.Approved => 1, _ => 2 };

    public static IReadOnlyList<FinancingRequestDisplay> Ordered(IEnumerable<FinancingRequestDisplay> rows, string order) => (order switch
    {
        "neu" => rows.OrderByDescending(r => r.Request.CreatedAt),
        "betrag" => rows.OrderByDescending(r => FinancingRecord.Amount(r.Request)).ThenByDescending(r => r.Request.CreatedAt),
        "name" => rows.OrderBy(r => r.AgentCodename, StringComparer.CurrentCultureIgnoreCase).ThenByDescending(r => r.Request.CreatedAt),
        // who waits longest comes first, what is done the other way round
        _ => rows.OrderBy(r => Turn(r.Request.Status))
            .ThenBy(r => Turn(r.Request.Status) < 2 ? r.Request.CreatedAt.Ticks : -r.Request.CreatedAt.Ticks),
    }).ToList();

    private static string Group(FinancingStatus status) => Turn(status) switch
    {
        0 or 1 => Stage(status),
        _ => "Erledigt",
    };

    /// <param name="reason">The justification with its names, for the stage.</param>
    public static RowView View(FinancingRequestDisplay row, string order, string? reason, DateTime nowUtc)
    {
        var r = row.Request;
        var since = $"{(FinancingStatusDisplay.IsOpen(r.Status) ? $"wartet {ListWording.Since(r.CreatedAt, nowUtc)}" : $"gestellt am {RecordEntries.Date(r.CreatedAt)}")}, {r.CaseNumber}";
        var purpose = ListWording.Summary(reason);
        return new RowView(r.Id, FinancingRecord.Address(r.Id), FinancingRecord.Title(r), row.AgentCodename, purpose ?? since,
            new LevelView(Money.Format(FinancingRecord.Amount(r)), 0, 0), FinancingStatusDisplay.Name(r.Status), FinancingStatusDisplay.IsOpen(r.Status),
            order == OpenFirst ? Group(r.Status) : null, FinancingRecord.Picture(r),
            new PreviewView(reason, purpose is null ? null : NumberWords.Start(since),
                [("Beantragt", Money.Format(r.RequestedSubsidy)), ("Genehmigt", r.ApprovedSubsidy is { } sum ? Money.Format(sum) : string.Empty), ("Warenwert", Money.Format(r.RequestedGross))]))
        {
            Short = purpose is null ? null : NumberWords.Start(since),
        };
    }

    /// <summary>What waits, above the list.</summary>
    public static string Sentence(IReadOnlyList<FinancingRequestDisplay> rows, decimal balance)
    {
        var open = rows.Count(r => r.Request.Status == FinancingStatus.Requested);
        var unpaid = rows.Count(r => r.Request.Status == FinancingStatus.Approved);
        var waits = open == 0 ? "Kein Antrag wartet auf eine Entscheidung"
            : $"{NumberWords.Start(NumberWords.Count(open, "ein Antrag", "Anträge"))} {NumberWords.Verb(open, "wartet", "warten")} auf eine Entscheidung";
        var pays = unpaid == 0 ? string.Empty : $", {NumberWords.Count(unpaid, "einer", "Anträge")} auf die Auszahlung";
        return $"{waits}{pays}. Im Grüngeld liegen {Money.Format(balance)}.";
    }

    /// <summary>One's own requests, each lighting its coins.</summary>
    public static IReadOnlyList<EntryView> Own(IReadOnlyList<FinancingRequestDisplay> rows)
        => Ordered(rows, OpenFirst).Select(r => new EntryView(FinancingRecord.Title(r.Request), FinancingStatusDisplay.Name(r.Request.Status),
                $"{Money.Format(FinancingRecord.Amount(r.Request))}, gestellt am {RecordEntries.Date(r.Request.CreatedAt)}",
                Href: FinancingRecord.Address(r.Request.Id), Urgent: false, Scene: FinancingRecord.Picture(r.Request)))
            .ToList();

    // ---------- budgets ----------

    /// <summary>Every agent's glass, the emptiest first.</summary>
    public static IReadOnlyList<GlassTopic> Budgets(IReadOnlyList<FinancingBudgetStatus> rows)
        => [new GlassTopic("budget", "Budget", rows.OrderBy(Share).ThenBy(r => r.Codename, StringComparer.CurrentCultureIgnoreCase).Select(Glass).ToList())];

    private static decimal Share(FinancingBudgetStatus row) => row.Available <= 0 ? (row.Consumed > 0 ? -1m : 2m) : row.Remaining / row.Available;

    private static GlassLine Glass(FinancingBudgetStatus row)
        => new(row.AgentId, row.Codename, Money.Format(row.Remaining), row.IsOverride ? "Eigenes Budget" : RankDisplay.Name(row.Rank),
            (double)row.Consumed, (double)row.Available, row.Remaining < 0, $"/personal/{Uri.EscapeDataString(row.AgentId)}?tab=finanzierung",
            new PreviewView(row.Remaining < 0 ? $"Um {Money.Format(-row.Remaining)} überzogen." : null, null,
                [("Budget", Money.Format(row.BaseBudget)), ("Aus dem Vormonat", Money.Format(row.CarryIn)), ("Verbraucht", Money.Format(row.Consumed))]));

    public static string BudgetSentence(IReadOnlyList<FinancingBudgetStatus> rows, string period)
    {
        var over = rows.Count(r => r.Remaining < 0);
        var used = rows.Count(r => r.Consumed > 0);
        return rows.Count == 0 ? "Sobald Agenten freigegeben sind, steht hier ihr Budget."
            : over > 0 ? $"{NumberWords.Start(NumberWords.Count(over, "ein Budget", "Budgets"))} {NumberWords.Verb(over, "ist", "sind")} im {period} überzogen."
            : used == 0 ? $"Im {period} hat noch niemand etwas ausgegeben."
            : $"Im {period} {NumberWords.Verb(used, "hat", "haben")} {NumberWords.Count(used, "ein Agent", "Agenten")} etwas ausgegeben, überzogen hat niemand.";
    }

    // ---------- catalogue ----------

    public const string Loose = "Ohne Kategorie";

    /// <summary>The positions under their categories, in the order of the catalogue.</summary>
    public static IReadOnlyList<ShelfView> Shelves(IReadOnlyList<FinancingItem> items)
        => items.GroupBy(i => string.IsNullOrWhiteSpace(i.Category) ? Loose : i.Category!)
            .Select(g => new ShelfView(g.Key, g.Key, g.Select(Line).ToList()))
            .ToList();

    private static ShelfLine Line(FinancingItem item)
        => new(item.Id, new EntryView(item.Name, Money.Format(item.UnitPrice),
                item.IsActive ? item.SubsidyPercent == 100 ? "Das FIB zahlt alles" : $"Das FIB zahlt {item.SubsidyPercent} %" : "Gerade nicht zu haben",
                Scene: MoneyScenes.Stacks([new CoinStack(item.Name, item.UnitPrice, FinancingMath.Subsidy(item.UnitPrice, 1, item.SubsidyPercent))])),
            [
                new("Ab Dienstgrad", FinancingItemRanks.Label(item).Replace(" · ", ", ", StringComparison.Ordinal)),
                new("Je Antrag", $"Höchstens {item.MaxQuantity}"),
                new("Eigenanteil", item.SubsidyPercent == 100 ? null : Money.Format(FinancingMath.OwnShare(item.UnitPrice, 1, item.SubsidyPercent))),
            ], item.Description);

    /// <summary>What a full request of this position costs, while it is edited.</summary>
    public static string Full(FinancingItemInput input)
    {
        var quantity = Math.Max(1, input.MaxQuantity);
        return $"Bei {(quantity == 1 ? "einem Stück" : $"{quantity} Stück")} zahlt das FIB {Money.Format(FinancingMath.Subsidy(input.UnitPrice, quantity, input.SubsidyPercent))}, der Agent {Money.Format(FinancingMath.OwnShare(input.UnitPrice, quantity, input.SubsidyPercent))}.";
    }
}
