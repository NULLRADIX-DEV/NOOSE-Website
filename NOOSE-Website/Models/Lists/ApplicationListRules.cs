using System.Globalization;
using NOOSE_Website.Data.Entities.Recruiting;
using NOOSE_Website.Models.Abstractions;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Recruiting;

namespace NOOSE_Website.Models.Lists;

/// <summary>Which applications a preset shows.</summary>
public enum ApplicationShow
{
    All = 0,
    Open = 1,
    Mine = 2,
    Oral = 3,
    Decided = 4,
    Internal = 5,
}

/// <summary>Every filter of the application list besides search and order.</summary>
public sealed record ApplicationListFilter(ApplicationShow Show = ApplicationShow.Open,
    ApplicationListTab Stage = ApplicationListTab.Alle, ApplicationStreamFilter Stream = ApplicationStreamFilter.Alle)
{
    /// <summary>Title of the job; null for every one.</summary>
    public string? Posting { get; init; }

    /// <summary>The archive holds decided applications only, the open ones alone would leave it empty.</summary>
    public ApplicationListFilter Settled()
        => Stage == ApplicationListTab.Archiv && Show == ApplicationShow.Open ? this with { Show = ApplicationShow.All } : this;
}

/// <summary>Presets, orders and groups of the application list.</summary>
public static class ApplicationListRules
{
    public const string All = "alle";
    public const string Open = "offen";
    public const string DefaultOrder = "neu";

    public const string Waiting = "Wartet auf dich";
    public const string Unassigned = "Noch niemand zuständig";
    public const string Colleagues = "Bei Kollegen";
    public const string Decided = "Entschieden";

    private static readonly StringComparer German = StringComparer.Create(CultureInfo.GetCultureInfo("de-DE"), true);

    private static readonly IReadOnlyList<string> GroupOrder = [Waiting, Unassigned, Colleagues, Decided];

    public static IReadOnlyList<FilterPreset<ApplicationListFilter>> Presets { get; } =
    [
        new(Open, "Nur offene", new(ApplicationShow.Open)),
        new(All, "Alle Bewerbungen", new(ApplicationShow.All)),
        new("meine", "Nur meine", new(ApplicationShow.Mine)),
        new("muendlich", "Nur mündliche", new(ApplicationShow.Oral)),
        new("intern", "Nur interne", new(ApplicationShow.Internal)),
        new("fertig", "Nur entschiedene", new(ApplicationShow.Decided)),
    ];

    public static IReadOnlyList<ListPreset> Orders { get; } =
    [
        new(DefaultOrder, "Die neuesten zuerst"),
        new("schritt", "Die am weitesten zuerst"),
        new("name", "Von A bis Z"),
    ];

    /// <summary>A known order key, else the default.</summary>
    public static string KnownOrder(string? key) => Orders.Any(o => o.Key == key) ? key! : DefaultOrder;

    /// <summary>Whether a preset shows this application.</summary>
    public static bool Shows(ApplicationShow show, BewerbungStatus status, BewerbungKind kind, string? handlerId, string? meId, bool isInternal = false)
        => show switch
        {
            ApplicationShow.Open => !BewerbungStatusDisplay.IsTerminal(status),
            ApplicationShow.Mine => IsMine(handlerId, meId),
            ApplicationShow.Oral => kind == BewerbungKind.Muendlich,
            ApplicationShow.Internal => isInternal,
            ApplicationShow.Decided => BewerbungStatusDisplay.IsTerminal(status),
            _ => true,
        };

    /// <summary>Preset, stage and stream together.</summary>
    public static bool Matches(Bewerbung b, ApplicationListFilter filter, string? meId,
        IReadOnlyList<ITestAttempt>? attempts, DateTime now)
        => Shows(filter.Show, b.Status, b.Kind, b.AssignedAgentId, meId, b.IsInternal)
           && (filter.Posting is null || filter.Posting == b.PostingTitle)
           && ApplicationOverview.MatchesStream(filter.Stream, b.StreamConsent)
           && ApplicationOverview.InTabTests(filter.Stage, b.Status, attempts, now);

    /// <summary>How many applications stand in each stage of the filter sheet.</summary>
    public static IReadOnlyDictionary<ApplicationListTab, int> StageCounts(IReadOnlyList<Bewerbung> all,
        Func<string, IReadOnlyList<ITestAttempt>?> attempts, DateTime now)
        => ApplicationOverview.Tabs.ToDictionary(t => t,
            t => all.Count(b => ApplicationOverview.InTabTests(t, b.Status, attempts(b.Id), now)));

    public static bool IsMine(string? handlerId, string? meId) => !string.IsNullOrEmpty(meId) && handlerId == meId;

    public static string Group(Bewerbung b, string? meId)
        => BewerbungStatusDisplay.IsTerminal(b.Status) ? Decided
            : IsMine(b.AssignedAgentId, meId) ? Waiting
            : string.IsNullOrEmpty(b.AssignedAgentId) ? Unassigned
            : Colleagues;

    /// <summary>Groups first, the chosen order inside them.</summary>
    public static List<Bewerbung> Arrange(IEnumerable<Bewerbung> source, string order, string? meId)
    {
        var grouped = source.OrderBy(b => GroupOrder.ToList().IndexOf(Group(b, meId)));
        var sorted = KnownOrder(order) switch
        {
            "name" => grouped.ThenBy(b => b.Name, German),
            "schritt" => grouped.ThenByDescending(b => ApplicationSteps.Index(b.Status)).ThenByDescending(b => b.SubmittedAt),
            _ => grouped.ThenByDescending(b => b.SubmittedAt),
        };
        return sorted.ThenBy(b => b.Id, StringComparer.Ordinal).ToList();
    }
}
