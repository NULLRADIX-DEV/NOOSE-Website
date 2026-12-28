using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Public;

namespace NOOSE_Website.Models.WantedDesk;

/// <summary>Filter of the public notices; null shows every one.</summary>
public sealed record PublicNoticeFilter(string? Stage = null);

/// <summary>Filters, orders and rows of the public wanted notices.</summary>
public static class NoticeListRules
{
    public const string Waiting = "wartet";
    public const string Live = "draussen";
    public const string Drafts = "entwurf";
    public const string Over = "erledigt";

    public static IReadOnlyList<FilterPreset<PublicNoticeFilter>> Presets { get; } =
    [
        new("alle", "Alle", new()),
        new(Waiting, "Wartet auf Freigabe", new(Waiting)),
        new(Live, "Veröffentlicht", new(Live)),
        new(Drafts, "Entwürfe", new(Drafts)),
        new(Over, "Erledigt", new(Over)),
    ];

    public static IReadOnlyList<ListPreset> Orders { get; } =
        [new("stand", "Wartende zuerst"), new("name", "Nach Name"), new("aufrufe", "Meistgesehen zuerst")];

    public static string Stage(PublicWantedStatus status) => status switch
    {
        PublicWantedStatus.Beantragt => Waiting,
        PublicWantedStatus.Veroeffentlicht => Live,
        PublicWantedStatus.Entwurf => Drafts,
        _ => Over,
    };

    private static int Rank(PublicWantedStatus status) => Stage(status) switch
    {
        Waiting => 0,
        Live => 1,
        Drafts => 2,
        _ => 3,
    };

    public static bool Matches(PublicWantedEdit row, PublicNoticeFilter filter, string? search)
        => (filter.Stage is null || Stage(row.Status) == filter.Stage)
            && (string.IsNullOrWhiteSpace(search)
                || new[] { row.DisplayName, row.CaseNumber, row.PersonCaseNumber }
                    .Any(v => v?.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase) == true));

    public static IReadOnlyList<PublicWantedEdit> Ordered(IEnumerable<PublicWantedEdit> rows, string order)
        => (order switch
        {
            "name" => rows.OrderBy(r => r.DisplayName, StringComparer.CurrentCultureIgnoreCase),
            "aufrufe" => rows.OrderByDescending(r => r.ViewCount),
            _ => rows.OrderBy(r => Rank(r.Status)).ThenByDescending(r => r.ModifiedAt),
        }).ToList();

    private static string Heading(PublicWantedStatus status) => Rank(status) switch
    {
        0 => "Wartet auf Freigabe",
        1 => "Steht draußen",
        2 => "Noch Entwurf",
        _ => "Vorbei",
    };

    private static Scenes.Scene Picture(PublicWantedKind kind) => Scenes.Scenes.Figure(kind switch
    {
        PublicWantedKind.Fahrzeug => "wagen",
        PublicWantedKind.Waffe => "waffe",
        _ => "maske",
    });

    public static RowView View(PublicWantedEdit row, bool grouped)
    {
        var numbers = string.Join(", ", new[] { row.CaseNumber, row.PersonCaseNumber }.Where(n => !string.IsNullOrWhiteSpace(n)));
        var preview = new PreviewView(null, null,
        [
            ("Veröffentlicht", row.PublishedAt is { } at
                ? string.Join(", ", new[] { MonthWords.Moment(at), row.PublishedByName }.Where(x => !string.IsNullOrWhiteSpace(x)))
                : string.Empty),
            ("Kopfgeld", row.Bounty > 0 ? $"{row.Bounty:N0} $" : string.Empty),
            ("Aufrufe", row.ViewCount > 0 ? $"{row.ViewCount}" : string.Empty),
        ]) { Agents = NamedAgent.Of(row.PublishedById, row.PublishedByName) };
        return new RowView(row.Id, WantedPages.Entry(WantedPages.Notices, row.Id), row.DisplayName,
            PublicWantedKindDisplay.Name(row.Kind), numbers, LevelView.From(row.HazardLevel),
            PublicWantedStatusDisplay.Name(row.Status), row.Status == PublicWantedStatus.Beantragt,
            grouped ? Heading(row.Status) : null, Picture(row.Kind), preview);
    }
}

/// <summary>Filter of the public organisation profiles; null shows every one.</summary>
public sealed record ProfileFilter(PublicProfileStatus? Status = null);

/// <summary>Filters, orders and rows of the public organisation profiles.</summary>
public static class ProfileListRules
{
    public static IReadOnlyList<FilterPreset<ProfileFilter>> Presets { get; } =
    [
        new("alle", "Alle", new()),
        .. PublicProfileStatusDisplay.All.Select(s => new FilterPreset<ProfileFilter>(s.ToString(), PublicProfileStatusDisplay.Name(s), new(s))),
    ];

    public static IReadOnlyList<ListPreset> Orders { get; } = [new("name", "Nach Name"), new("neu", "Zuletzt veröffentlicht")];

    public static bool Matches(PublicFactionProfileEdit row, ProfileFilter filter, string? search)
        => (filter.Status is null || row.Status == filter.Status)
            && (string.IsNullOrWhiteSpace(search)
                || new[] { row.DisplayName, row.FactionCaseNumber }
                    .Any(v => v?.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase) == true));

    public static IReadOnlyList<PublicFactionProfileEdit> Ordered(IEnumerable<PublicFactionProfileEdit> rows, string order)
        => (order == "neu"
            ? rows.OrderByDescending(r => r.PublishedAt)
            : rows.OrderBy(r => r.DisplayName, StringComparer.CurrentCultureIgnoreCase)).ToList();

    // edited in the file, the one place that knows the faction
    public static RowView View(PublicFactionProfileEdit row)
    {
        var preview = new PreviewView(null, null,
        [
            ("Veröffentlicht", row.PublishedAt is { } at
                ? string.Join(", ", new[] { MonthWords.Moment(at), row.PublishedByName }.Where(x => !string.IsNullOrWhiteSpace(x)))
                : string.Empty),
        ]) { Agents = NamedAgent.Of(row.PublishedById, row.PublishedByName) };
        return new RowView(row.Id, $"/fraktionen/{Uri.EscapeDataString(row.FactionId)}?tab=oeffentlich", row.DisplayName,
            PublicFactionStandingDisplay.Name(row.Standing), row.FactionCaseNumber ?? string.Empty, LevelView.From(row.HazardLevel),
            PublicProfileStatusDisplay.Name(row.Status), false, null, Scenes.Scenes.Group(null), preview);
    }
}

/// <summary>Which objections show; the default is what still waits.</summary>
public sealed record ObjectionStage(bool Decided = false);

/// <summary>Filters, orders and rows of the objections against public notices.</summary>
public static class ObjectionListRules
{
    public static IReadOnlyList<ListPreset> Orders { get; } = [new("neu", "Die neuesten zuerst"), new("name", "Nach Ausschreibung")];

    public static IReadOnlyList<FilterPreset<ObjectionStage>> Presets { get; } =
        [new("offen", "Offen", new()), new("entschieden", "Entschieden", new(true))];

    public static bool Matches(ObjectionRow row, string? search)
        => string.IsNullOrWhiteSpace(search)
            || new[] { row.CaseNumber, row.WantedDisplayName, row.WantedCaseNumber, row.CitizenName }
                .Any(v => v.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase));

    public static IReadOnlyList<ObjectionRow> Ordered(IEnumerable<ObjectionRow> rows, string order)
        => (order == "name"
            ? rows.OrderBy(r => r.WantedDisplayName, StringComparer.CurrentCultureIgnoreCase)
            : rows.OrderByDescending(r => r.DecidedAt ?? r.CreatedAt)).ToList();

    public static RowView View(ObjectionRow row)
    {
        var preview = new PreviewView(null, null,
        [
            ("Ausschreibung", $"{row.WantedCaseNumber}, {PublicWantedStatusDisplay.Name(row.WantedStatus)}"),
            ("Eingang", MonthWords.Moment(row.CreatedAt)),
            ("Vorgang", row.HasCase ? "angelegt" : string.Empty),
        ]);
        return new RowView(row.Id, WantedPages.Entry(WantedPages.Objections, row.Id), row.WantedDisplayName, row.CaseNumber,
            $"von {row.CitizenName}", null, ObjectionStatusDisplay.Name(row.Status), row.Status == ObjectionStatus.Neu, null,
            Scenes.Scenes.Figure("umschlag"), preview);
    }
}
