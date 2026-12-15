using MudBlazor;
using NOOSE_Website.Services.Lists;

namespace NOOSE_Website.Components.Common.Shared;

/// <summary>Loading state and overlap handling shared by the server-paged list pages.</summary>
public sealed class ServerGridLoader<TRow>(Func<Task> redraw)
{
    private int _generation;

    public bool Loading { get; private set; } = true;

    public bool LoadedOnce { get; private set; }

    public IReadOnlyList<ListSort> Sorts { get; private set; } = [];

    /// <summary>Load one page; only the newest of overlapping loads ends the loading state.</summary>
    public Task<GridData<TRow>> LoadAsync(Func<CancellationToken, Task<ListPage<TRow>>> fetch,
        IReadOnlyList<ListSort>? sorts = null, CancellationToken cancellationToken = default)
        => LoadAsync((ct, _) => fetch(ct), sorts, cancellationToken);

    /// <summary>Load one page; the fetch may ask whether it is still the newest load.</summary>
    public async Task<GridData<TRow>> LoadAsync(Func<CancellationToken, Func<bool>, Task<ListPage<TRow>>> fetch,
        IReadOnlyList<ListSort>? sorts = null, CancellationToken cancellationToken = default)
    {
        var generation = ++_generation;
        try
        {
            Loading = true;
            if (sorts is not null)
            {
                Sorts = sorts;
            }
            await RedrawAsync();
            var page = await fetch(cancellationToken, () => generation == _generation && !cancellationToken.IsCancellationRequested);
            return new GridData<TRow> { Items = page.Items, TotalItems = page.Total };
        }
        finally
        {
            if (generation == _generation)
            {
                Loading = false;
                LoadedOnce = true;
                await RedrawAsync();
            }
        }
    }

    /// <summary>Back to the first page, or reload when already there.</summary>
    public async Task ReloadAsync(MudDataGrid<TRow>? grid)
    {
        if (grid is null)
        {
            return;
        }
        if (grid.CurrentPage != 0)
        {
            grid.NavigateTo(Page.First);
            return;
        }
        await grid.ReloadServerData();
    }

    // no event callback
    private async Task RedrawAsync()
    {
        try
        {
            await redraw();
        }
        catch (ObjectDisposedException)
        {
            /* ignore */
        }
    }
}
