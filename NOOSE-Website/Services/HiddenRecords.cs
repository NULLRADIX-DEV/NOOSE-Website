namespace NOOSE_Website.Services;

/// <summary>The records and entries one viewer may not read, loaded once per call and never changed.</summary>
/// <remarks>
/// Built by <see cref="LogVisibility.HiddenAsync"/>. Entries on a person are not listed: a file can hold hundreds, and
/// the hidden person says it already.
/// </remarks>
public sealed class HiddenRecords
{
    /// <summary>One hidden row.</summary>
    public sealed class Reference
    {
        public string Type { get; init; } = string.Empty;
        public string Id { get; init; } = string.Empty;
    }

    private static readonly List<string> Nothing = [];

    private readonly Dictionary<string, List<string>> _ids;

    private HiddenRecords(bool seesAll, IEnumerable<Reference> rows, ClearanceGrantAudience grants)
    {
        SeesAll = seesAll;
        Grants = grants;
        _ids = rows.GroupBy(r => r.Type, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Select(r => r.Id).ToList(), StringComparer.Ordinal);
    }

    /// <summary>For a viewer who reads every level; nothing is filtered at all.</summary>
    public static HiddenRecords None { get; } = new(true, [], new ClearanceGrantAudience(All: true, Rap: true, MeId: null));

    /// <summary>For anyone else, even when nothing happens to be hidden.</summary>
    /// <param name="grants">Whose clearance grants the viewer may know of; the default knows none.</param>
    public static HiddenRecords Of(IEnumerable<Reference> rows, ClearanceGrantAudience grants = default) => new(false, rows, grants);

    public bool SeesAll { get; }

    /// <summary>Whose clearance grants the viewer may know of.</summary>
    internal ClearanceGrantAudience Grants { get; }

    /// <summary>The types something is hidden of.</summary>
    internal IEnumerable<string> Types => _ids.Keys;

    /// <summary>Hidden ids of one type; a list, because that is what the provider writes out as IN.</summary>
    internal List<string> Ids(string type) => _ids.GetValueOrDefault(type) ?? Nothing;
}
