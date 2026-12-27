using NOOSE_Website.Services.Lists;

namespace NOOSE_Website.Models.Nr;

/// <summary>Rows loaded in steps; an answer that comes after a newer question is dropped.</summary>
/// <param name="key">Identity of a row, null where it has none.</param>
/// <param name="report">Takes a failed load.</param>
public sealed class RowSteps<TRow>(Func<TRow, string?> key, Action<Exception> report) : IDisposable
{
    private readonly HashSet<string> _keys = new(StringComparer.Ordinal);
    private List<TRow>? _rows;
    private CancellationTokenSource? _load;
    private IReadOnlyList<ListSort> _sorts = [];
    private string? _search;
    private int _generation;
    private int _total;
    private bool _loadingMore;

    /// <summary>Null until the first answer.</summary>
    public IReadOnlyList<TRow>? Rows => _rows;

    /// <summary>Rows taken from the server.</summary>
    public int Offset { get; private set; }

    public int Total => _total;

    public bool Filling { get; private set; }

    public bool Failed { get; private set; }

    public bool MoreFailed { get; private set; }

    public bool HasMore => _rows is not null && Offset < _total;

    /// <summary>Loads anew, as many rows as asked; true when this answer was taken.</summary>
    public async Task<bool> FillAsync(Func<ListRequest, CancellationToken, Task<ListPage<TRow>>> load, int target,
        IReadOnlyList<ListSort> sorts, string? search)
    {
        var generation = ++_generation;
        _load?.Cancel();
        var source = _load = new CancellationTokenSource();
        (_sorts, _search) = (sorts, search);
        Filling = true;
        _loadingMore = false;
        MoreFailed = false;
        Failed = false;
        try
        {
            var items = new List<TRow>();
            var total = 0;
            foreach (var (page, size) in RowPaging.Requests(target))
            {
                var result = await load(new ListRequest(page, size, sorts, search), source.Token);
                if (generation != _generation)
                {
                    return false;
                }
                items.AddRange(result.Items);
                total = result.Total;
                if (result.Items.Count < size)
                {
                    total = items.Count;
                    break;
                }
            }
            _keys.Clear();
            _rows = [];
            Append(items);
            Offset = items.Count;
            _total = total;
            return true;
        }
        catch (OperationCanceledException) when (source.IsCancellationRequested)
        {
            return false;
        }
        catch (Exception ex)
        {
            if (generation == _generation)
            {
                report(ex);
                Failed = true;
            }
            return false;
        }
        finally
        {
            if (generation == _generation)
            {
                Filling = false;
            }
        }
    }

    /// <summary>The next page of the same question.</summary>
    public async Task<bool> MoreAsync(Func<ListRequest, CancellationToken, Task<ListPage<TRow>>> load)
    {
        if (Filling || _loadingMore || !HasMore || _load is not { } source)
        {
            return false;
        }
        var generation = _generation;
        _loadingMore = true;
        MoreFailed = false;
        try
        {
            var result = await load(new ListRequest(Offset / RowPaging.PageSize, RowPaging.PageSize, _sorts, _search), source.Token);
            if (generation != _generation)
            {
                return false;
            }
            Append(result.Items);
            Offset += result.Items.Count;
            // a short page is the last one
            _total = result.Items.Count < RowPaging.PageSize ? Offset : result.Total;
            return true;
        }
        catch (OperationCanceledException) when (source.IsCancellationRequested)
        {
            return false;
        }
        catch (Exception ex)
        {
            if (generation == _generation)
            {
                report(ex);
                MoreFailed = true;
            }
            return false;
        }
        finally
        {
            if (generation == _generation)
            {
                _loadingMore = false;
            }
        }
    }

    // rows move between pages while others write
    private void Append(IReadOnlyList<TRow> items)
    {
        foreach (var item in items)
        {
            if (key(item) is not { } id || _keys.Add(id))
            {
                _rows!.Add(item);
            }
        }
    }

    public void Dispose()
    {
        _generation++;
        _load?.Cancel();
    }
}
