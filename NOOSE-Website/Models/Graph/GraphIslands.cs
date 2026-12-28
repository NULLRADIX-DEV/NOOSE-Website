using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.Groups;
using NOOSE_Website.Data.Entities.Parties;
using NOOSE_Website.Data.Entities.Taskforces;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Models.Graph;

/// <summary>Another record a record is tied to, how often, and whether as a member.</summary>
internal readonly record struct GraphTie(int Other, int Count, bool Member);

/// <summary>Who is tied to whom, by place in the ordered list.</summary>
internal sealed class GraphTies
{
    private readonly IReadOnlyList<GraphTie>[] _near;

    private GraphTies(IReadOnlyList<GraphTie>[] near) => _near = near;

    public IReadOnlyList<GraphTie> this[int i] => _near[i];

    public static GraphTies Of(IReadOnlyList<GraphNode> all, IReadOnlyList<GraphEdge> edges)
    {
        var place = all.Select((n, i) => (n.Id, i)).ToDictionary(p => p.Id, p => p.i, StringComparer.Ordinal);
        var near = all.Select(_ => new SortedDictionary<int, GraphTie>()).ToArray();
        foreach (var edge in edges)
        {
            if (place.TryGetValue(edge.Source, out var a) && place.TryGetValue(edge.Target, out var b) && a != b)
            {
                Add(a, b);
                Add(b, a);
            }

            void Add(int from, int to)
            {
                var tie = near[from].GetValueOrDefault(to);
                near[from][to] = new GraphTie(to, tie.Count + 1, tie.Member || (edge.Automatic && edge.Kind == LinkKind.Default));
            }
        }
        return new GraphTies(near.Select(n => (IReadOnlyList<GraphTie>)n.Values.ToList()).ToArray());
    }
}

/// <summary>Decides which records are the middle of an island and to which islands every other one belongs.</summary>
internal static class GraphIslands
{
    // followers that make an island
    private const int Followers = 6;
    private const int OrganisationFollowers = 3;

    // smaller pieces join their friends
    private const int OwnPiece = 5;

    // records in more islands stand in the middle anyway
    private const int MostHomes = 4;

    private static readonly HashSet<string> Organisations = new(StringComparer.Ordinal)
    {
        nameof(Faction), nameof(PersonGroup), nameof(Party), nameof(Taskforce),
    };

    public static (List<int> Centres, int[][] Belongs) Communities(IReadOnlyList<GraphNode> all)
    {
        var centres = new List<int>();
        var known = new Dictionary<int, int>();
        var belongs = new int[all.Count][];
        for (var i = 0; i < all.Count; i++)
        {
            if (!known.TryGetValue(all[i].CommunityId, out var island))
            {
                known[all[i].CommunityId] = island = centres.Count;
                centres.Add(i);
            }
            belongs[i] = [island];
        }
        return (centres, belongs);
    }

    public static (List<int> Centres, int[][] Belongs) Factions(IReadOnlyList<GraphNode> all, GraphTies ties)
    {
        var centres = new List<int>();
        var island = Enumerable.Repeat(-1, all.Count).ToArray();
        void Found(int i)
        {
            island[i] = centres.Count;
            centres.Add(i);
        }

        for (var i = 0; i < all.Count; i++)
        {
            if (all[i].Type == nameof(Faction))
            {
                Found(i);
            }
        }
        Gather(all, ties, island, Found);

        int[]?[] belongs = Enumerable.Repeat<int[]?>(null, all.Count).ToArray();
        for (var i = 0; i < all.Count; i++)
        {
            // a member belongs to every faction of his
            int[] own = island[i] >= 0 ? [island[i]]
                : [.. ties[i].Where(t => t.Member && island[t.Other] >= 0).Select(t => island[t.Other]).Order()];
            belongs[i] = own.Length > 0 ? own : null;
        }
        Vote(Enumerable.Range(0, all.Count).Where(i => belongs[i] is null && ties[i].Any(t => island[t.Other] >= 0)).ToList(), ties, island, belongs);
        foreach (var piece in Pieces(ties, belongs))
        {
            if (piece.Count < OwnPiece && piece.Any(i => ties[i].Any(t => belongs[t.Other] is not null)))
            {
                var left = piece;
                while (left.Count > 0 && Vote(left, ties, island, belongs))
                {
                    left = left.Where(i => belongs[i] is null).ToList();
                }
                continue;
            }
            // nobody of theirs knows a faction
            var at = piece.FindIndex(i => all[i].IsFocus);
            if (at < 0)
            {
                at = piece.FindIndex(i => Organisations.Contains(all[i].Type));
            }
            var middle = piece[Math.Max(0, at)];
            Found(middle);
            foreach (var i in piece)
            {
                belongs[i] = [island[middle]];
            }
        }
        return (centres, belongs.Select(b => b!).ToArray());
    }

    // records with followers who know no faction
    private static void Gather(IReadOnlyList<GraphNode> all, GraphTies ties, int[] island, Action<int> found)
    {
        var count = all.Count;
        var free = Enumerable.Range(0, count).Select(i => island[i] < 0 && !ties[i].Any(t => island[t.Other] >= 0)).ToArray();
        var member = Enumerable.Range(0, count).Select(i => ties[i].Any(t => t.Member && island[t.Other] >= 0)).ToArray();
        while (true)
        {
            var (best, most) = (-1, 0);
            for (var i = 0; i < count; i++)
            {
                if (island[i] >= 0 || member[i])
                {
                    continue;
                }
                var followers = ties[i].Count(t => free[t.Other]);
                if (followers >= (Organisations.Contains(all[i].Type) ? OrganisationFollowers : Followers) && followers > most)
                {
                    (best, most) = (i, followers);
                }
            }
            if (best < 0)
            {
                return;
            }
            found(best);
            free[best] = false;
            foreach (var tie in ties[best])
            {
                free[tie.Other] = false;
            }
        }
    }

    // to the island with most ties, or between those about even
    private static bool Vote(IReadOnlyList<int> records, GraphTies ties, int[] island, int[]?[] belongs)
    {
        var said = new List<(int Record, int[] Homes)>();
        foreach (var i in records)
        {
            var votes = new SortedDictionary<int, int>();
            foreach (var tie in ties[i])
            {
                if (belongs[tie.Other] is not { } homes)
                {
                    continue;
                }
                foreach (var home in homes)
                {
                    votes[home] = votes.GetValueOrDefault(home) + (island[tie.Other] >= 0 ? 3 : 1) * tie.Count * 60 / homes.Length;
                }
            }
            if (votes.Count > 0)
            {
                var top = votes.Values.Max();
                said.Add((i, votes.Where(v => v.Value >= top * 0.75).Select(v => v.Key).Take(MostHomes).ToArray()));
            }
        }
        foreach (var (record, homes) in said)
        {
            belongs[record] = homes;
        }
        return said.Count > 0;
    }

    private static List<List<int>> Pieces(GraphTies ties, int[]?[] belongs)
    {
        var seen = belongs.Select(b => b is not null).ToArray();
        var pieces = new List<List<int>>();
        for (var i = 0; i < seen.Length; i++)
        {
            if (seen[i])
            {
                continue;
            }
            seen[i] = true;
            var piece = new List<int> { i };
            for (var q = 0; q < piece.Count; q++)
            {
                foreach (var tie in ties[piece[q]].Where(t => !seen[t.Other]))
                {
                    seen[tie.Other] = true;
                    piece.Add(tie.Other);
                }
            }
            pieces.Add([.. piece.Order()]);
        }
        return pieces;
    }
}
