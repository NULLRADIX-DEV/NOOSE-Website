namespace NOOSE_Website.Models.Graph;

/// <summary>Place of a record in the net, in pixels at full size with the middle at 0.</summary>
public readonly record struct GraphSpot(double X, double Y);

/// <summary>Arranges a net: threads pull, records push, nobody lies on anybody. The same net always looks the same.</summary>
public static class GraphLayout
{
    private const double Length = 120;
    private const double Turn = 2.399963229728653;

    // steps of a path
    private const double PathStep = 230;
    private const double PathSway = 46;

    private delegate void Meeting(int a, int b, double dx, double dy, double far);

    /// <summary>Radius of a record; the script draws the same.</summary>
    public static double Radius(int ties) => 8 + Math.Min(26, ties * 3.2);

    /// <summary>Records of a path side by side.</summary>
    public static IReadOnlyDictionary<string, GraphSpot> Path(IReadOnlyList<GraphNode> nodes)
        => nodes.Select((n, i) => (n.Id, Spot: new GraphSpot((i - (nodes.Count - 1) / 2.0) * PathStep, i % 2 == 0 ? -PathSway : PathSway)))
            .ToDictionary(p => p.Id, p => p.Spot, StringComparer.Ordinal);

    /// <param name="groups">Records of one community gather.</param>
    public static IReadOnlyDictionary<string, GraphSpot> Arrange(IReadOnlyList<GraphNode> nodes, IReadOnlyList<GraphEdge> edges, bool groups = false)
    {
        // the order of the input does not matter
        var all = nodes.OrderByDescending(n => n.Degree).ThenBy(n => n.Id, StringComparer.Ordinal).ToList();
        var count = all.Count;
        var place = all.Select((n, i) => (n.Id, i)).ToDictionary(p => p.Id, p => p.i, StringComparer.Ordinal);
        var near = Neighbours(count, edges, place);
        var links = near.SelectMany((set, a) => set.Where(b => a < b).Select(b => (A: a, B: b))).ToList();
        var hold = all.FindIndex(n => n.IsFocus);
        var (x, y) = Start(near, hold);
        Settle(all, links, x, y, hold, groups);
        Separate(all, x, y, hold);
        return all.Select((n, i) => (n.Id, Spot: new GraphSpot(Math.Round(x[i]), Math.Round(y[i]))))
            .ToDictionary(p => p.Id, p => p.Spot, StringComparer.Ordinal);
    }

    private static SortedSet<int>[] Neighbours(int count, IReadOnlyList<GraphEdge> edges, Dictionary<string, int> place)
    {
        var near = Enumerable.Range(0, count).Select(_ => new SortedSet<int>()).ToArray();
        foreach (var edge in edges)
        {
            if (place.TryGetValue(edge.Source, out var a) && place.TryGetValue(edge.Target, out var b) && a != b)
            {
                near[a].Add(b);
                near[b].Add(a);
            }
        }
        return near;
    }

    // a tree per piece, the pieces on a spiral
    private static (double[] X, double[] Y) Start(SortedSet<int>[] near, int hold)
    {
        var count = near.Length;
        var (x, y, seen) = (new double[count], new double[count], new bool[count]);
        var used = 0;
        foreach (var root in (hold >= 0 ? [hold] : Array.Empty<int>()).Concat(Enumerable.Range(0, count)))
        {
            if (seen[root])
            {
                continue;
            }
            var away = used == 0 ? 0 : Length * Math.Sqrt(used) * 0.8;
            var (cx, cy) = (Math.Cos(used * Turn) * away, Math.Sin(used * Turn) * away);
            var queue = new List<(int Node, int Step)> { (root, 0) };
            seen[root] = true;
            for (var q = 0; q < queue.Count; q++)
            {
                var (node, step) = queue[q];
                var far = Length * step * (1 + 0.02 * (q % 7));
                (x[node], y[node]) = (cx + Math.Cos(q * Turn) * far, cy + Math.Sin(q * Turn) * far);
                foreach (var next in near[node].Where(n => !seen[n]))
                {
                    seen[next] = true;
                    queue.Add((next, step + 1));
                }
            }
            used += queue.Count;
        }
        return (x, y);
    }

    private static void Settle(List<GraphNode> all, List<(int A, int B)> links, double[] x, double[] y, int hold, bool groups)
    {
        var count = all.Count;
        var rounds = count <= 60 ? 420 : count <= 300 ? 260 : 120;
        var reach = (count <= 60 ? 3.6 : 2.8) * Length;
        var pull = count <= 60 ? 0.5 : count <= 300 ? 0.3 : 0.16;
        var mass = all.Select(n => 1 + 0.09 * Math.Min(14, n.Degree)).ToArray();
        var (fx, fy) = (new double[count], new double[count]);
        for (var round = 0; round < rounds; round++)
        {
            var heat = Length * 0.5 * (1 - (double)round / rounds) + 1;
            Array.Clear(fx);
            Array.Clear(fy);
            Pairs(x, y, reach, (a, b, dx, dy, far) =>
            {
                var force = Length * Length * mass[a] * mass[b] * 0.9 / (far * far);
                fx[a] += dx * force;
                fy[a] += dy * force;
                fx[b] -= dx * force;
                fy[b] -= dy * force;
            });
            foreach (var (a, b) in links)
            {
                var (dx, dy) = (x[b] - x[a], y[b] - y[a]);
                var force = Math.Sqrt(dx * dx + dy * dy) / Length * (!groups || all[a].CommunityId == all[b].CommunityId ? 1 : 0.18);
                fx[a] += dx * force;
                fy[a] += dy * force;
                fx[b] -= dx * force;
                fy[b] -= dy * force;
            }
            if (groups)
            {
                Gather(all, x, y, fx, fy);
            }
            for (var i = 0; i < count; i++)
            {
                if (i == hold)
                {
                    continue;
                }
                // wider than high
                fx[i] -= x[i] * pull;
                fy[i] -= y[i] * pull * 1.45;
                var far = Math.Sqrt(fx[i] * fx[i] + fy[i] * fy[i]);
                if (far == 0)
                {
                    continue;
                }
                var step = Math.Min(far, heat) / far;
                x[i] += fx[i] * step;
                y[i] += fy[i] * step;
            }
        }
    }

    // towards the middle of the group
    private static void Gather(List<GraphNode> all, double[] x, double[] y, double[] fx, double[] fy)
    {
        var middles = new Dictionary<int, (double X, double Y, int Count)>();
        for (var i = 0; i < all.Count; i++)
        {
            var sum = middles.GetValueOrDefault(all[i].CommunityId);
            middles[all[i].CommunityId] = (sum.X + x[i], sum.Y + y[i], sum.Count + 1);
        }
        for (var i = 0; i < all.Count; i++)
        {
            var sum = middles[all[i].CommunityId];
            if (sum.Count < 3)
            {
                continue;
            }
            fx[i] += (sum.X / sum.Count - x[i]) * 0.6;
            fy[i] += (sum.Y / sum.Count - y[i]) * 0.6;
        }
    }

    private static void Separate(List<GraphNode> all, double[] x, double[] y, int hold)
    {
        for (var round = 0; round < 40; round++)
        {
            var busy = false;
            Pairs(x, y, 100, (a, b, dx, dy, far) =>
            {
                var room = Radius(all[a].Degree) + Radius(all[b].Degree) + 22;
                if (far >= room)
                {
                    return;
                }
                busy = true;
                var by = (room - far) / far / 2;
                if (a != hold)
                {
                    x[a] += dx * by;
                    y[a] += dy * by;
                }
                if (b != hold)
                {
                    x[b] -= dx * by;
                    y[b] -= dy * by;
                }
            });
            if (!busy)
            {
                break;
            }
        }
    }

    // neighbours in a grid, so a large net stays quick
    private static void Pairs(double[] x, double[] y, double reach, Meeting meet)
    {
        var cells = new Dictionary<(int, int), List<int>>();
        (int Column, int Row) Cell(int i) => ((int)Math.Floor(x[i] / reach), (int)Math.Floor(y[i] / reach));
        var at = new (int Column, int Row)[x.Length];
        for (var i = 0; i < x.Length; i++)
        {
            at[i] = Cell(i);
            if (!cells.TryGetValue(at[i], out var cell))
            {
                cells[at[i]] = cell = [];
            }
            cell.Add(i);
        }
        for (var i = 0; i < x.Length; i++)
        {
            for (var column = -1; column <= 1; column++)
            {
                for (var row = -1; row <= 1; row++)
                {
                    if (!cells.TryGetValue((at[i].Column + column, at[i].Row + row), out var cell))
                    {
                        continue;
                    }
                    foreach (var other in cell)
                    {
                        if (other <= i)
                        {
                            continue;
                        }
                        var (dx, dy) = (x[i] - x[other], y[i] - y[other]);
                        var far = Math.Sqrt(dx * dx + dy * dy);
                        if (far < 0.5)
                        {
                            // two on one spot
                            (dx, dy) = (0.5 + other % 5 * 0.1, 0.3 + i % 3 * 0.1);
                            far = Math.Sqrt(dx * dx + dy * dy);
                        }
                        if (far <= reach)
                        {
                            meet(i, other, dx, dy, far);
                        }
                    }
                }
            }
        }
    }
}
