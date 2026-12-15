using Microsoft.EntityFrameworkCore;

namespace NOOSE_Website.Services.Lists;

/// <summary>One sort column by its allowlist key.</summary>
public sealed record ListSort(string Key, bool Descending);

/// <summary>One page request of a server-side list.</summary>
public sealed record ListRequest(int Page, int PageSize, IReadOnlyList<ListSort> Sorts, string? Search)
{
    public const int MaxPageSize = 200;

    public int Skip => Math.Max(0, Page) * Clamp(PageSize);

    /// <summary>Limit a page size to 1..200.</summary>
    public static int Clamp(int pageSize) => Math.Clamp(pageSize, 1, MaxPageSize);
}

/// <summary>One page of rows plus the total of the filtered query.</summary>
public sealed record ListPage<T>(IReadOnlyList<T> Items, int Total);

public static class ListPaging
{
    /// <summary>Count and slice the same ordered query.</summary>
    public static async Task<ListPage<T>> ToPageAsync<T>(this IQueryable<T> ordered, ListRequest request,
        CancellationToken ct)
    {
        var total = await ordered.CountAsync(ct);
        var items = await ordered.Skip(request.Skip).Take(ListRequest.Clamp(request.PageSize)).ToListAsync(ct);
        return new ListPage<T>(items, total);
    }
}
