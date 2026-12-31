using NOOSE_Website.Models.Analysis;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Feedback;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Models.Workspace;
using NOOSE_Website.Navigation;
using NOOSE_Website.Navigation.Shell;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Own;

/// <summary>Reports about the site as rows, and the pages of /feedback.</summary>
public static class ReportRows
{
    public const string Address = "/feedback";
    public const string Write = "melden";
    public const string Mine = "meine";
    public const string All = "eingang";

    private const int NameLimit = 90;
    private const int PreviewLimit = 280;

    public static string Known(string? tab) => tab is Mine or All ? tab : Write;

    public static string Of(string tab) => tab == Write ? Address : $"{Address}?tab={tab}";

    /// <summary>One report with everything about it.</summary>
    public static string Report(string tab, string id) => $"{Of(tab)}{(tab == Write ? '?' : '&')}meldung={Uri.EscapeDataString(id)}";

    public static IReadOnlyList<SideLink> Pages(string current) =>
    [
        new("Melden", Of(Write), null, current == Write, Write),
        new("Meine Meldungen", Of(Mine), null, current == Mine, Mine),
        new("Alle Meldungen", Of(All), null, current == All, All),
    ];

    public static IReadOnlyList<WorkspaceView<FeedbackRow>> Views { get; } =
    [
        new(WorkspaceRows.Everything, "Alle"),
        new("neu", "Noch neu", r => r.Status == FeedbackStatus.New),
        new("arbeit", "Kommt", r => r.Status is FeedbackStatus.Accepted or FeedbackStatus.InProgress),
        new("fertig", "Umgesetzt", r => r.Status == FeedbackStatus.Done),
        new("nicht", "Kommt nicht", r => r.Status is FeedbackStatus.Rejected or FeedbackStatus.Deferred),
    ];

    /// <summary>The kind as one says it.</summary>
    public static string Kind(FeedbackKind kind) => kind switch
    {
        FeedbackKind.Bug => "Fehler",
        FeedbackKind.Complaint => "Mangel",
        FeedbackKind.FeatureRequest => "Wunsch",
        _ => "Verbesserung",
    };

    public static string Hint(FeedbackKind kind) => kind switch
    {
        FeedbackKind.Improvement => "Eine Idee, wie etwas besser werden könnte.",
        FeedbackKind.Bug => "Etwas auf der Website geht nicht.",
        FeedbackKind.Complaint => "Etwas ist schlecht oder unübersichtlich, eine Idee hast du nicht.",
        FeedbackKind.FeatureRequest => "Etwas ganz Neues, das es noch nicht gibt.",
        _ => string.Empty,
    };

    /// <summary>The page a report is about, by its name.</summary>
    public static string? Page(FeedbackRow row) => row.PageRoute is { } route ? NavCatalog.ByRoute(route)?.Label ?? route : null;

    public static string? PageAddress(FeedbackRow row)
        => row.PageRoute is { } route ? Scene.LocalAddress(route + (row.PageTab is { } tab ? "?tab=" + tab : "")) : null;

    /// <summary>The words without tokens; a list resolves none.</summary>
    private static string Plain(string text, int limit) => RecordEntries.Plain(text, limit) ?? "Ohne Text";

    public static IEnumerable<FeedbackRow> Found(IEnumerable<FeedbackRow> rows, string? search)
        => string.IsNullOrWhiteSpace(search) ? rows : rows.Where(row => new[] { Plain(row.Text, int.MaxValue), row.AgentCodename, Page(row), Kind(row.Kind) }
            .Any(t => t?.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase) == true));

    public static Scene Picture(FeedbackStatus status) => Scenes.Scenes.Figure(status switch
    {
        FeedbackStatus.Done => "haken",
        FeedbackStatus.InProgress => "zahnrad",
        FeedbackStatus.Accepted => "stift",
        FeedbackStatus.Rejected => "schloss",
        FeedbackStatus.Deferred => "wieder",
        _ => "umschlag",
    });

    /// <param name="own">One's own list does not repeat the name.</param>
    public static RowView View(FeedbackRow row, string tab, bool own)
    {
        var page = Page(row);
        var place = string.Join(", ", new[] { page, own ? null : row.AgentCodename, MonthWords.Day(row.CreatedAt) }.Where(p => p is not null));
        return new RowView(row.Id, Report(tab, row.Id), Plain(row.Text, NameLimit), Kind(row.Kind), place, null, FeedbackStatusDisplay.Name(row.Status), false,
            MonthWords.Month(row.CreatedAt), Picture(row.Status), new PreviewView(Plain(row.Text, PreviewLimit), row.DecidedAt is null ? null : "Die Führung hat geantwortet.",
                [("Seite", page ?? ""), ("Von", own ? "" : row.AgentCodename), ("Gemeldet", MonthWords.Moment(row.CreatedAt))]) { Agents = own ? [] : NamedAgent.Of(row.AgentId, row.AgentCodename) })
        {
            Short = string.Empty,
        };
    }

    public static string Sentence(IReadOnlyList<FeedbackRow> rows, bool own)
    {
        if (rows.Count == 0)
        {
            return own ? "Du hast noch nichts gemeldet." : "Noch hat niemand etwas gemeldet.";
        }
        var (done, fresh) = (rows.Count(r => r.Status == FeedbackStatus.Done), rows.Count(r => r.Status == FeedbackStatus.New));
        if (rows.Count == 1)
        {
            return $"Die einzige Meldung ist {(done == 1 ? "umgesetzt" : fresh == 1 ? "noch neu" : "nicht umgesetzt")}.";
        }
        var all = $"{NumberWords.Part(done, rows.Count, "Meldungen")} {NumberWords.Verb(done, "ist", "sind")} umgesetzt";
        return fresh == 0 ? $"{all}." : $"{all}, {(fresh == 1 ? "eine" : NumberWords.Of(fresh))} {NumberWords.Verb(fresh, "ist", "sind")} noch neu.";
    }
}
