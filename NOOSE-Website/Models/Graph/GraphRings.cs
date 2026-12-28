namespace NOOSE_Website.Models.Graph;

/// <summary>An island, or the records that stand between the same islands.</summary>
internal sealed class GraphBlock(int centre)
{
    /// <summary>The record in the middle; -1 between islands.</summary>
    public int Centre { get; } = centre;

    public List<int> Members { get; } = [];

    /// <summary>The islands it stands between; empty for an island.</summary>
    public int[] Homes { get; init; } = [];

    /// <summary>From the middle to the shore, or to the outer edge between islands.</summary>
    public double Radius { get; set; }

    /// <summary>From the middle to the middle of the outermost record.</summary>
    public double Core { get; set; }
}

/// <summary>Lays the records of a block in rings around its middle, nobody on anybody.</summary>
internal sealed class GraphRings(IReadOnlyList<GraphNode> all, GraphTies ties)
{
    private const double Turn = 2.399963229728653;

    // air between rings, between neighbours
    private const double Air = 20;
    private const double Side = 18;

    private const double FirstRing = 74;
    private const int Steps = 4;

    /// <summary>Places seen from the middle of the block.</summary>
    public double[] X { get; } = new double[all.Count];

    public double[] Y { get; } = new double[all.Count];

    private double Size(int i) => GraphLayout.Radius(all[i].Degree);

    /// <param name="facing">Angle a record would like to look to.</param>
    public void Lay(GraphBlock block, Func<int, double?> facing)
    {
        var island = block.Centre >= 0;
        var steps = StepsFrom(block);
        var own = block.Members.Append(block.Centre).ToHashSet();
        // quiet ones inside, those with friends elsewhere outside
        var order = block.Members
            .OrderBy(i => steps.GetValueOrDefault(i, 1))
            .ThenBy(i => ties[i].Count(t => !own.Contains(t.Other)))
            .ThenBy(i => i)
            .ToList();
        var (reach, far, next) = (0.0, 0.0, 0);
        if (island)
        {
            (X[block.Centre], Y[block.Centre]) = (0, 0);
            reach = Size(block.Centre) + 10;
        }
        else
        {
            (X[order[0]], Y[order[0]]) = (0, 0);
            (reach, next) = (Size(order[0]), 1);
        }
        while (next < order.Count)
        {
            var step = steps.GetValueOrDefault(order[next], 1);
            var part = order.Skip(next).TakeWhile(i => steps.GetValueOrDefault(i, 1) == step).ToList();
            next += part.Count;
            var big = part.Max(Size);
            var first = Math.Max(reach + Air + big, island && far == 0 ? FirstRing : 0);
            far = Fill(part, first, 2 * big + Air, i => facing(i) ?? Beside(i, steps));
            reach = far + big;
        }
        block.Core = far;
        block.Radius = reach + (island ? GraphLayout.Shore : 0);
    }

    // as many rings as needed, all equally full
    private double Fill(List<int> part, double first, double step, Func<int, double?> facing)
    {
        double Wide(int i) => 2 * Math.Asin(Math.Min(1, (Size(i) + Side / 2) / first)) * first;
        var need = part.Sum(Wide);
        var (rings, room) = (0, 0.0);
        while (room < need * 1.04)
        {
            room += Math.Tau * (first + rings * step);
            rings++;
        }
        var (from, laid, had, far) = (0, 0.0, 0.0, first);
        for (var r = 0; r < rings; r++)
        {
            var at = first + r * step;
            had += Math.Tau * at;
            var ring = new List<int>();
            while (from < part.Count && (r == rings - 1 || laid + Wide(part[from]) / 2 <= need * had / room))
            {
                laid += Wide(part[from]);
                ring.Add(part[from++]);
            }
            if (ring.Count > 0)
            {
                Circle(ring, at, facing);
                far = at;
            }
        }
        return far;
    }

    private void Circle(List<int> ring, double at, Func<int, double?> facing)
    {
        double Half(int i) => Math.Asin(Math.Min(1, (Size(i) + Side / 2) / at));
        var spare = Math.Max(0, Math.Tau - ring.Sum(i => 2 * Half(i))) / ring.Count;
        var items = ring.Select((i, p) => (Record: i, Wish: facing(i), Any: p * Turn % Math.Tau))
            .Select(p => (p.Record, Angle: p.Wish is { } wish ? (wish % Math.Tau + Math.Tau) % Math.Tau : p.Any, Weight: p.Wish is null ? 0.01 : 1))
            .OrderBy(p => p.Angle).ThenBy(p => p.Record)
            .ToList();
        var places = new double[items.Count];
        var (turn, across, down) = (0.0, 0.0, 0.0);
        for (var p = 0; p < items.Count; p++)
        {
            var half = Half(items[p].Record) + spare / 2;
            places[p] = turn + half;
            turn = places[p] + half;
            across += Math.Cos(items[p].Angle - places[p]) * items[p].Weight;
            down += Math.Sin(items[p].Angle - places[p]) * items[p].Weight;
        }
        // turned until most are content
        var by = Math.Atan2(down, across);
        for (var p = 0; p < items.Count; p++)
        {
            X[items[p].Record] = Math.Cos(places[p] + by) * at;
            Y[items[p].Record] = Math.Sin(places[p] + by) * at;
        }
    }

    // behind those it hangs on
    private double? Beside(int i, Dictionary<int, int> steps)
    {
        if (steps.GetValueOrDefault(i, 1) < 2)
        {
            return null;
        }
        var (across, down) = (0.0, 0.0);
        foreach (var tie in ties[i].Where(t => steps.TryGetValue(t.Other, out var other) && other < steps[i]))
        {
            across += X[tie.Other];
            down += Y[tie.Other];
        }
        return across * across + down * down > 0.01 ? Math.Atan2(down, across) : null;
    }

    private Dictionary<int, int> StepsFrom(GraphBlock block)
    {
        var steps = new Dictionary<int, int>();
        if (block.Centre < 0)
        {
            return steps;
        }
        var left = block.Members.ToHashSet();
        var front = new List<int> { block.Centre };
        for (var step = 1; front.Count > 0 && left.Count > 0; step++)
        {
            var next = new List<int>();
            foreach (var tie in front.SelectMany(f => ties[f]).Where(t => left.Remove(t.Other)))
            {
                steps[tie.Other] = Math.Min(step, Steps);
                next.Add(tie.Other);
            }
            front = next;
        }
        foreach (var i in left)
        {
            steps[i] = Steps;
        }
        return steps;
    }
}
