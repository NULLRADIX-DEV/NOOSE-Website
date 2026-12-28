using System.Globalization;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Organisations;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Announcements;

/// <summary>Which notices the board shows; the values are the ones of <c>?filter=</c>.</summary>
public enum NoticeShow
{
    All,
    /// <summary>Waits for the viewer's acknowledgment.</summary>
    Open,
    Important,
    Broadcast,
    /// <summary>Past the deadline while others still owe it; for who manages the notice.</summary>
    Owed,
}

/// <summary>Filter of the notice board.</summary>
public sealed record NoticeFilter(NoticeShow Show = NoticeShow.All);

/// <summary>A notice with who still owes its acknowledgment past the deadline; the service names them only to managers.</summary>
public sealed record NoticeItem(AnnouncementRow Row, IReadOnlyList<string> Owing);

/// <summary>Rows, order and words of the notice board; only of what the service returned.</summary>
public static class NoticeRules
{
    public const string Address = "/brett";
    public const string DefaultOrder = "offen";

    /// <summary>Section with who has acknowledged.</summary>
    public const string Receipts = "bestaetigungen";

    private const int NamesShown = 10;
    private const int ExcerptLimit = 320;

    private static readonly (NoticeShow Show, string Key, string Label)[] Choices =
    [
        (NoticeShow.All, "alle", "Alle"),
        (NoticeShow.Open, "offen", "Zu bestätigen"),
        (NoticeShow.Important, "wichtig", "Wichtig"),
        (NoticeShow.Broadcast, "broadcast", "In die Glocke gesendet"),
        (NoticeShow.Owed, "ueberfaellig", "Bestätigung überfällig"),
    ];

    public static IReadOnlyList<ListPreset> Orders { get; } = [new(DefaultOrder, "Offenes zuerst"), new("neu", "Die neuesten zuerst")];

    public static string AddressOf(string id) => $"{Address}/{Uri.EscapeDataString(id)}";

    /// <summary>The presets; the overdue ones only where the service named someone.</summary>
    public static IReadOnlyList<FilterPreset<NoticeFilter>> Presets(bool owed)
        => Choices.Where(c => owed || c.Show != NoticeShow.Owed)
            .Select(c => new FilterPreset<NoticeFilter>(c.Key, c.Label, new NoticeFilter(c.Show)))
            .ToList();

    public static string? KeyOf(NoticeFilter filter) => filter.Show == NoticeShow.All ? null : Choices.First(c => c.Show == filter.Show).Key;

    public static NoticeFilter Read(string? key) => new(Choices.FirstOrDefault(c => c.Key == key).Show);

    public static List<NoticeItem> Items(IEnumerable<AnnouncementRow> rows, IReadOnlyList<OverdueAcknowledgment> overdue)
    {
        var owing = overdue.ToDictionary(o => o.AnnouncementId, o => o.Codenames, StringComparer.Ordinal);
        return rows.Select(r => new NoticeItem(r, owing.GetValueOrDefault(r.Id) ?? [])).ToList();
    }

    public static bool Matches(NoticeItem item, NoticeFilter filter, string? search)
        => filter.Show switch
            {
                NoticeShow.Open => item.Row.MustAcknowledge,
                NoticeShow.Important => item.Row.Important,
                NoticeShow.Broadcast => item.Row.AsBroadcast,
                NoticeShow.Owed => item.Owing.Count > 0,
                _ => true,
            }
            && (string.IsNullOrWhiteSpace(search)
                || new[] { item.Row.Title, item.Row.CaseNumber, item.Row.CreatorCodename, item.Row.TargetDisplay }
                    .Any(v => v?.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase) == true));

    /// <summary>What the viewer owes stands first, then the pinned ones, then the newest.</summary>
    public static IReadOnlyList<NoticeItem> Ordered(IEnumerable<NoticeItem> items, string order)
        => (order == "neu"
            ? items.OrderByDescending(i => i.Row.CreatedAt)
            : items.OrderBy(i => Place(i.Row))
                .ThenBy(i => i.Row.MustAcknowledge ? i.Row.AcknowledgmentDueAt ?? DateTime.MaxValue : DateTime.MaxValue)
                .ThenByDescending(i => i.Row.CreatedAt)).ToList();

    private static int Place(AnnouncementRow row) => row.MustAcknowledge ? 0 : row.Important ? 1 : 2;

    /// <summary>What waits for the viewer, in one sentence.</summary>
    public static string Sentence(IReadOnlyList<NoticeItem> items, DateTime nowUtc)
    {
        var open = items.Where(i => i.Row.MustAcknowledge).ToList();
        var late = open.Count(i => AcknowledgmentRules.IsOverdue(i.Row.AcknowledgmentDueAt, nowUtc));
        return (open.Count, late) switch
        {
            (0, _) => "Du hast alles bestätigt.",
            (1, 0) => "Ein Aushang wartet auf deine Bestätigung.",
            (1, _) => "Ein Aushang wartet auf deine Bestätigung, die Frist ist abgelaufen.",
            (_, 0) => $"{Upper(open.Count)} Aushänge warten auf deine Bestätigung.",
            _ => $"{Upper(open.Count)} Aushänge warten auf deine Bestätigung, {(late == 1 ? "eine Frist ist" : $"{ListWording.Count(late)} Fristen sind")} abgelaufen.",
        };
    }

    private static string Upper(int count)
    {
        var word = ListWording.Count(count);
        return char.ToUpper(word[0], CultureInfo.InvariantCulture) + word[1..];
    }

    /// <summary>The state of a notice for this viewer; managers read how many have acknowledged.</summary>
    public static (string? Word, bool Urgent) State(AnnouncementRow row, DateTime nowUtc)
    {
        if (!row.AcknowledgmentRequired)
        {
            return (row.Important ? "Wichtig" : null, false);
        }
        if (row.MustAcknowledge)
        {
            return AcknowledgmentRules.IsOverdue(row.AcknowledgmentDueAt, nowUtc) ? ("Frist abgelaufen", true)
                : (row.AcknowledgmentDueAt is { } due ? $"Bis {MonthWords.Day(due)} bestätigen" : "Bitte bestätigen", true);
        }
        return row.MayManage ? (Share(row), false) : (row.AlreadyAcknowledged ? "Bestätigt" : null, false);
    }

    public static string Share(AnnouncementRow row) => $"{row.AcknowledgedCount} von {row.TotalCount} bestätigt";

    /// <summary>The names still missing, the rest as a number.</summary>
    public static string Names(IReadOnlyList<string> codenames)
        => string.Join(", ", codenames.Take(NamesShown)) + (codenames.Count > NamesShown ? $" und {codenames.Count - NamesShown} weitere" : string.Empty);

    /// <summary>Who may read it, as words.</summary>
    public static string Audience(AnnouncementRow row)
        => string.IsNullOrWhiteSpace(row.TargetDisplay) ? AnnouncementAudienceDisplay.Name(row.Audience) : row.TargetDisplay;

    public static Scenes.Scene Picture(AnnouncementRow row)
        => Scenes.Scenes.Figure(row.MustAcknowledge ? "unterschrift" : row.AlreadyAcknowledged ? "haken" : "schrift");

    /// <param name="excerpt">The text as this viewer reads it.</param>
    public static RowView View(NoticeItem item, string order, string? excerpt, DateTime nowUtc)
    {
        var row = item.Row;
        var (status, urgent) = State(row, nowUtc);
        var text = excerpt is { Length: > ExcerptLimit } ? $"{excerpt[..(char.IsHighSurrogate(excerpt[ExcerptLimit - 1]) ? ExcerptLimit - 1 : ExcerptLimit)].TrimEnd()}…" : excerpt;
        var preview = new PreviewView(row.Title, item.Owing.Count > 0 ? $"Die Frist ist abgelaufen, es fehlen: {Names(item.Owing)}" : row.AsBroadcast ? "Auch in die Glocke gesendet" : null,
        [
            ("Für", Audience(row)),
            ("Bestätigt", row is { MayManage: true, AcknowledgmentRequired: true } ? $"{row.AcknowledgedCount} von {row.TotalCount}" : string.Empty),
            ("Aktenzeichen", row.CaseNumber),
        ], text);
        return new RowView(row.Id, AddressOf(row.Id), row.Title, MonthWords.Day(row.CreatedAt), row.CreatorCodename ?? "System",
            null, status, urgent, order == "neu" ? MonthWords.Month(row.CreatedAt) : Group(row), Picture(row), preview)
        {
            Short = excerpt is null ? string.Empty : ListWording.Summary(excerpt) ?? string.Empty,
        };
    }

    private static string Group(AnnouncementRow row) => Place(row) switch
    {
        0 => "Wartet auf deine Bestätigung",
        1 => "Angepinnt",
        _ => "Neueste",
    };

    /// <summary>The pages of one notice; who has acknowledged is for its author and the leadership.</summary>
    public static IReadOnlyList<SectionLink> Sections(AnnouncementRow row)
    {
        var links = new List<SectionLink>
        {
            new(OrgSections.List, "Alle Aushänge", string.Empty, string.Empty, Address),
            new(OrgSections.Overview, "Aushang", "Aushang", string.Empty, AddressOf(row.Id)),
        };
        if (row is { MayManage: true, AcknowledgmentRequired: true })
        {
            links.Add(new(Receipts, "Bestätigungen", "Aushang", "Wer hat es gelesen?", $"{AddressOf(row.Id)}?tab={Receipts}"));
        }
        return links;
    }

    /// <summary>Who has acknowledged, the missing ones first; codenames, never real names.</summary>
    public static List<EntryView> ReceiptEntries(IReadOnlyList<AcknowledgmentRow> rows)
        => rows.OrderBy(r => r.AcknowledgedAt is not null).ThenBy(r => r.Codename, StringComparer.CurrentCulture)
            .Select(r => new EntryView(r.Codename, r.AcknowledgedAt is { } at ? MonthWords.Moment(at) : "Offen",
                Scene: Scenes.Scenes.Figure(r.AcknowledgedAt is null ? "unterschrift" : "haken")) { Agents = NamedAgent.Of(r.AgentId, r.Codename) })
            .ToList();

    /// <summary>The deadline and what happens at it.</summary>
    public static string? Deadline(DateTime? dueUtc, DateTime nowUtc)
        => dueUtc is not { } due ? null
            : AcknowledgmentRules.IsOverdue(due, nowUtc)
                ? $"Die Frist ist am {MonthWords.Moment(due)} abgelaufen. Wer noch offen ist, wird einmal erinnert."
                : $"Frist bis {MonthWords.Moment(due)}. Wer dann noch offen ist, wird einmal erinnert.";
}
