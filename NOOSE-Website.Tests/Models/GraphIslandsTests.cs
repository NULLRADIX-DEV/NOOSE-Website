using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Graph;

namespace NOOSE_Website.Tests.Models;

/// <summary>Every faction is an island of its own with water around it, whatever the net looks like.</summary>
public sealed class GraphIslandsTests
{
    public static TheoryData<int, long, bool> Nets => new()
    {
        { 100, 7, false }, { 100, 11, false }, { 600, 7, false }, { 600, 11, false }, { 1500, 7, false }, { 1500, 11, false },
        { 100, 7, true }, { 600, 7, true }, { 1500, 7, true },
    };

    private sealed record Island(GraphSpot Middle, double Shore);

    private static double Far(GraphSpot a, GraphSpot b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    private static (List<GraphNode> Nodes, GraphGround Ground, List<Island> Islands) Settle(int count, long seed, bool groups = false)
    {
        var (nodes, edges) = GraphNets.Made(count, seed);
        if (groups)
        {
            var known = NOOSE_Website.Services.GraphAnalytics.Communities(nodes.Select(n => n.Id).ToList(), edges.Select(e => (e.Source, e.Target)).ToList());
            nodes = nodes.Select(n => n with { CommunityId = known[n.Id] }).ToList();
        }
        var ground = GraphLayout.Settle(nodes, edges, groups);
        var islands = ground.Centres.Select((c, k) => new Island(ground.Spots[c],
            nodes.Where(n => ground.Homes[n.Id] == k).Max(n => Far(ground.Spots[n.Id], ground.Spots[c]) + GraphLayout.Radius(n.Degree)) + GraphLayout.Shore)).ToList();
        return (nodes, ground, islands);
    }

    [Theory]
    [MemberData(nameof(Nets))]
    public void No_two_islands_come_closer_than_the_belt(int count, long seed, bool groups)
    {
        var (_, _, islands) = Settle(count, seed, groups);

        Assert.True(islands.Count >= 5);
        for (var a = 0; a < islands.Count; a++)
        {
            for (var b = a + 1; b < islands.Count; b++)
            {
                var water = Far(islands[a].Middle, islands[b].Middle) - islands[a].Shore - islands[b].Shore;
                Assert.True(water >= GraphLayout.Belt, $"{water:0.0} between {a} and {b}");
            }
        }
    }

    [Theory]
    [MemberData(nameof(Nets))]
    public void Every_member_is_nearer_to_its_own_middle_than_to_any_other(int count, long seed, bool groups)
    {
        var (nodes, ground, islands) = Settle(count, seed, groups);

        foreach (var node in nodes.Where(n => ground.Homes[n.Id] >= 0))
        {
            var home = ground.Homes[node.Id];
            var own = Far(ground.Spots[node.Id], islands[home].Middle);
            Assert.All(islands.Where((_, k) => k != home), other => Assert.True(own < Far(ground.Spots[node.Id], other.Middle), node.Id));
        }
    }

    [Theory]
    [MemberData(nameof(Nets))]
    public void No_record_lies_on_another(int count, long seed, bool groups)
    {
        var (nodes, ground, _) = Settle(count, seed, groups);

        for (var a = 0; a < nodes.Count; a++)
        {
            for (var b = a + 1; b < nodes.Count; b++)
            {
                Assert.True(Far(ground.Spots[nodes[a].Id], ground.Spots[nodes[b].Id])
                    >= GraphLayout.Radius(nodes[a].Degree) + GraphLayout.Radius(nodes[b].Degree) + 8, $"{nodes[a].Id} and {nodes[b].Id}");
            }
        }
    }

    [Theory]
    [InlineData(100, 11)]
    [InlineData(600, 7)]
    [InlineData(1500, 7)]
    public void Who_belongs_to_two_factions_stands_in_the_water_between_them(int count, long seed)
    {
        var (nodes, ground, islands) = Settle(count, seed);
        var (_, edges) = GraphNets.Made(count, seed);
        var homes = edges.Where(e => e.Automatic && e.Target.StartsWith("Faction:", StringComparison.Ordinal))
            .GroupBy(e => e.Source).ToDictionary(g => g.Key, g => g.Select(e => e.Target).Distinct().ToList());
        var two = homes.Where(h => h.Value.Count == 2).ToList();
        Assert.NotEmpty(two);

        Assert.All(two, h => Assert.Equal(-1, ground.Homes[h.Key]));
        foreach (var node in nodes.Where(n => ground.Homes[n.Id] < 0))
        {
            Assert.All(islands, i => Assert.True(Far(ground.Spots[node.Id], i.Middle) - GraphLayout.Radius(node.Degree) > i.Shore, node.Id));
        }
        // seen from there, one lies on each side
        var between = two.Count(h =>
        {
            var (at, a, b) = (ground.Spots[h.Key], ground.Spots[h.Value[0]], ground.Spots[h.Value[1]]);
            return (a.X - at.X) * (b.X - at.X) + (a.Y - at.Y) * (b.Y - at.Y) < 0;
        });
        Assert.True(between >= two.Count * 0.9, $"{between} of {two.Count}");
    }

    [Fact]
    public void Every_faction_is_an_island_and_its_only_members_lie_on_it()
    {
        var (nodes, edges) = GraphNets.Made(600, 7);

        var ground = GraphLayout.Settle(nodes, edges);

        var factions = nodes.Where(n => n.Type == "Faction").Select(n => n.Id).ToList();
        Assert.Subset(ground.Centres.ToHashSet(), factions.ToHashSet());
        foreach (var member in edges.Where(e => e.Automatic && e.Target.StartsWith("Faction:", StringComparison.Ordinal)).GroupBy(e => e.Source))
        {
            if (member.Select(e => e.Target).Distinct().ToList() is [var only])
            {
                Assert.Equal(only, ground.Centres[ground.Homes[member.Key]]);
            }
        }
    }

    [Fact]
    public void A_file_lies_with_the_faction_it_is_tied_to_most_and_strangers_get_an_island_of_their_own()
    {
        GraphNode Node(string id, int degree) => new(id, id.Split(':')[0], id, null, null, 0, false, null, degree);
        GraphEdge Member(string who, string where) => new(who, where, null, LinkKind.Default, true);
        GraphEdge Link(string a, string b) => new(a, b, null, LinkKind.Default, false);
        List<GraphEdge> edges =
        [
            Member("Person:a1", "Faction:a"), Member("Person:a2", "Faction:a"), Member("Person:b1", "Faction:b"), Member("Person:b2", "Faction:b"),
            Link("Case:most", "Person:a1"), Link("Case:most", "Person:a2"), Link("Case:most", "Person:b1"),
            Link("Case:even", "Person:a1"), Link("Case:even", "Person:b1"),
            Link("Person:x", "Person:y"), Link("Person:y", "Person:z"),
        ];
        var degrees = edges.SelectMany(e => new[] { e.Source, e.Target }).CountBy(id => id).ToDictionary();

        var ground = GraphLayout.Settle(degrees.Select(d => Node(d.Key, d.Value)).ToList(), edges);

        Assert.Equal("Faction:a", ground.Centres[ground.Homes["Case:most"]]);
        Assert.Equal(-1, ground.Homes["Case:even"]);
        Assert.Equal(["Faction:a", "Faction:b", "Person:y"], ground.Centres.Order(StringComparer.Ordinal));
        Assert.Single(new[] { "x", "y", "z" }.Select(p => ground.Homes[$"Person:{p}"]).Distinct());
    }

    [Theory]
    [InlineData(600)]
    [InlineData(1500)]
    public void The_order_of_the_records_changes_nothing(int count)
    {
        var (nodes, edges) = GraphNets.Made(count, 7);

        var first = GraphLayout.Arrange(nodes, edges);
        var again = GraphLayout.Arrange(Enumerable.Reverse(nodes).ToList(), Enumerable.Reverse(edges).ToList());

        Assert.Equal(first.OrderBy(s => s.Key, StringComparer.Ordinal), again.OrderBy(s => s.Key, StringComparer.Ordinal));
    }

    [Fact]
    public void The_picture_tells_the_script_who_lies_where()
    {
        var (nodes, edges) = GraphNets.Made(100, 7);

        using var data = JsonDocument.Parse(GraphPicture.Net(new GraphData(nodes, edges, false)).ToAttribute());

        var records = data.RootElement.GetProperty("k").EnumerateArray().ToList();
        var middles = data.RootElement.GetProperty("inseln").EnumerateArray().Select(i => i.GetInt32()).ToList();
        Assert.NotEmpty(middles);
        Assert.Equal(Enumerable.Range(0, middles.Count), middles.Select(m => records[m][10].GetInt32()));
        Assert.Contains(records, r => r[10].GetInt32() == -1);
        // both keep the same shore
        var script = File.ReadAllText(Path.Combine(Path.GetDirectoryName(Here())!, "..", "..", "NOOSE-Website", "wwwroot", "nr", "netz.js"));
        Assert.Equal(GraphLayout.Shore, double.Parse(Regex.Match(script, @"const SHORE = (\d+);").Groups[1].Value));
    }

    private static string Here([CallerFilePath] string here = "") => here;
}
