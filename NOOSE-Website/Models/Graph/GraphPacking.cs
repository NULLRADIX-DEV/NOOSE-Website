namespace NOOSE_Website.Models.Graph;

/// <summary>Places the islands: friends side by side, a belt of water around each, loose ones along the outside.</summary>
/// <remarks>The room between two is checked at the end and the whole picture grows if any is too close, so the belt always holds.</remarks>
internal sealed class GraphPacking
{
    // around records between islands
    private const double Gap = 36;

    // places are rounded later
    private const double Slack = 4;

    // loose ones above this lie inland
    private const int LargeLoose = 24;

    private const int Rounds = 160;
    private const int Friends = 6;
    private const int Bearings = 48;
    private const int OuterBearings = 120;

    private readonly IReadOnlyList<GraphBlock> _blocks;
    private readonly int _islands;
    private readonly SortedDictionary<int, int>[] _pull;
    private readonly double[] _room;
    private readonly double[] _x;
    private readonly double[] _y;
    private readonly List<int> _main = [];
    private readonly List<int> _loose = [];

    /// <param name="blocks">The islands first, then what stands between them.</param>
    public GraphPacking(IReadOnlyList<GraphBlock> blocks, int islands, GraphTies ties, int[] home)
    {
        (_blocks, _islands) = (blocks, islands);
        (_x, _y) = (new double[blocks.Count], new double[blocks.Count]);
        _pull = blocks.Select(_ => new SortedDictionary<int, int>()).ToArray();
        for (var i = 0; i < home.Length; i++)
        {
            foreach (var tie in ties[i].Where(t => t.Other > i && home[t.Other] != home[i]))
            {
                Bind(home[i], home[tie.Other], tie.Count);
            }
        }
        var wide = new Dictionary<(int, int), double>();
        for (var k = islands; k < blocks.Count; k++)
        {
            var homes = blocks[k].Homes;
            foreach (var a in homes)
            {
                foreach (var b in homes.Where(b => b > a))
                {
                    Bind(a, b, 2 * blocks[k].Members.Count);
                }
            }
            if (homes is [var one, var other])
            {
                wide[(one, other)] = 2 * blocks[k].Radius + 2 * Gap;
            }
        }
        _room = new double[blocks.Count * blocks.Count];
        for (var a = 0; a < blocks.Count; a++)
        {
            for (var b = 0; b < blocks.Count; b++)
            {
                _room[a * blocks.Count + b] = Asked(a, b, wide);
            }
        }
        for (var k = 0; k < blocks.Count; k++)
        {
            (k >= islands || _pull[k].Count > 0 || blocks[k].Members.Count > LargeLoose ? _main : _loose).Add(k);
        }
        _loose = [.. _loose.OrderByDescending(k => blocks[k].Radius).ThenBy(k => k)];
        if (_main.Count == 0 && _loose.Count > 0)
        {
            _main.Add(_loose[0]);
            _loose.RemoveAt(0);
        }
    }

    public (double[] X, double[] Y) Place()
    {
        Start();
        Settle();
        Part();
        Outside();
        return (_x, _y);
    }

    private void Bind(int a, int b, int count)
    {
        _pull[a][b] = _pull[a].GetValueOrDefault(b) + count;
        _pull[b][a] = _pull[b].GetValueOrDefault(a) + count;
    }

    private double Asked(int a, int b, Dictionary<(int, int), double> wide)
    {
        var (p, q) = (_blocks[a], _blocks[b]);
        if (a >= _islands || b >= _islands)
        {
            return p.Radius + q.Radius + Gap;
        }
        var water = Math.Max(GraphLayout.Belt, wide.GetValueOrDefault((Math.Min(a, b), Math.Max(a, b))));
        // nobody nearer to a strange middle
        return Math.Max(p.Radius + q.Radius + water, 2 * Math.Max(p.Core, q.Core) + 24);
    }

    private double Room(int a, int b) => _room[a * _blocks.Count + b];

    // a little wider than high
    private static double Length(double x, double y) => Math.Sqrt(x * x + y * y * 1.4);

    // the largest first, then always who has most friends there
    private void Start()
    {
        var left = _main.Where(k => k < _islands).ToHashSet();
        var stands = new bool[_blocks.Count];
        var standing = new List<int>();
        while (left.Count > 0)
        {
            var (best, most) = (-1, -1.0);
            foreach (var k in left.OrderByDescending(k => _blocks[k].Radius).ThenBy(k => k))
            {
                var score = _pull[k].Where(p => stands[p.Key]).Sum(p => p.Value) * 1000.0 + _blocks[k].Radius;
                if (score > most)
                {
                    (best, most) = (k, score);
                }
            }
            left.Remove(best);
            if (standing.Count > 0)
            {
                var friends = standing.Where(_pull[best].ContainsKey).OrderByDescending(o => _pull[best][o]).ThenBy(o => o).Take(Friends).ToList();
                (_x[best], _y[best]) = Beside(best, friends, standing) ?? Beside(best, standing, standing) ?? (0, 0);
            }
            standing.Add(best);
            stands[best] = true;
        }
        foreach (var k in _main.Where(k => k >= _islands))
        {
            (_x[k], _y[k]) = Middle(k);
        }
    }

    // the free place with the shortest threads
    private (double X, double Y)? Beside(int k, List<int> neighbours, List<int> standing)
    {
        (double X, double Y)? found = null;
        var least = double.PositiveInfinity;
        foreach (var neighbour in neighbours)
        {
            var away = Room(k, neighbour) + Slack + 1;
            for (var bearing = 0; bearing < Bearings; bearing++)
            {
                var angle = bearing * Math.Tau / Bearings;
                var (x, y) = (_x[neighbour] + Math.Cos(angle) * away, _y[neighbour] + Math.Sin(angle) * away);
                var cost = 0.35 * Length(x, y);
                foreach (var other in standing)
                {
                    var far = Far(x - _x[other], y - _y[other]);
                    if (far < Room(k, other) || cost >= least)
                    {
                        cost = double.PositiveInfinity;
                        break;
                    }
                    if (_pull[k].TryGetValue(other, out var ties))
                    {
                        cost += Math.Sqrt(ties) * (far - Room(k, other));
                    }
                }
                if (cost < least)
                {
                    (least, found) = (cost, (x, y));
                }
            }
        }
        return found;
    }

    private static double Far(double dx, double dy) => Math.Sqrt(dx * dx + dy * dy);

    // halfway between the shores
    private (double X, double Y) Middle(int k)
    {
        var homes = _blocks[k].Homes;
        var (x, y) = (homes.Average(h => _x[h]), homes.Average(h => _y[h]));
        var (across, down) = (0.0, 0.0);
        foreach (var home in homes)
        {
            var (dx, dy) = (x - _x[home], y - _y[home]);
            var by = Math.Min(1, _blocks[home].Radius / Math.Max(1, Far(dx, dy)));
            across += _x[home] + dx * by;
            down += _y[home] + dy * by;
        }
        return (across / homes.Length, down / homes.Length);
    }

    private void Settle()
    {
        for (var round = 0; round < Rounds; round++)
        {
            var heat = 1 - (double)round / Rounds;
            foreach (var k in _main)
            {
                if (k >= _islands)
                {
                    var (x, y) = Middle(k);
                    _x[k] += (x - _x[k]) * 0.35;
                    _y[k] += (y - _y[k]) * 0.35;
                    continue;
                }
                var (across, down, sum) = (0.0, 0.0, 0.0);
                foreach (var (other, ties) in _pull[k])
                {
                    if (other >= _islands)
                    {
                        continue;
                    }
                    var (dx, dy) = (_x[other] - _x[k], _y[other] - _y[k]);
                    var far = Math.Max(1, Far(dx, dy));
                    var weight = Math.Sqrt(ties);
                    var over = Math.Max(0, far - Room(k, other)) / far * weight;
                    across += dx * over;
                    down += dy * over;
                    sum += weight;
                }
                if (sum > 0)
                {
                    _x[k] += across / sum * 0.12 * heat;
                    _y[k] += down / sum * 0.12 * heat;
                }
                _x[k] -= _x[k] * 0.02 * heat;
                _y[k] -= _y[k] * 0.028 * heat;
            }
            Push(3);
        }
    }

    // the smaller one gives way
    private void Push(int times)
    {
        for (var time = 0; time < times; time++)
        {
            var busy = false;
            for (var p = 0; p < _main.Count; p++)
            {
                for (var q = p + 1; q < _main.Count; q++)
                {
                    var (a, b) = (_main[p], _main[q]);
                    var (dx, dy) = (_x[a] - _x[b], _y[a] - _y[b]);
                    var least = Room(a, b) + Slack;
                    if (Math.Abs(dx) >= least || Math.Abs(dy) >= least)
                    {
                        continue;
                    }
                    var far = Far(dx, dy);
                    if (far >= least)
                    {
                        continue;
                    }
                    if (far < 0.5)
                    {
                        // two on one spot
                        (dx, dy) = (0.5 + b % 5 * 0.1, 0.3 + a % 3 * 0.1);
                        far = Far(dx, dy);
                    }
                    busy = true;
                    var (heavy, light) = (_blocks[a].Radius * _blocks[a].Radius, _blocks[b].Radius * _blocks[b].Radius);
                    var by = (least - far) / far / (heavy + light);
                    _x[a] += dx * by * light;
                    _y[a] += dy * by * light;
                    _x[b] -= dx * by * heavy;
                    _y[b] -= dy * by * heavy;
                }
            }
            if (!busy)
            {
                return;
            }
        }
    }

    // what is still too close grows apart as a whole
    private void Part()
    {
        Push(400);
        var grow = 1.0;
        for (var p = 0; p < _main.Count; p++)
        {
            for (var q = p + 1; q < _main.Count; q++)
            {
                var (a, b) = (_main[p], _main[q]);
                grow = Math.Max(grow, (Room(a, b) + Slack) / Math.Max(0.001, Far(_x[a] - _x[b], _y[a] - _y[b])));
            }
        }
        var (left, right) = (_main.Min(k => _x[k] * grow - _blocks[k].Radius), _main.Max(k => _x[k] * grow + _blocks[k].Radius));
        var (top, bottom) = (_main.Min(k => _y[k] * grow - _blocks[k].Radius), _main.Max(k => _y[k] * grow + _blocks[k].Radius));
        foreach (var k in _main)
        {
            _x[k] = _x[k] * grow - (left + right) / 2;
            _y[k] = _y[k] * grow - (top + bottom) / 2;
        }
    }

    // the nearest free place, looked for from outside
    private void Outside()
    {
        var standing = _main.ToList();
        foreach (var k in _loose)
        {
            var (least, x, y) = (double.PositiveInfinity, 0.0, 0.0);
            for (var bearing = 0; bearing < OuterBearings; bearing++)
            {
                var (sin, cos) = Math.SinCos(bearing * Math.Tau / OuterBearings);
                var away = 0.0;
                foreach (var other in standing)
                {
                    var (along, aside) = (_x[other] * cos + _y[other] * sin, _x[other] * sin - _y[other] * cos);
                    var room = Room(k, other) + Slack;
                    if (Math.Abs(aside) < room)
                    {
                        away = Math.Max(away, along + Math.Sqrt(room * room - aside * aside));
                    }
                }
                var cost = Length(cos * away, sin * away);
                if (cost < least)
                {
                    (least, x, y) = (cost, cos * away, sin * away);
                }
            }
            (_x[k], _y[k]) = (x, y);
            standing.Add(k);
        }
    }
}
