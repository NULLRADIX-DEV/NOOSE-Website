using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Graph;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Models;

/// <summary>What the net shows and says: order, shapes, places and sentences.</summary>
public sealed class GraphPictureTests
{
    private static GraphNode Node(string type, string id, string name, int degree = 0, bool focus = false, int? score = null, int level = 0)
        => new($"{type}:{id}", type, name, null, $"/x/{id}", level, false, null, degree, ThreatScore: score, IsFocus: focus);

    private static GraphNode Person(string id, string name, int degree = 0, bool focus = false) => Node("Person", id, name, degree, focus);

    private static GraphEdge Edge(string a, string b, LinkKind kind = LinkKind.Default, string? label = null, bool quiet = false)
        => new($"Person:{a}", $"Person:{b}", label, kind, quiet);

    private static GraphPicture Friends() => GraphPicture.Net(new GraphData(
        [Person("a", "Anna Berg", 1), Person("d", "Dante Okafor", 3, focus: true), Person("m", "Milo Varga", 3), Person("k", "Karl Voss", 1)],
        [Edge("d", "m"), Edge("m", "d", LinkKind.Alliance), Edge("d", "a"), Edge("m", "k")], false));

    private static JsonElement Attribute(GraphPicture net)
    {
        using var document = JsonDocument.Parse(net.ToAttribute());
        return document.RootElement.Clone();
    }

    private static string Script([CallerFilePath] string here = "")
        => File.ReadAllText(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website", "wwwroot", "nr", "netz.js"));

    // ---- places ----

    private static (List<GraphNode> Nodes, List<GraphEdge> Edges) Large(int count)
    {
        var random = new Random(7);
        var edges = Enumerable.Range(1, count - 1).Select(i => Edge($"{i}", $"{random.Next(0, Math.Max(1, i / 4))}")).ToList();
        var degrees = edges.SelectMany(e => new[] { e.Source, e.Target }).CountBy(id => id).ToDictionary();
        return (Enumerable.Range(0, count).Select(i => Person($"{i}", $"Akte {i}", degrees.GetValueOrDefault($"Person:{i}"))).ToList(), edges);
    }

    [Theory]
    [InlineData(40, false)]
    [InlineData(90, true)]
    public void The_same_net_always_looks_the_same_whatever_order_it_arrives_in(int count, bool groups)
    {
        var (nodes, edges) = Large(count);

        var first = GraphLayout.Arrange(nodes, edges, groups);
        var again = GraphLayout.Arrange(Enumerable.Reverse(nodes).ToList(), edges, groups);

        Assert.Equal(first.OrderBy(s => s.Key, StringComparer.Ordinal), again.OrderBy(s => s.Key, StringComparer.Ordinal));
    }

    [Fact]
    public void Nobody_lies_on_anybody()
    {
        var (nodes, edges) = Large(70);

        var spots = GraphLayout.Arrange(nodes, edges);

        for (var i = 0; i < nodes.Count; i++)
        {
            for (var j = i + 1; j < nodes.Count; j++)
            {
                var (a, b) = (spots[nodes[i].Id], spots[nodes[j].Id]);
                Assert.True(Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2)) >= GraphLayout.Radius(nodes[i].Degree) + GraphLayout.Radius(nodes[j].Degree),
                    $"{nodes[i].Id} and {nodes[j].Id}");
            }
        }
    }

    [Fact]
    public void The_middle_stays_in_the_middle_and_every_place_is_a_number()
    {
        var (nodes, edges) = Large(60);
        nodes[5] = nodes[5] with { IsFocus = true };

        var spots = GraphLayout.Arrange(nodes, edges);

        Assert.Equal(new GraphSpot(0, 0), spots[nodes[5].Id]);
        Assert.All(spots.Values, s => Assert.True(double.IsFinite(s.X) && double.IsFinite(s.Y)));
        Assert.Empty(GraphLayout.Arrange([], []));
    }

    // ---- content ----

    [Fact]
    public void The_busiest_come_first_and_names_break_the_tie()
        => Assert.Equal(["Dante Okafor", "Milo Varga", "Anna Berg", "Karl Voss"], Friends().Nodes.Select(n => n.Designation));

    [Fact]
    public void A_record_whose_only_thread_is_not_shown_leaves_no_trace()
    {
        // the service keeps the record but drops a thread to a hidden one
        var net = GraphPicture.Net(new GraphData([Person("a", "Anna", 1), Person("b", "Berta", 1), Person("x", "Xaver")], [Edge("a", "b")], false));

        Assert.DoesNotContain("Xaver", net.ToAttribute());
        Assert.DoesNotContain("Xaver", net.Places());
        Assert.Equal("Zwei Akten hängen zusammen, die meisten Verbindungen hat Anna.", GraphWords.Whole(net));
        // the one that was asked for stays
        Assert.Single(GraphPicture.Net(new GraphData([Person("x", "Xaver", focus: true)], [], false)).Nodes);
    }

    [Fact]
    public void The_kinds_are_told_apart_by_shapes_the_script_knows()
    {
        var known = Regex.Matches(Regex.Match(Script(), @"const OUTLINES = \{(?<all>[\s\S]*?)\n\};").Groups["all"].Value, @"^    (\w+):", RegexOptions.Multiline)
            .Select(m => m.Groups[1].Value).ToList();

        Assert.Equal(5, known.Count);
        Assert.Equal(known.Order(), GraphWords.Kinds.Select(k => k.Outline).Distinct().Order());
        Assert.Equal(GraphService.NodeTypes.Order(), GraphWords.Kinds.Select(k => k.Type).Order());
        // only the tones of the design, never a colour of its own
        Assert.Equal(["#0c0c0d", "#46464b", "#84848b", "#fafafb"], Regex.Matches(Script(), "#[0-9a-fA-F]{6}").Select(m => m.Value).Distinct().Order());
    }

    [Fact]
    public void Marks_threads_and_odd_names_reach_the_picture()
    {
        var net = GraphPicture.Net(new GraphData(
            [Node("Faction", "f", "A \"<img>\" 😀", 2, score: 80, level: 3), Person("p", "P", 2, focus: true)],
            [new("Faction:f", "Person:p", "Revierkrieg", LinkKind.Conflict, false), new("Person:p", "Faction:f", null, LinkKind.Default, true),
                new("Person:p", "Person:weg", null, LinkKind.Default, false)], false));

        var data = Attribute(net);

        var faction = data.GetProperty("k")[0];
        Assert.Equal("A \"<img>\" 😀", faction[1].GetString());
        Assert.Equal(("Fraktion", "eck"), (faction[2].GetString(), faction[3].GetString()));
        // critical and doubly rimmed
        Assert.Equal(1 | 2, faction[5].GetInt32());
        Assert.Equal(8, data.GetProperty("k")[1][5].GetInt32());
        Assert.Equal("""[[0,1,1,0,"Revierkrieg"],[1,0,0,1,""]]""", data.GetProperty("f").GetRawText());
    }

    [Fact]
    public void A_way_keeps_its_steps_in_order_and_runs_from_left_to_right()
    {
        var way = GraphPicture.Way(new PathResult(true, [Person("z", "Zora"), Person("a", "Anna"), Person("k", "Karl")], [Edge("z", "a"), Edge("a", "k")]));

        Assert.True(way.IsPath);
        Assert.Equal(["Zora", "Anna", "Karl"], way.Nodes.Select(n => n.Designation));
        Assert.Equal([1, 2, 1], way.Nodes.Select(n => n.Degree));
        var across = Attribute(way).GetProperty("k").EnumerateArray().Select(n => n[7].GetDouble()).ToList();
        Assert.Equal(across.Order(), across);
        Assert.Equal("Zwei Schritte liegen zwischen Zora und Karl.", GraphWords.Way(way.Nodes));
        Assert.Equal("Zora und Anna sind direkt verbunden.", GraphWords.Way(way.Nodes.Take(2).ToList()));
    }

    [Fact]
    public void Earlier_days_show_only_what_existed()
    {
        var day = new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc);
        var net = GraphPicture.Net(new GraphData(
            [Person("a", "Alt", 1) with { CreatedAt = day }, Person("n", "Neu", 1) with { CreatedAt = day.AddDays(9) }, Person("o", "Ohne", 1)],
            [Edge("a", "n"), Edge("n", "o")], false));

        Assert.Equal((day, day.AddDays(9)), net.Span());
        Assert.Equal(["Alt", "Ohne"], net.At(day.AddDays(1)).Select(n => n.Designation));
        Assert.Equal(3, net.At(null).Count);
        Assert.Null(Friends().Span());
    }

    [Fact]
    public void Kept_places_come_back_and_strange_ones_are_left_out()
    {
        var kept = GraphPicture.ReadPlaces("""{"Person:a":{"x":10,"y":-20.5},"Person:b":{"x":"1"},"Person:weg":{"x":1,"y":2},"Person:c":{"x":1e999,"y":0}}""");

        Assert.Equal(new GraphSpot(10, -20.5), kept["Person:a"]);
        Assert.False(kept.ContainsKey("Person:b"));
        Assert.False(kept.ContainsKey("Person:c"));
        var places = GraphPicture.ReadPlaces(Friends().Placed(kept).Places());
        Assert.Equal(new GraphSpot(10, -20.5), places["Person:a"]);
        Assert.DoesNotContain("Person:weg", places.Keys);
        Assert.Empty(GraphPicture.ReadPlaces("kaputt"));
        Assert.Empty(GraphPicture.ReadPlaces("[1]"));
    }

    // ---- words ----

    [Fact]
    public void The_sentence_names_the_middle_and_who_is_closest()
    {
        Assert.Equal("Drei Akten im Umfeld von Dante Okafor, am engsten Milo Varga.", GraphWords.Around(Friends()));

        var pair = GraphPicture.Net(new GraphData([Person("a", "Anna", 1, focus: true), Person("b", "Berta", 1)], [Edge("a", "b")], false));
        Assert.Equal("Eine Akte im Umfeld von Anna: Berta.", GraphWords.Around(pair));
        // hidden and missing sound the same
        var nothing = GraphPicture.Net(new GraphData([], [], false));
        Assert.Equal("Dazu sind keine Verbindungen zu sehen.", GraphWords.Around(nothing));
        Assert.Equal("Dazu sind keine Verbindungen zu sehen.", GraphWords.Whole(nothing));
    }

    [Fact]
    public void A_net_that_was_cut_says_so()
    {
        var net = GraphPicture.Net(new GraphData([Person("a", "Anna", 1), Person("b", "Berta", 1)], [Edge("a", "b")], true));

        Assert.StartsWith("Das Netz ist zu groß für ein Bild.", GraphWords.Whole(net));
    }

    [Fact]
    public void A_record_shows_three_facts_and_its_marks_in_words()
    {
        var node = Node("Person", "p", "P", 4, score: 80, level: 2) with { Subtitle = "P-0012", IsClassified = true, IsKeyFigure = true, Betweenness = 0.83 };

        Assert.Equal("Person, P-0012, eingestuft, Schlüsselfigur", GraphWords.Line(node));
        Assert.Equal([("Verbindungen", "4"), ("Vermittlung", "83\u00a0%"), ("Bedrohung", "Kritisch, 80 Punkte")], GraphWords.Facts(node));
        Assert.Equal([("Verbindungen", "0")], GraphWords.Facts(Node("Law", "l", "§ 1")));
    }

    [Fact]
    public void Marks_are_explained_only_when_asked_for()
    {
        var net = GraphPicture.Net(new GraphData([Person("a", "Anna", 1) with { IsKeyFigure = true }, Person("b", "Berta", 1)], [Edge("a", "b")], false));

        Assert.Null(GraphWords.Marks(net, false, false));
        Assert.Equal("Eine Schlüsselfigur trägt Strahlen. Gruppen sind keine zu erkennen.", GraphWords.Marks(net, true, true));
        Assert.StartsWith("Hier ist niemand Schlüsselfigur", GraphWords.Marks(Friends(), true, false));
    }

    [Fact]
    public void A_partner_is_offered_only_the_kinds_he_can_meet()
    {
        Assert.Equal(GraphService.PartnerNodeTypes.Order(), GraphFilters.KindsFor(partner: true).Select(k => k.Type).Order());
        Assert.Equal(GraphWords.Kinds, GraphFilters.KindsFor(partner: false));
        Assert.Equal("p:1", GraphFilters.RecordId(Person("p:1", "P")));
    }
}
