using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Public;
using NOOSE_Website.Services.Public;

namespace NOOSE_Website.Models.TipDesk;

/// <summary>The switches of a tip tray.</summary>
public sealed record TipFilter(bool Mine = false, bool Captures = false, bool Collapsed = false);

/// <summary>Filters, orders and rows of the tip trays; only what the service returned.</summary>
public static class TipListRules
{
    public const string DefaultOrder = "dringend";

    private const int NameLimit = 60;

    public static IReadOnlyList<FilterPreset<TipFilter>> Presets { get; } =
    [
        new("alle", "Alle", new()),
        new("meine", "Nur meine", new(Mine: true)),
        new("ergreifung", "Nur Ergreifungen", new(Captures: true)),
        new("zusammen", "Dubletten zusammengefasst", new(Collapsed: true)),
    ];

    public static IReadOnlyList<ListPreset> Orders { get; } = [new(DefaultOrder, "Dringendste zuerst"), new("neu", "Die neuesten zuerst")];

    /// <summary>The client-side switches; the mine switch is the service's.</summary>
    public static IReadOnlyList<TipRow> Shown(IEnumerable<TipRow> rows, TipFilter filter, string order)
    {
        var kept = filter.Captures ? rows.Where(r => r.Kind == TipKind.Ergreifung) : rows;
        if (filter.Collapsed)
        {
            // the service order decides which row speaks for its group
            kept = kept.GroupBy(r => r.DuplicateGroupId ?? r.Id).Select(g => g.First());
        }
        return (order == "neu"
            ? kept.OrderByDescending(r => r.CreatedAt)
            // what waits for an answer stands first, the rest keeps the service order
            : kept.OrderByDescending(Waits)).ToList();
    }

    public static bool Waits(TipRow row) => row.AwaitingAnswer || CaptureRules.IsUrgent(row.Kind, row.Handover);

    public static string Sentence(TipInboxCounts counts) => counts.New switch
    {
        0 => "Nichts Neues wartet.",
        1 => "Ein neuer Hinweis wartet, niemand hat ihn übernommen.",
        _ => $"{counts.New} neue Hinweise warten, niemand hat sie übernommen.",
    };

    public static LevelView Priority(int priority) => new($"Priorität {priority}",
        priority >= 45 ? 4 : priority >= 20 ? 3 : priority >= 8 ? 2 : 1, 4, priority >= 45);

    public static string Sender(TipRow row) => row.IsAnonymous ? "anonym" : row.CitizenName ?? "unbekannt";

    public static RowView View(TipRow row, bool grouped)
    {
        var text = row.Excerpt.ReplaceLineEndings(" ").Trim();
        var name = text.Length == 0 ? row.CaseNumber : text.Length <= NameLimit ? text : text[..(char.IsHighSurrogate(text[NameLimit - 1]) ? NameLimit - 1 : NameLimit)] + "…";
        var (status, urgent) = Status(row);
        var about = row.WantedCaseNumber is null ? string.Empty : $", zu {row.WantedDisplayName}";
        var marks = string.Join(", ", new[]
        {
            row.DuplicateCount > 1 ? $"{row.DuplicateCount} gleiche Meldungen" : null,
            row.HasAttachment ? "mit Anhang" : null,
        }.Where(m => m is not null));
        var preview = new PreviewView(row.Excerpt, marks.Length > 0 ? marks : null,
        [
            ("Melder", $"{Sender(row)}, {TipTrust.Label(row.TrustTier)}"),
            ("Ausschreibung", row.WantedCaseNumber is null ? string.Empty : $"{row.WantedDisplayName} ({row.WantedCaseNumber})"),
            ("Eingang", MonthWords.Moment(row.CreatedAt)),
        ]);
        return new RowView(row.Id, TipPages.Record(row.Id), name, row.CaseNumber, $"von {Sender(row)}{about}", Priority(row.Priority),
            status, urgent, grouped ? Waits(row) ? "Wartet auf dich" : "Der Reihe nach" : null,
            Scenes.Scenes.Figure("umschlag"), preview);
    }

    private static (string Status, bool Urgent) Status(TipRow row)
    {
        if (row.Kind == TipKind.Ergreifung)
        {
            var word = row.Handover is { } state ? TipHandoverDisplay.ShortName(state) : TipKindDisplay.Name(TipKind.Ergreifung);
            return (word, CaptureRules.IsUrgent(row.Kind, row.Handover));
        }
        if (row.AwaitingAnswer)
        {
            return ("Antwort da", true);
        }
        return string.IsNullOrWhiteSpace(row.HandlerCodename)
            ? (TipStatusDisplay.Name(row.Status), row.Status == TipStatus.Neu)
            : ($"{TipStatusDisplay.Name(row.Status)}, {row.HandlerCodename}", false);
    }
}
