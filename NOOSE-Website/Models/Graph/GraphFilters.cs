using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Graph;

/// <summary>The choices of the net; the keys are stored in saved views.</summary>
public static class GraphFilters
{
    public const string AllThreads = "alle";

    /// <summary>Names beside the net at once.</summary>
    public const int PageSize = 7;

    public static readonly IReadOnlyList<int> Depths = [1, 2, 3];

    public static readonly IReadOnlyList<(string Key, string Label)> Threads =
        [(AllThreads, "Alle"), ("Standard", "Gewöhnliche"), ("Konflikt", "Konflikte"), ("Buendnis", "Bündnisse")];

    /// <summary>Kinds the search field offers; which records of them is up to the search.</summary>
    public static IReadOnlySet<string> Pickable => GraphService.PartnerNodeTypes;

    public static LinkKind? Thread(string key) => key switch
    {
        "Standard" => LinkKind.Default,
        "Konflikt" => LinkKind.Conflict,
        "Buendnis" => LinkKind.Alliance,
        _ => null,
    };

    /// <summary>Kinds a viewer can meet at all.</summary>
    public static IReadOnlyList<GraphKind> KindsFor(bool partner)
        => partner ? GraphWords.Kinds.Where(k => GraphService.PartnerNodeTypes.Contains(k.Type)).ToList() : GraphWords.Kinds;

    /// <summary>The record's own id behind "Type:Id".</summary>
    public static string RecordId(GraphNode node) => node.Id[(node.Type.Length + 1)..];
}
