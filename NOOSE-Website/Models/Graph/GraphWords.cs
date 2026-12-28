using NOOSE_Website.Data.Entities;
using NOOSE_Website.Data.Entities.Cases;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.DrugRoutes;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.Groups;
using NOOSE_Website.Data.Entities.Jobs;
using NOOSE_Website.Data.Entities.Operations;
using NOOSE_Website.Data.Entities.Parties;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Data.Entities.Taskforces;
using NOOSE_Website.Models.Analysis;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;

namespace NOOSE_Website.Models.Graph;

/// <summary>One kind of record in the net; <paramref name="Outline"/> is its shape in the script.</summary>
public sealed record GraphKind(string Type, string One, string Many, string Outline);

/// <summary>What the net says in words.</summary>
public static class GraphWords
{
    public const string People = "kreis";
    public const string Organisations = "eck";
    public const string Files = "quadrat";
    public const string Routes = "dreieck";
    public const string Papers = "blatt";

    /// <summary>Every kind the net can show, in the order of the side list.</summary>
    public static readonly IReadOnlyList<GraphKind> Kinds =
    [
        new(nameof(Person), "Person", "Personen", People),
        new(nameof(Faction), "Fraktion", "Fraktionen", Organisations),
        new(nameof(PersonGroup), "Personengruppe", "Personengruppen", Organisations),
        new(nameof(Party), "Partei", "Parteien", Organisations),
        new(nameof(DrugRoute), "Route", "Routen", Routes),
        new(nameof(Operation), "Operation", "Operationen", Files),
        new(nameof(Case), "Vorgang", "Vorgänge", Files),
        new(nameof(Taskforce), "Taskforce", "Taskforces", Organisations),
        new(nameof(Job), "Aufgabe", "Aufgaben", Files),
        new(nameof(Agent), "Agent", "Agenten", People),
        new(nameof(Law), "Gesetz", "Gesetze", Papers),
        new(nameof(PersonDoc), "Dok", "Doks", Papers),
        new(nameof(Observation), "Observation", "Observationen", Papers),
    ];

    public static GraphKind Kind(string type) => Kinds.FirstOrDefault(k => k.Type == type) ?? new GraphKind(type, type, type, People);

    /// <summary>"Person, P-0012, Schlüsselfigur".</summary>
    public static string Line(GraphNode node) => string.Join(", ", new[]
    {
        Kind(node.Type).One, node.Subtitle, node.IsClassified ? "eingestuft" : null, node.IsKeyFigure ? "Schlüsselfigur" : null,
        node.IsArchived ? "archiviert" : null,
    }.Where(w => !string.IsNullOrWhiteSpace(w)));

    /// <summary>The three facts that say most about a record.</summary>
    public static IReadOnlyList<(string Name, string Value)> Facts(GraphNode node)
        => new (string Name, string? Value)[]
        {
            ("Verbindungen", NumberWords.Digits(node.Degree)),
            ("Vermittlung", node.IsKeyFigure ? NumberWords.Share(node.Betweenness, 1) : null),
            ("Bedrohung", node.ThreatScore is { } score ? $"{HazardLevelLogic.Name(HazardLevelLogic.From(score))}, {NumberWords.Digits(score)} Punkte" : null),
            ("Einstufung", node.ClassificationLevel > 0 ? ClassificationDisplay.Name((Classification)node.ClassificationLevel) : null),
            ("Angelegt", node.CreatedAt is { } created ? MonthWords.Moment(created)[..10] : null),
        }.Where(f => f.Value is not null).Select(f => (f.Name, f.Value!)).Take(3).ToList();

    /// <summary>"Zwölf Akten im Umfeld von X, am engsten Y."</summary>
    public static string Around(GraphPicture net)
    {
        var middle = net.Nodes.FirstOrDefault(n => n.IsFocus);
        if (middle is null)
        {
            return "Dazu sind keine Verbindungen zu sehen.";
        }
        var others = net.Nodes.Count - 1;
        return others switch
        {
            0 => $"Zu {middle.Designation} sind keine Verbindungen zu sehen.",
            1 => $"Eine Akte im Umfeld von {middle.Designation}: {net.Nodes.First(n => !n.IsFocus).Designation}.",
            _ => $"{NumberWords.Start(NumberWords.Of(others))} Akten im Umfeld von {middle.Designation}, am engsten {Closest(net, middle).Designation}.",
        };
    }

    /// <summary>"58 Akten hängen zusammen, die meisten Verbindungen hat Y."</summary>
    public static string Whole(GraphPicture net)
    {
        var tied = net.Nodes.Where(n => n.Degree > 0).ToList();
        if (tied.Count == 0)
        {
            return "Dazu sind keine Verbindungen zu sehen.";
        }
        var most = $"die meisten Verbindungen hat {tied[0].Designation}";
        return net.Truncated
            ? $"Das Netz ist zu groß für ein Bild. Du siehst die {NumberWords.Of(tied.Count)} Akten mit den meisten Verbindungen, {most}."
            : $"{NumberWords.Start(NumberWords.Of(tied.Count))} Akten hängen zusammen, {most}.";
    }

    /// <summary>"Zwei Schritte liegen zwischen A und B."</summary>
    public static string Way(IReadOnlyList<GraphNode> path) => (path.Count - 1) switch
    {
        <= 0 => "Von einer Akte zu ihr selbst ist es kein Weg.",
        1 => $"{path[0].Designation} und {path[^1].Designation} sind direkt verbunden.",
        var steps => $"{NumberWords.Start(NumberWords.Of(steps))} Schritte liegen zwischen {path[0].Designation} und {path[^1].Designation}.",
    };

    /// <summary>What the asked for marks mean in this net; null without any.</summary>
    public static string? Marks(GraphPicture net, bool keyFigures, bool groups)
    {
        var said = new List<string>();
        if (keyFigures)
        {
            var count = net.Nodes.Count(n => n.IsKeyFigure);
            said.Add(count == 0
                ? "Hier ist niemand Schlüsselfigur, das Netz ist zu klein oder zu gleichmäßig."
                : $"{NumberWords.Start(NumberWords.Count(count, "eine Schlüsselfigur trägt", "Schlüsselfiguren tragen"))} Strahlen.");
        }
        if (groups)
        {
            var count = net.Nodes.GroupBy(n => n.CommunityId).Count(g => g.Count() > 2);
            said.Add(count == 0
                ? "Gruppen sind keine zu erkennen."
                : $"{NumberWords.Start(NumberWords.Count(count, "eine Gruppe ist", "Gruppen sind"))} umrandet.");
        }
        return said.Count == 0 ? null : string.Join(' ', said);
    }

    // most threads to the middle, then most friends in common
    private static GraphNode Closest(GraphPicture net, GraphNode middle)
    {
        var threads = new Dictionary<string, int>(StringComparer.Ordinal);
        var near = net.Nodes.ToDictionary(n => n.Id, _ => new HashSet<string>(StringComparer.Ordinal), StringComparer.Ordinal);
        foreach (var edge in net.Edges)
        {
            near[edge.Source].Add(edge.Target);
            near[edge.Target].Add(edge.Source);
            var other = edge.Source == middle.Id ? edge.Target : edge.Target == middle.Id ? edge.Source : null;
            if (other is not null)
            {
                threads[other] = threads.GetValueOrDefault(other) + 1;
            }
        }
        return net.Nodes.Where(n => threads.ContainsKey(n.Id))
            .OrderByDescending(n => threads[n.Id])
            .ThenByDescending(n => near[n.Id].Count(near[middle.Id].Contains))
            .First();
    }
}
