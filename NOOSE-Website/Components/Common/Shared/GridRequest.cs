using MudBlazor;
using NOOSE_Website.Services.Lists;

namespace NOOSE_Website.Components.Common.Shared;

public static class GridRequest
{
    /// <summary>Map a grid state to a list request; sort names go through keyOf when given.</summary>
    public static ListRequest From<T>(GridState<T> state, string? search,
        IReadOnlyDictionary<string, string>? keyOf = null)
    {
        var sorts = state.SortDefinitions
            .OrderBy(s => s.Index)
            .Select(s => new ListSort(keyOf is not null && keyOf.TryGetValue(s.SortBy, out var key) ? key : s.SortBy, s.Descending))
            .ToList();
        return new ListRequest(state.Page, ListRequest.Clamp(state.PageSize), sorts, search);
    }
}
