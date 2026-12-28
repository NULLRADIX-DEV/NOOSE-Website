using NOOSE_Website.Models.Analysis;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Services.Images;

namespace NOOSE_Website.Models.Food;

/// <summary>Filter of the food requests; null shows every stage.</summary>
public sealed record FoodFilter(FoodRequestStatus? Status = null);

/// <summary>Food requests, limits and catalogue as rows; only what the services returned.</summary>
public static class FoodRows
{
    public const string OpenFirst = "offen";

    public static IReadOnlyList<FilterPreset<FoodFilter>> Presets { get; } =
    [
        new("alle", "Alle", new()),
        .. FoodRequestStatusDisplay.All.Select(s => new FilterPreset<FoodFilter>(s.ToString(), FoodRequestStatusDisplay.Name(s), new(s))),
    ];

    public static IReadOnlyList<ListPreset> Orders { get; } =
        [new(OpenFirst, "Was wartet, zuerst"), new("neu", "Die neuesten zuerst"), new("name", "Nach Agent")];

    public static bool Matches(FoodRequestDisplay row, FoodFilter filter, string? search)
        => (filter.Status is null || row.Request.Status == filter.Status)
            && (string.IsNullOrWhiteSpace(search) || row.Request.Lines.Select(l => l.ItemName).Append(row.AgentCodename).Append(row.Request.CaseNumber)
                .Any(v => v.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase)));

    // waits for a decision, then for the hand-out, then the rest
    private static int Turn(FoodRequestStatus status) => status switch { FoodRequestStatus.Requested => 0, FoodRequestStatus.Approved => 1, _ => 2 };

    public static IReadOnlyList<FoodRequestDisplay> Ordered(IEnumerable<FoodRequestDisplay> rows, string order) => (order switch
    {
        "neu" => rows.OrderByDescending(r => r.Request.CreatedAt),
        "name" => rows.OrderBy(r => r.AgentCodename, StringComparer.CurrentCultureIgnoreCase).ThenByDescending(r => r.Request.CreatedAt),
        // who waits longest comes first, what is done the other way round
        _ => rows.OrderBy(r => Turn(r.Request.Status))
            .ThenBy(r => Turn(r.Request.Status) < 2 ? r.Request.CreatedAt.Ticks : -r.Request.CreatedAt.Ticks),
    }).ToList();

    private static string Group(FoodRequestStatus status) => Turn(status) switch
    {
        0 => "Warten auf eine Entscheidung",
        1 => "Warten auf die Ausgabe",
        _ => "Erledigt",
    };

    private static string Asked(FoodRequestDisplay row) => NumberWords.Start(FoodRecord.Pieces(row.Request.FoodRequested, row.Request.DrinkRequested));

    /// <param name="reason">The justification with its names, for the stage.</param>
    public static RowView View(FoodRequestDisplay row, string order, string? reason, DateTime nowUtc)
    {
        var r = row.Request;
        var granted = r.FoodApproved is null && r.DrinkApproved is null ? string.Empty : NumberWords.Start(FoodRecord.Pieces(r.FoodApproved ?? 0, r.DrinkApproved ?? 0));
        var since = $"{(FoodRequestStatusDisplay.IsOpen(r.Status) ? $"wartet {ListWording.Since(r.CreatedAt, nowUtc)}" : $"gestellt am {RecordEntries.Date(r.CreatedAt)}")}, {r.CaseNumber}";
        var purpose = ListWording.Summary(reason);
        return new RowView(r.Id, FoodRecord.Address(r.Id), FoodRecord.Title(r), row.AgentCodename, purpose ?? since,
            // the full words stand on the stage
            new LevelView($"{(granted.Length > 0 ? (r.FoodApproved ?? 0) + (r.DrinkApproved ?? 0) : r.FoodRequested + r.DrinkRequested)} Stück", 0, 0), FoodRequestStatusDisplay.Name(r.Status), FoodRequestStatusDisplay.IsOpen(r.Status),
            order == OpenFirst ? Group(r.Status) : null, FoodRecord.Picture(r),
            new PreviewView(reason, purpose is null ? null : NumberWords.Start(since), [("Angefordert", Asked(row)), ("Genehmigt", granted)]))
        {
            Short = purpose is null ? null : NumberWords.Start(since),
        };
    }

    /// <summary>What waits, above the list.</summary>
    public static string Sentence(IReadOnlyList<FoodRequestDisplay> rows)
    {
        var open = rows.Count(r => r.Request.Status == FoodRequestStatus.Requested);
        var ready = rows.Count(r => r.Request.Status == FoodRequestStatus.Approved);
        var waits = open == 0 ? "Keine Anforderung wartet auf eine Entscheidung"
            : $"{NumberWords.Start(NumberWords.Count(open, "eine Anforderung", "Anforderungen"))} {NumberWords.Verb(open, "wartet", "warten")} auf eine Entscheidung";
        return ready == 0 ? $"{waits}." : $"{waits}, {NumberWords.Count(ready, "eine", "Anforderungen")} auf die Ausgabe.";
    }

    /// <summary>One's own requests, each lighting its heaps.</summary>
    public static IReadOnlyList<EntryView> Own(IReadOnlyList<FoodRequestDisplay> rows)
        => Ordered(rows, OpenFirst).Select(r => new EntryView(FoodRecord.Title(r.Request), FoodRequestStatusDisplay.Name(r.Request.Status),
                $"{Asked(r)}, gestellt am {RecordEntries.Date(r.Request.CreatedAt)}", Href: FoodRecord.Address(r.Request.Id), Scene: FoodRecord.Picture(r.Request)))
            .ToList();

    // ---------- limits ----------

    /// <summary>A glass per agent and kind, the emptiest first.</summary>
    public static IReadOnlyList<GlassTopic> Limits(IReadOnlyList<FoodLimitStatus> rows)
        => FoodKindDisplay.All.Select(kind => new GlassTopic(kind == FoodKind.Drink ? "trinken" : "essen", FoodKindDisplay.Name(kind),
                rows.OrderBy(r => Share(r, kind)).ThenBy(r => r.Codename, StringComparer.CurrentCultureIgnoreCase).Select(r => Glass(r, kind)).ToList()))
            .ToList();

    private static double Share(FoodLimitStatus row, FoodKind kind)
        => row.Limit(kind) <= 0 ? (row.Consumed(kind) > 0 ? -1 : 2) : (double)row.Remaining(kind) / row.Limit(kind);

    private static GlassLine Glass(FoodLimitStatus row, FoodKind kind)
    {
        var own = kind == FoodKind.Drink ? row.DrinkIsOverride : row.FoodIsOverride;
        return new(row.AgentId, row.Codename, $"{row.Remaining(kind)} übrig", own ? "Eigenes Limit" : RankDisplay.Name(row.Rank),
            row.Consumed(kind), row.Limit(kind), row.Remaining(kind) < 0, $"/personal/{Uri.EscapeDataString(row.AgentId)}?tab=verpflegung",
            new PreviewView(null, null,
            [
                ("Essen", $"{row.FoodConsumed} von {row.FoodLimit} verbraucht"),
                ("Trinken", $"{row.DrinkConsumed} von {row.DrinkLimit} verbraucht"),
                ("Dienstgrad", RankDisplay.Name(row.Rank)),
            ])) { Kind = kind };
    }

    public static string LimitSentence(IReadOnlyList<FoodLimitStatus> rows)
    {
        var over = rows.Count(r => r.FoodRemaining < 0 || r.DrinkRemaining < 0);
        var used = rows.Count(r => r.FoodConsumed + r.DrinkConsumed > 0);
        return rows.Count == 0 ? "Sobald Agenten freigegeben sind, stehen hier ihre Wochenlimits."
            : over > 0 ? $"{NumberWords.Start(NumberWords.Count(over, "ein Agent", "Agenten"))} {NumberWords.Verb(over, "liegt", "liegen")} diese Woche über dem Limit."
            : used == 0 ? "Diese Woche hat noch niemand etwas geholt."
            : $"Diese Woche {NumberWords.Verb(used, "hat", "haben")} {NumberWords.Count(used, "ein Agent", "Agenten")} etwas geholt, über dem Limit liegt niemand.";
    }

    // ---------- catalogue ----------

    /// <summary>The positions under what they are, in the order of the catalogue.</summary>
    /// <param name="evidence">The viewer may open the evidence room, so pictures and items show.</param>
    public static IReadOnlyList<ShelfView> Shelves(IReadOnlyList<FoodItemDisplay> items, bool evidence)
        => items.GroupBy(i => i.Item.Kind).OrderBy(g => g.Key)
            .Select(g => new ShelfView(g.Key == FoodKind.Drink ? "trinken" : "essen", FoodKindDisplay.Name(g.Key), g.Select(i => Line(i, evidence)).ToList()))
            .ToList();

    private static ShelfLine Line(FoodItemDisplay row, bool evidence)
        => new(row.Item.Id, new EntryView(row.Name, row.OnHand > 0 ? $"{row.OnHand} auf Lager" : "Nichts auf Lager",
                row.Item.IsActive ? $"Höchstens {row.Item.MaxQuantity} je Anforderung" : "Gerade nicht zu haben", Urgent: row.OnHand <= 0,
                Scene: evidence && row.HasImage
                    ? Scenes.Scenes.Photo(ImageVariants.Url($"/dateien/asservate/{row.Item.EvidenceItemId}", ImageVariants.Medium), row.Name)
                    : AnalysisScenes.Heaps([new ScenePart(row.Name, row.OnHand)])),
            [], row.Item.Description, evidence ? ("Zum Gegenstand", $"/asservatenkammer/item/{row.Item.EvidenceItemId}") : null);
}
