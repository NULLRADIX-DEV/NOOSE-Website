using NOOSE_Website.Components.Common.Shared;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Models.Timeline;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Analysis;

/// <summary>Filter of the chronicle as the address keeps it; lists are comma separated, days are local.</summary>
/// <param name="Span">Start of the one span of the drawing the rows are narrowed to.</param>
public sealed record ChronicleFilter(int Days = ChronicleFilter.DefaultDays, DateTime? From = null, DateTime? To = null, string Types = "",
    string Agents = "", string Categories = "", DateTime? Span = null)
{
    public const int DefaultDays = 30;

    /// <summary>The days shown, both included.</summary>
    public (DateTime First, DateTime Last) Period(DateTime today)
    {
        if (From is { } from && To is { } to)
        {
            // may be reversed
            return from <= to ? (from.Date, to.Date) : (to.Date, from.Date);
        }
        return (today.Date.AddDays(-(Days - 1)), today.Date);
    }

    public IReadOnlyList<TimelineCategory> Kinds
        => ChronicleViews.Split(Categories).Select(c => Enum.TryParse<TimelineCategory>(c, true, out var kind) ? kind : (TimelineCategory?)null)
            .OfType<TimelineCategory>().ToList();
}

/// <summary>One event with a key of its own.</summary>
public sealed record ChronicleRow(string Key, ChronikEvent Event);

/// <summary>Rows, sentences and drawing of the chronicle; only what the service returned.</summary>
public static class ChronicleViews
{
    private const int ChangeLimit = 4;
    private const int PlaceLimit = 90;

    public static readonly IReadOnlyList<FilterPreset<ChronicleFilter>> Presets =
    [
        new("1", "Heute", new(1)),
        new("7", "7 Tage", new(7)),
        new("30", "30 Tage", new()),
        new("90", "90 Tage", new(90)),
    ];

    public static IReadOnlyList<ListPreset> Orders { get; } = [new("neu", "Das Neueste zuerst")];

    public static IReadOnlyList<string> Split(string? value)
        => string.IsNullOrWhiteSpace(value) ? [] : value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    /// <summary>Sorted, so that equal choices are equal filters.</summary>
    public static string Join(IEnumerable<string> values) => string.Join(',', values.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal));

    public static IEnumerable<(string Name, string? Value)> Pairs(ChronicleFilter filter) =>
    [
        ("zeit", filter.From is null && filter.Days != ChronicleFilter.DefaultDays ? $"{filter.Days}" : null),
        ("von", filter.From?.ToString("yyyy-MM-dd")),
        ("bis", filter.To?.ToString("yyyy-MM-dd")),
        ("typ", filter.Types),
        ("agent", filter.Agents),
        ("kat", filter.Categories),
        ("ab", filter.Span?.ToString("yyyy-MM-ddTHH:mm")),
    ];

    /// <summary>Unknown types, agents and kinds are dropped.</summary>
    public static ChronicleFilter Read(string query, ChronikFilterOptions options)
    {
        var days = int.TryParse(QueryState.Read(query, "zeit"), out var read) && Presets.Any(p => p.Filter.Days == read) ? read : ChronicleFilter.DefaultDays;
        var (from, to) = (Day(QueryState.Read(query, "von")), Day(QueryState.Read(query, "bis")));
        if (from is null || to is null)
        {
            (from, to) = (null, null);
        }
        return new ChronicleFilter(from is null ? days : ChronicleFilter.DefaultDays, from, to,
            Join(Split(QueryState.Read(query, "typ")).Where(options.Types.Contains)),
            Join(Split(QueryState.Read(query, "agent")).Where(a => options.Agents.Any(o => o.Id == a))),
            Join(Split(QueryState.Read(query, "kat")).Select(k => Enum.TryParse<TimelineCategory>(k, true, out var kind) ? $"{kind}" : null).OfType<string>()),
            DateTime.TryParse(QueryState.Read(query, "ab"), out var span) ? span : null);
    }

    public static ChronikQuery Query(ChronicleFilter filter, DateTime fromUtc, DateTime toUtc, string? text, DateTime? before = null)
    {
        var (types, agents, kinds) = (Split(filter.Types), Split(filter.Agents), filter.Kinds);
        return new ChronikQuery(fromUtc, toUtc, types.Count == 0 ? null : types, agents.Count == 0 ? null : agents,
            kinds.Count == 0 ? null : kinds, string.IsNullOrWhiteSpace(text) ? null : text, before);
    }

    /// <summary>Exclusive end of a span.</summary>
    public static DateTime EndOf(DateTime start, ChronikBucketUnit unit) => unit switch
    {
        ChronikBucketUnit.Hour => start.AddHours(1),
        ChronikBucketUnit.Week => start.AddDays(7),
        ChronikBucketUnit.Month => start.AddMonths(1),
        _ => start.AddDays(1),
    };

    public static string NameOf(DateTime start, ChronikBucketUnit unit) => unit switch
    {
        ChronikBucketUnit.Hour => $"{start:HH} Uhr",
        ChronikBucketUnit.Week => $"ab {start.ToString("d. MMM", NumberWords.German)}",
        ChronikBucketUnit.Month => start.ToString("MMMM yyyy", NumberWords.German),
        _ => start.ToString("d. MMM", NumberWords.German),
    };

    /// <summary>What the drawing shows of the whole period; null while nothing happened.</summary>
    /// <param name="lastSeen">Local time of the last visit.</param>
    public static string? Stock(ChronikDensity density, DateTime? lastSeen)
        => density.Buckets.Count == 0 || density.Total == 0 ? null
            : AnalysisScenes.ThreadStock(density.Buckets.Select(b => b.Total).ToList(), density.Buckets.Select(b => NameOf(b.StartLocal, density.Unit)).ToList(),
                lastSeen is { } seen ? Place(density, seen) : 1);

    /// <summary>Where a moment lies on the thread, from 0 to 1.</summary>
    public static double Place(ChronikDensity density, DateTime local)
    {
        var spans = density.Buckets;
        if (spans.Count == 0 || local <= spans[0].StartLocal)
        {
            return 0;
        }
        var at = spans.Count - 1;
        while (at > 0 && spans[at].StartLocal > local)
        {
            at--;
        }
        var (start, end) = (spans[at].StartLocal, EndOf(spans[at].StartLocal, density.Unit));
        return Math.Clamp((at + Math.Min(1, (local - start) / (end - start))) / spans.Count, 0, 1);
    }

    public static RowView View(ChronicleRow row, ChronikDensity density, DateTime? lastSeen, DateTime today, IReadOnlyDictionary<string, string> realNames, string own)
    {
        var e = row.Event;
        var local = e.Timestamp.ToLocalTime();
        var actor = AgentWords.Named(e.ActorName, e.ActorId, realNames);
        var fresh = lastSeen is { } seen && local > seen;
        var facts = new List<(string, string)> { ("Wer", actor), ("Wann", local.ToString("dd.MM.yyyy HH:mm")), ("Art", TimelineCategoryDisplay.Name(e.Category)) };
        return new RowView(row.Key, e.RecordDeleted || string.IsNullOrEmpty(e.Href) ? own : e.Href, e.Name, RecordTypeDisplay.Name(e.EntityType),
            RecordEntries.Plain(PageText.Then(e.Title, actor), PlaceLimit) ?? e.Title, null, e.RecordDeleted ? "im Papierkorb" : $"{local:HH:mm}", false,
            fresh ? $"Neu, {DayName(local, today)}" : DayName(local, today),
            density.Total == 0 ? AnalysisScenes.Quiet : AnalysisScenes.Thread(Place(density, local), local.Date == today.Date ? $"{local:HH:mm}" : local.ToString("d. MMM", NumberWords.German)),
            new PreviewView(string.IsNullOrWhiteSpace(e.Detail) ? e.Title : RecordEntries.Plain(e.Detail, 240), null, facts, Changes(e.Changes)) { Agents = NamedAgent.Of(e.ActorId, e.ActorName) });
    }

    /// <summary>Up to four fields with their old and new value.</summary>
    public static string? Changes(IReadOnlyList<AuditDisplay.FieldChange>? changes)
    {
        if (changes is not { Count: > 0 })
        {
            return null;
        }
        var text = string.Join("; ", changes.Take(ChangeLimit).Select(c => $"{c.Field}: {PageText.Then(Value(c.Alt), $"jetzt {PageText.Open(Value(c.New))}")}"));
        return changes.Count > ChangeLimit ? $"{text} und {changes.Count - ChangeLimit} weitere" : text;
    }

    /// <summary>A stored dash is an empty field.</summary>
    public static string Value(string text) => text is "" or "\u2014" ? "leer" : text;

    public static string DayName(DateTime local, DateTime today)
        => local.Date == today.Date ? "Heute"
            : local.Date == today.Date.AddDays(-1) ? "Gestern"
            : local.ToString(local.Year == today.Year ? "dddd, d. MMMM" : "dddd, d. MMMM yyyy", NumberWords.German);

    private static DateTime? Day(string? value) => DateTime.TryParse(value, out var day) ? day.Date : null;
}
