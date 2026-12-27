namespace NOOSE_Website.Models.Nr;

/// <summary>How the one list asks for its rows and names their number.</summary>
public static class RowPaging
{
    /// <summary>Rows per load.</summary>
    public const int PageSize = 50;

    /// <summary>Rows asked for again at most when coming back.</summary>
    public const int RestoreLimit = 300;

    // largest page a service hands out
    private const int LargestRequest = 200;

    /// <summary>Rows to load for a remembered count: whole steps between one page and the limit.</summary>
    public static int Target(int remembered)
        => (Math.Clamp(remembered, PageSize, RestoreLimit) + PageSize - 1) / PageSize * PageSize;

    /// <summary>Page and size of the requests that fill a target.</summary>
    public static IReadOnlyList<(int Page, int Size)> Requests(int target)
    {
        if (target <= LargestRequest)
        {
            return [(0, target)];
        }

        var rest = target - LargestRequest;
        return [(0, LargestRequest), (LargestRequest / rest, rest)];
    }

    /// <summary>The announced total.</summary>
    public static string Hits(int total) => total == 1 ? "Ein Treffer" : $"{total} Treffer";
}
