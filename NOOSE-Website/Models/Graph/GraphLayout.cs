namespace NOOSE_Website.Models.Graph;

/// <summary>Place of a record in the net, in pixels at full size with the middle at 0.</summary>
public readonly record struct GraphSpot(double X, double Y);

/// <summary>An arranged net: the place of every record, the islands by their middle record, and who lies on which.</summary>
/// <param name="Homes">Index into <paramref name="Centres"/>; -1 stands between islands.</param>
public sealed record GraphGround(
    IReadOnlyDictionary<string, GraphSpot> Spots,
    IReadOnlyList<string> Centres,
    IReadOnlyDictionary<string, int> Homes)
{
    public static readonly GraphGround Empty = new(new Dictionary<string, GraphSpot>(), [], new Dictionary<string, int>());
}

/// <summary>Arranges a net: every faction is an island with an empty belt around it. The same net always looks the same.</summary>
public static class GraphLayout
{
    /// <summary>Least water between the shores of two islands.</summary>
    public const double Belt = 120;

    /// <summary>From the outermost record to the shore; the script draws the same.</summary>
    public const double Shore = 12;

    // steps of a path
    private const double PathStep = 230;
    private const double PathSway = 46;

    /// <summary>Radius of a record; the script draws the same.</summary>
    public static double Radius(int ties) => 8 + Math.Min(26, ties * 3.2);

    /// <summary>Records of a path side by side.</summary>
    public static IReadOnlyDictionary<string, GraphSpot> Path(IReadOnlyList<GraphNode> nodes)
        => nodes.Select((n, i) => (n.Id, Spot: new GraphSpot((i - (nodes.Count - 1) / 2.0) * PathStep, i % 2 == 0 ? -PathSway : PathSway)))
            .ToDictionary(p => p.Id, p => p.Spot, StringComparer.Ordinal);

    /// <summary>Only the places of <see cref="Settle"/>.</summary>
    public static IReadOnlyDictionary<string, GraphSpot> Arrange(IReadOnlyList<GraphNode> nodes, IReadOnlyList<GraphEdge> edges, bool groups = false)
        => Settle(nodes, edges, groups).Spots;

    /// <param name="groups">Communities are the islands instead of factions.</param>
    public static GraphGround Settle(IReadOnlyList<GraphNode> nodes, IReadOnlyList<GraphEdge> edges, bool groups = false)
    {
        if (nodes.Count == 0)
        {
            return GraphGround.Empty;
        }
        // the order of the input does not matter
        var all = nodes.OrderByDescending(n => n.Degree).ThenBy(n => n.Id, StringComparer.Ordinal).ToList();
        var ties = GraphTies.Of(all, edges);
        var (centres, belongs) = groups ? GraphIslands.Communities(all) : GraphIslands.Factions(all, ties);

        // records of the same islands stand together
        var blocks = centres.Select(c => new GraphBlock(c)).ToList();
        var between = new Dictionary<string, GraphBlock>(StringComparer.Ordinal);
        var home = new int[all.Count];
        for (var i = 0; i < all.Count; i++)
        {
            GraphBlock? block;
            if (belongs[i] is [var only])
            {
                block = blocks[only];
            }
            else if (!between.TryGetValue(string.Join(',', belongs[i]), out block))
            {
                between[string.Join(',', belongs[i])] = block = new GraphBlock(-1) { Homes = belongs[i] };
                blocks.Add(block);
            }
            if (block.Centre != i)
            {
                block.Members.Add(i);
            }
            home[i] = blocks.IndexOf(block);
        }

        var rings = new GraphRings(all, ties);
        foreach (var block in blocks)
        {
            rings.Lay(block, _ => null);
        }
        var (x, y) = new GraphPacking(blocks, centres.Count, ties, home).Place();
        // now everybody faces his friends
        foreach (var block in blocks)
        {
            rings.Lay(block, i => Facing(i, ties, home, x, y));
        }

        var focus = all.FindIndex(n => n.IsFocus);
        var (left, top) = focus < 0 ? (0.0, 0.0) : (x[home[focus]] + rings.X[focus], y[home[focus]] + rings.Y[focus]);
        return new GraphGround(
            all.Select((n, i) => (n.Id, Spot: new GraphSpot(Math.Round(x[home[i]] + rings.X[i] - left), Math.Round(y[home[i]] + rings.Y[i] - top))))
                .ToDictionary(p => p.Id, p => p.Spot, StringComparer.Ordinal),
            centres.Select(c => all[c].Id).ToList(),
            all.Select((n, i) => (n.Id, Home: home[i] < centres.Count ? home[i] : -1)).ToDictionary(p => p.Id, p => p.Home, StringComparer.Ordinal));
    }

    private static double? Facing(int i, GraphTies ties, int[] home, double[] x, double[] y)
    {
        var (across, down) = (0.0, 0.0);
        foreach (var tie in ties[i].Where(t => home[t.Other] != home[i]))
        {
            var (dx, dy) = (x[home[tie.Other]] - x[home[i]], y[home[tie.Other]] - y[home[i]]);
            var far = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
            across += dx / far;
            down += dy / far;
        }
        return across * across + down * down > 0.01 ? Math.Atan2(down, across) : null;
    }
}
