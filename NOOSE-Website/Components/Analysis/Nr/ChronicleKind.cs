using System.Security.Claims;
using NOOSE_Website.Components.Common.Nr;
using NOOSE_Website.Models.Analysis;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Timeline;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Lists;

namespace NOOSE_Website.Components.Analysis.Nr;

/// <summary>What the list of the chronicle shows above its rows.</summary>
/// <param name="ReadAtUtc">When the first rows were read.</param>
public sealed record ChronicleState(ChronikDensity Density, ChronicleFilter Filter, bool Searched, DateTime ReadAtUtc);

/// <summary>The chronicle as a list; its service pages by whole days, so rows are kept until a page is full.</summary>
public sealed class ChronicleKind(IGlobalChronikService chronicle, ClaimsPrincipal user, ChronikFilterOptions options, DateTime? lastSeenUtc,
    IReadOnlyDictionary<string, string> realNames, Func<ChronicleFilter, Task<ChronicleFilter?>> pick, Func<ChronicleState, Task> loaded)
    : IRecordListKind<ChronicleRow, ChronicleFilter, ChronicleRow>
{
    private readonly List<ChronicleRow> _rows = [];
    private readonly HashSet<string> _keys = new(StringComparer.Ordinal);
    private readonly SemaphoreSlim _gate = new(1, 1);
    private ChronikDensity _density = ChronikDensity.Empty;
    private ChronicleFilter? _counted;
    private (ChronicleFilter Filter, string? Search)? _asked;
    private DateTime _from;
    private DateTime _to;
    private DateTime? _cursor;
    private bool _more;

    public string EntityType => "Chronik";

    public string Plural => "Ereignisse";

    public string NoneFound => "Dazu ist nichts passiert";

    public string NoneReleased => "Für Ihre Behörde wurde nichts freigegeben.";

    public IReadOnlyList<ListPreset> Orders => ChronicleViews.Orders;

    public string KnownOrder(string? key) => ChronicleViews.Orders[0].Key;

    public IReadOnlyList<ListSort> Sorts(string order) => [new ListSort(order, false)];

    public ChronicleFilter Everything { get; } = new();

    public IReadOnlyList<FilterPreset<ChronicleFilter>> PresetsFor(bool partner) => ChronicleViews.Presets;

    public IEnumerable<(string Name, string? Value)> FilterPairs(ChronicleFilter filter) => ChronicleViews.Pairs(filter);

    public ChronicleFilter ReadFilter(string query, ClaimsPrincipal actor) => ChronicleViews.Read(query, options);

    public Task<ChronicleFilter?> PickAsync(ChronicleFilter current, ClaimsPrincipal actor) => pick(current);

    public string? PrefetchKey(ChronicleFilter filter, ListRequest request) => null;

    public async Task<ListPage<ChronicleRow>> GetPageAsync(ChronicleFilter filter, ListRequest request, ViewerScope scope, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (request.Page == 0 || _asked != (filter, request.Search))
            {
                await StartAsync(filter, request.Search, cancellationToken);
            }
            var size = ListRequest.Clamp(request.PageSize);
            while (_more && _rows.Count < request.Skip + size)
            {
                await ReadAsync(filter, request.Search, _cursor, cancellationToken);
            }
            // while older days wait, the period's own figure where it fits these rows
            var known = filter.Span is null && string.IsNullOrWhiteSpace(request.Search) ? _density.Total : 0;
            return new ListPage<ChronicleRow>(_rows.Skip(request.Skip).Take(size).ToList(), _more ? Math.Max(known, _rows.Count + 1) : _rows.Count);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task StartAsync(ChronicleFilter filter, string? search, CancellationToken cancellationToken)
    {
        var readAt = DateTime.UtcNow;
        var (first, last) = filter.Period(DateTime.Now);
        var windowFrom = Utc(first);
        // up to now, where the period ends today
        var windowTo = filter.From is null ? readAt.AddMinutes(1) : Utc(last.AddDays(1));
        _rows.Clear();
        _keys.Clear();
        (_cursor, _more) = (null, false);

        // the drawing keeps the whole period and knows no search
        var counted = filter with { Span = null };
        if (_counted != counted)
        {
            _density = await chronicle.GetDensityAsync(ChronicleViews.Query(filter, windowFrom, windowTo, null), user, cancellationToken);
            _counted = counted;
        }
        (_from, _to) = filter.Span is { } span ? (Utc(span), Utc(ChronicleViews.EndOf(span, _density.Unit))) : (windowFrom, windowTo);
        await ReadAsync(filter, search, null, cancellationToken);
        _asked = (filter, search);
        await loaded(new ChronicleState(_density, filter, !string.IsNullOrWhiteSpace(search), readAt));
    }

    private async Task ReadAsync(ChronicleFilter filter, string? search, DateTime? before, CancellationToken cancellationToken)
    {
        var result = await chronicle.GetEventsAsync(ChronicleViews.Query(filter, _from, _to, search, before), user, cancellationToken);
        foreach (var e in result.Events.OrderByDescending(e => e.Timestamp))
        {
            var key = $"{e.Timestamp.Ticks}:{e.EntityType}:{e.EntityId}:{e.Category}";
            // the same moment may hold several
            for (var i = 2; !_keys.Add(key); i++)
            {
                key = $"{e.Timestamp.Ticks}:{e.EntityType}:{e.EntityId}:{e.Category}:{i}";
            }
            _rows.Add(new ChronicleRow(key, e));
        }
        _cursor = result.NextCursorUtc;
        _more = result.HasMore && result.NextCursorUtc is not null;
    }

    public Task<IReadOnlyList<ChronicleRow>> GetExportAsync(ChronicleFilter filter, ListRequest request, ViewerScope scope)
        => Task.FromResult<IReadOnlyList<ChronicleRow>>([.. _rows]);

    public string IdOf(ChronicleRow row) => row.Key;

    public Task<IReadOnlyDictionary<string, ChronicleRow>> GetExtrasAsync(IReadOnlyList<string> ids, ViewerScope scope, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyDictionary<string, ChronicleRow>>(new Dictionary<string, ChronicleRow>());

    public Task<IReadOnlyDictionary<string, int>> GetPresetCountsAsync(ViewerScope scope)
        => Task.FromResult<IReadOnlyDictionary<string, int>>(new Dictionary<string, int>());

    public RowView ToView(ChronicleRow row, ChronicleRow? extras, bool partner)
        => ChronicleViews.View(row, _density, lastSeenUtc?.ToLocalTime(), DateTime.Now, realNames, AnalysisPages.Evidence);

    private static DateTime Utc(DateTime local) => DateTime.SpecifyKind(local, DateTimeKind.Local).ToUniversalTime();
}
