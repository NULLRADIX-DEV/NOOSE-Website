using System.Text.Json;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Models.Graph;

/// <summary>A net ready to be drawn: its records with the busiest first, their threads and their places.</summary>
/// <remarks>Only what the service returned for this viewer goes in, so nothing else reaches page, picture or export.</remarks>
public sealed class GraphPicture
{
    // bits the script reads
    private const int Critical = 1;
    private const int Rimmed = 2;
    private const int Key = 4;
    private const int Focus = 8;
    private const int Old = 16;

    private readonly GraphGround _ground;
    private readonly bool _groups;

    private GraphPicture(IReadOnlyList<GraphNode> nodes, IReadOnlyList<GraphEdge> edges, GraphGround ground, bool path, bool groups, bool truncated)
    {
        (Nodes, Edges, _ground, IsPath, _groups, Truncated) = (nodes, edges, ground, path, groups, truncated);
    }

    public IReadOnlyList<GraphNode> Nodes { get; }

    public IReadOnlyList<GraphEdge> Edges { get; }

    /// <summary>A way between two records instead of a net.</summary>
    public bool IsPath { get; }

    /// <summary>The whole net was larger than a picture holds.</summary>
    public bool Truncated { get; }

    /// <summary>The net of a query; a record without a thread says nothing and is left out unless it was asked for.</summary>
    public static GraphPicture Net(GraphData data, bool groups = false)
    {
        var nodes = data.Node.Where(n => n.Degree > 0 || n.IsFocus)
            .OrderByDescending(n => n.Degree)
            .ThenBy(n => n.Designation, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(n => n.Id, StringComparer.Ordinal)
            .ToList();
        return new GraphPicture(nodes, data.Edges, GraphLayout.Settle(nodes, data.Edges, groups), false, groups, data.Truncated);
    }

    /// <summary>A found way, its records in walking order.</summary>
    public static GraphPicture Way(PathResult path)
    {
        var ties = path.Edges.SelectMany(e => new[] { e.Source, e.Target }).CountBy(id => id).ToDictionary(StringComparer.Ordinal);
        var nodes = path.Node.Select(n => n with { Degree = ties.GetValueOrDefault(n.Id) }).ToList();
        return new GraphPicture(nodes, path.Edges, GraphGround.Empty with { Spots = GraphLayout.Path(nodes) }, true, false, false);
    }

    /// <summary>The record of an id the browser sent; null when it is none of this net.</summary>
    public GraphNode? Find(string? id) => Nodes.FirstOrDefault(n => n.Id == id);

    /// <summary>First and last day a record was opened; null without a span.</summary>
    public (DateTime From, DateTime To)? Span()
    {
        var days = Nodes.Where(n => n.CreatedAt.HasValue).Select(n => n.CreatedAt!.Value).ToList();
        return days.Count > 0 && days.Max() > days.Min() ? (days.Min(), days.Max()) : null;
    }

    /// <summary>The records that existed at a time; null means now.</summary>
    public IReadOnlyList<GraphNode> At(DateTime? until)
        => until is null ? Nodes : Nodes.Where(n => n.CreatedAt is null || n.CreatedAt <= until).ToList();

    /// <summary>The same net with some records elsewhere; places of unknown records are ignored.</summary>
    public GraphPicture Placed(IReadOnlyDictionary<string, GraphSpot> spots)
        => new(Nodes, Edges,
            _ground with { Spots = _ground.Spots.ToDictionary(s => s.Key, s => spots.GetValueOrDefault(s.Key, s.Value), StringComparer.Ordinal) },
            IsPath, _groups, Truncated);

    /// <summary>The places as a saved view keeps them.</summary>
    public string Places() => JsonSerializer.Serialize(_ground.Spots.ToDictionary(s => s.Key, s => new { x = s.Value.X, y = s.Value.Y }));

    /// <summary>The places of a saved view; unreadable ones are left out.</summary>
    public static IReadOnlyDictionary<string, GraphSpot> ReadPlaces(string? json)
    {
        var spots = new Dictionary<string, GraphSpot>(StringComparer.Ordinal);
        try
        {
            using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(json) ? "{}" : json);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return spots;
            }
            foreach (var entry in document.RootElement.EnumerateObject())
            {
                if (entry.Value.ValueKind == JsonValueKind.Object
                    && entry.Value.TryGetProperty("x", out var x) && entry.Value.TryGetProperty("y", out var y)
                    && Spot(x, y) is { } spot)
                {
                    spots[entry.Name] = spot;
                }
            }
        }
        catch (JsonException) { /* ignore */ }
        return spots;
    }

    /// <summary>A place out of two numbers; null when one is none.</summary>
    public static GraphSpot? Spot(JsonElement x, JsonElement y)
        => x.ValueKind == JsonValueKind.Number && y.ValueKind == JsonValueKind.Number
            && x.TryGetDouble(out var left) && y.TryGetDouble(out var top) && double.IsFinite(left) && double.IsFinite(top)
            ? new GraphSpot(left, top)
            : null;

    /// <summary>The data-netz value.</summary>
    public string ToAttribute()
    {
        var place = Nodes.Select((n, i) => (n.Id, i)).ToDictionary(p => p.Id, p => p.i, StringComparer.Ordinal);
        return JsonSerializer.Serialize(new
        {
            k = Nodes.Select(n =>
            {
                var kind = GraphWords.Kind(n.Type);
                var spot = _ground.Spots[n.Id];
                return new object[]
                {
                    n.Id, n.Designation, kind.One, kind.Outline, n.Degree, Signs(n),
                    n.CreatedAt is { } created ? Moment(created) : 0L, spot.X, spot.Y, n.CommunityId,
                    _ground.Homes.GetValueOrDefault(n.Id, -1),
                };
            }),
            f = Edges.Where(e => e.Source != e.Target && place.ContainsKey(e.Source) && place.ContainsKey(e.Target))
                .Select(e => new object[] { place[e.Source], place[e.Target], (int)e.Kind, e.Automatic ? 1 : 0, e.Label ?? string.Empty }),
            weg = IsPath,
            gruppen = _groups,
            // record in the middle of each island
            inseln = _ground.Centres.Select(id => place[id]),
        });
    }

    /// <summary>A moment as the script counts it.</summary>
    public static long Moment(DateTime utc) => new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc)).ToUnixTimeMilliseconds();

    private static int Signs(GraphNode node)
        => (HazardLevelLogic.From(node.ThreatScore) == HazardLevel.Critical ? Critical : 0)
            | (node.ClassificationLevel >= (int)Classification.SecuredStateThreatening ? Rimmed : 0)
            | (node.IsKeyFigure ? Key : 0) | (node.IsFocus ? Focus : 0) | (node.IsArchived ? Old : 0);
}
