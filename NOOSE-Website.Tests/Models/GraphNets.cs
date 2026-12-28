using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Graph;

namespace NOOSE_Website.Tests.Models;

/// <summary>Made up nets of any size: a few large factions, many small ones, people in two of them, files and loose circles.</summary>
internal static class GraphNets
{
    public static (List<GraphNode> Nodes, List<GraphEdge> Edges) Made(int count, long seed)
    {
        int Any(int below)
        {
            seed = seed * 48271 % 2147483647;
            return (int)(seed % below);
        }

        var nodes = new List<(string Type, string Name)>();
        var ties = new List<(int A, int B, LinkKind Kind, bool Member)>();
        int Add(string type, string name)
        {
            nodes.Add((type, $"{name} {nodes.Count}"));
            return nodes.Count - 1;
        }
        void Tie(int a, int b, LinkKind kind = LinkKind.Default, bool member = false) => ties.Add((a, b, kind, member));

        var factions = Math.Max(4, count / 38);
        var members = new List<List<int>>();
        for (var f = 0; f < factions; f++)
        {
            members.Add([]);
            Add("Faction", "Fraktion");
        }
        int Pick()
        {
            var a = Any(1000) / 1000.0;
            return Math.Min(factions - 1, (int)(a * a * factions));
        }

        while (nodes.Count < count)
        {
            var what = Any(100);
            if (what < 74)
            {
                var person = Add("Person", "Person");
                var homes = new List<int> { Pick() };
                if (Any(100) < 12)
                {
                    homes.Add(Any(factions));
                }
                if (Any(100) < 3)
                {
                    homes.Add(Any(factions));
                }
                foreach (var home in homes.Distinct())
                {
                    Tie(person, home, member: true);
                    members[home].Add(person);
                }
                if (Any(100) < 14 && Any(person) is var friend && nodes[friend].Type == "Person")
                {
                    Tie(person, friend, (LinkKind)Any(3));
                }
            }
            else if (what < 86)
            {
                var file = Add(Any(2) == 1 ? "Operation" : "Case", "Vorgang");
                var faction = Pick();
                var from = members[faction];
                for (var k = Any(5) + 1; k > 0 && from.Count > 0; k--)
                {
                    Tie(file, from[Any(from.Count)]);
                }
                if (Any(3) == 0 || from.Count == 0)
                {
                    Tie(file, faction);
                }
                if (Any(4) == 0 && members[Any(factions)] is { Count: > 0 } others)
                {
                    Tie(file, others[Any(others.Count)]);
                }
            }
            else if (what < 90)
            {
                Tie(Add("DrugRoute", "Route"), Pick(), member: true);
            }
            else if (what < 92)
            {
                var paper = Add(Any(2) == 1 ? "Law" : "PersonDoc", "Papier");
                Tie(paper, Any(paper));
            }
            else
            {
                // knows no faction
                var size = Any(10) == 0 ? 7 + Any(12) : 2 + Any(3);
                var host = Add(Any(3) == 0 ? "PersonGroup" : Any(2) == 1 ? "Case" : "Person", "Kreis");
                for (var k = 1; k < size; k++)
                {
                    Tie(Add("Person", "Person"), host, member: true);
                }
                if (Any(6) == 0)
                {
                    Tie(host, Any(host));
                }
            }
        }
        for (var f = 0; f < factions; f++)
        {
            if (Any(2) == 1 && Any(factions) is var other && other != f)
            {
                Tie(f, other, (LinkKind)(1 + Any(2)));
            }
        }

        string Id(int i) => $"{nodes[i].Type}:{i:0000}";
        var edges = ties.Where(t => t.A != t.B).Select(t => new GraphEdge(Id(t.A), Id(t.B), null, t.Kind, t.Member)).ToList();
        var degrees = edges.SelectMany(e => new[] { e.Source, e.Target }).CountBy(id => id).ToDictionary();
        return (nodes.Select((n, i) => new GraphNode(Id(i), n.Type, n.Name, null, null, 0, false, null, degrees.GetValueOrDefault(Id(i))))
            .Where(n => n.Degree > 0).ToList(), edges);
    }
}
