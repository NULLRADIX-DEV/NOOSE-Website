namespace NOOSE_Website.Models.Nr;

/// <summary>One open case of a queue, as the link to it names it.</summary>
public sealed record QueueItem(string Id, string Name, string Href);

/// <summary>Walks a queue from one open case to the next.</summary>
public static class QueueOrder
{
    private const int NameLimit = 40;

    /// <summary>The case after the current one; from the last, or from one no longer listed, the first.</summary>
    public static QueueItem? After(IReadOnlyList<QueueItem> open, string currentId)
    {
        var at = open.ToList().FindIndex(i => i.Id == currentId);
        var next = open.Skip(at + 1).Concat(open.Take(Math.Max(at, 0))).FirstOrDefault();
        return next is null ? null : next with { Name = PageText.Cut(next.Name, NameLimit) };
    }
}
