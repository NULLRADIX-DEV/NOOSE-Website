using System.Text.Json;
using System.Text.Json.Serialization;
using NOOSE_Website.Models.Dashboard;
using NOOSE_Website.Models.Statistics;

namespace NOOSE_Website.Models.Scenes;

/// <summary>Records sharing every trait the stage can order by.</summary>
/// <param name="Restricted">Null for a viewer without leadership rights.</param>
public sealed record DashboardCell(string Kind, string Classification, string Hazard, string Age, string? Restricted, int Count)
{
    /// <summary>The value this record has in an order.</summary>
    public string? Trait(string order) => order switch
    {
        "art" => Kind,
        "einstufung" => Classification,
        "gefahr" => Hazard,
        "alter" => Age,
        "zu" => Restricted,
        _ => null,
    };
}

/// <summary>One group of an order of the inventory.</summary>
public sealed record DashboardGroup(string Id, string Name, string Text, string? Href = null);

/// <summary>One way to sort the inventory; key and groups match the script.</summary>
public sealed record DashboardOrder(string Key, string Name, IReadOnlyList<DashboardGroup> Groups);

/// <summary>One large figure of the first chapter.</summary>
/// <param name="Index">The group of the picture by kind it belongs to; 6 and 7 have none.</param>
/// <param name="Chapter">Chapter the figure leads to instead of a page.</param>
public sealed record DashboardFigure(int Index, string Name, int Count, string Href, string? Chapter, string Order, string Group);

/// <summary>The history of one score as the picture draws it.</summary>
public sealed record DashboardTrace(
    [property: JsonPropertyName("verlauf")] IReadOnlyList<int> Values,
    [property: JsonPropertyName("stand")] int Score);

/// <summary>A rated person or faction with its score history; null while unknown.</summary>
public sealed record DashboardHazard(string Name, string Href, int Score, IReadOnlyList<int>? History);

/// <summary>Figures and statistics scenes of the dashboard.</summary>
public static class DashboardScenes
{
    public const string DefaultOrder = "art";

    private const int DotLimit = 6000;
    private const int BallLimit = 40;
    private const int BeadLimit = 90;
    private const int TracePoints = 8;
    private const int HazardCount = 5;

    private static readonly JsonSerializerOptions Json = new() { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    /// <summary>The counted records under the traits of the stage, in a fixed order.</summary>
    public static IReadOnlyList<DashboardCell> Cells(IReadOnlyList<InventoryCell> inventory, bool leadership)
        => inventory
            .GroupBy(c => new DashboardCell(
                KindOf(c),
                c.Classification is { } level ? $"{(int)level}" : "ohne",
                c.Hazard is { } hazard ? $"{(int)hazard}" : "ohne",
                $"{(int)c.Recency}",
                leadership && c.Restricted is { } restricted ? restricted ? "1" : "0" : null,
                0))
            .Select(g => g.Key with { Count = g.Sum(c => c.Count) })
            .Where(c => c.Count > 0)
            .OrderBy(c => c.Kind, StringComparer.Ordinal)
            .ThenBy(c => c.Classification, StringComparer.Ordinal)
            .ThenBy(c => c.Hazard, StringComparer.Ordinal)
            .ThenBy(c => c.Age, StringComparer.Ordinal)
            .ThenBy(c => c.Restricted, StringComparer.Ordinal)
            .ToList();

    public static int Total(IReadOnlyList<DashboardCell> cells) => cells.Sum(c => c.Count);

    public static int Count(IReadOnlyList<DashboardCell> cells, string order, string group)
        => cells.Where(c => c.Trait(order) == group).Sum(c => c.Count);

    /// <summary>Records one particle stands for.</summary>
    public static int PerDot(int total) => Math.Max(1, (total + DotLimit - 1) / DotLimit);

    /// <summary>The cube the script expands into particles.</summary>
    public static string Cube(IReadOnlyList<DashboardCell> cells)
    {
        var per = PerDot(Total(cells));
        return JsonSerializer.Serialize(cells.Select(c => new Dots(c.Kind, c.Classification, c.Hazard, c.Age, c.Restricted,
            // never zero dots
            Math.Max(1, (int)Math.Round((double)c.Count / per, MidpointRounding.AwayFromZero)),
            per > 1 ? c.Count : null)), Json);
    }

    /// <summary>The figures of the first chapter.</summary>
    public static IReadOnlyList<DashboardFigure> Figures(IReadOnlyList<DashboardCell> cells, bool leadership)
    {
        var figures = new List<DashboardFigure>
        {
            Figure(0, "Personen", "/personen", null, "art", "personen"),
            Figure(1, "Organisationen", "/fraktionen", null, "art", "organisationen"),
            Figure(2, "Operationen", "/operationen", null, "art", "operationen"),
            Figure(3, "Offene Vorgänge", "/vorgaenge", null, "art", "offen"),
            Figure(6, "Veraltete Akten", "/dashboard#kapitel-pflege", "pflege", "alter", "2"),
        };
        if (leadership)
        {
            figures.Add(Figure(7, "Eingestufte Akten", "/dashboard#kapitel-bestand", "bestand", "zu", "1"));
        }
        return figures;

        DashboardFigure Figure(int index, string name, string href, string? chapter, string order, string group)
            => new(index, name, Count(cells, order, group), href, chapter, order, group);
    }

    /// <summary>The orders this viewer may choose, with the words of each group.</summary>
    public static IReadOnlyList<DashboardOrder> Orders(IReadOnlyList<InventoryCell> inventory, bool leadership)
    {
        var taskforces = inventory.Where(c => c.Type == DashboardRecordType.Taskforce).Sum(c => c.Count);
        var routes = inventory.Where(c => c.Type == DashboardRecordType.DrugRoute).Sum(c => c.Count);
        var orders = new List<DashboardOrder>
        {
            new("art", "Art",
            [
                new("personen", "Personen", "Alle Personen-Akten, die du sehen darfst.", "/personen"),
                new("organisationen", "Organisationen", "Fraktionen, Personengruppen und Parteien.", "/fraktionen"),
                new("operationen", "Operationen", "Erfasste Einsätze.", "/operationen"),
                new("offen", "Offene Vorgänge", "Sammelakten, an denen noch gearbeitet wird.", "/vorgaenge"),
                new("fertig", "Erledigte Vorgänge", "Abgeschlossene Sammelakten.", "/vorgaenge"),
                new("sonstige", "Taskforces und Routen", Others(taskforces, routes), "/taskforces"),
            ]),
            new("einstufung", "Einstufung",
            [
                new("0", "Unbekannt", "Noch nicht eingestuft."),
                new("1", "Prüffall", "Erste Anhaltspunkte werden geprüft."),
                new("2", "Verdachtsfall", "Der Verdacht ist belegt."),
                new("3", "Gesichert", "Gesichert staatsgefährdend."),
                new("ohne", "Ohne Einstufung", "Taskforces werden nicht eingestuft."),
            ]),
            new("gefahr", "Gefährdung",
            [
                new("4", "Kritisch", "Wert ab 75."),
                new("3", "Hoch", "Wert von 50 bis 74."),
                new("2", "Mittel", "Wert von 25 bis 49."),
                new("1", "Niedrig", "Wert von 1 bis 24."),
                new("0", "Keine", "Personen und Fraktionen ohne Gefährdung."),
                new("ohne", "Nicht bewertet", "Diese Aktenarten bekommen keinen Wert."),
            ]),
            new("alter", "Aktualität",
            [
                new("0", "Aktuell", "Vor Kurzem gepflegt."),
                new("1", "Wird älter", "Sollte bald jemand ansehen."),
                new("2", "Veraltet", "Zu lange nicht gepflegt."),
            ]),
        };
        if (leadership)
        {
            orders.Add(new("zu", "Freigabe",
            [
                new("1", "Eingestuft", "Eingeschränkt lesbar. Diese Zahl sieht nur die Führung."),
                new("0", "Offen im Dienst", "Ohne Beschränkung."),
            ]));
        }
        return orders;
    }

    /// <summary>The inventory in one order; <paramref name="lit"/> names the records that glow.</summary>
    public static Scene Stock(string order, (string Order, string Group)? lit = null)
        => Statistic("bestand", ("ordnung", order), ("hell", lit is { } l ? new[] { l.Order, l.Group } : null));

    /// <summary>The block that crumbles; <paramref name="current"/> is an age band or -1.</summary>
    public static Scene Upkeep(int current = -1) => Statistic("pflege", ("current", current));

    /// <summary>The five highest rated of a list already sorted by hazard.</summary>
    public static IReadOnlyList<DashboardHazard> Rated(IReadOnlyList<DashboardFactionHazard>? rows,
        IReadOnlyDictionary<string, IReadOnlyList<int>>? trends)
        => (rows ?? [])
            .Where(r => r.Score is not null)
            .Take(HazardCount)
            .Select(r => new DashboardHazard(r.Name, r.Href, r.Score!.Value,
                trends is null ? null : trends.GetValueOrDefault(r.Id) ?? [r.Score!.Value]))
            .ToList();

    /// <summary>The last eight scores, the oldest repeated when there are fewer.</summary>
    public static DashboardTrace Trace(IReadOnlyList<int>? history, int score)
    {
        var values = history is { Count: > 0 } ? history.TakeLast(TracePoints).ToList() : [score];
        while (values.Count < TracePoints)
        {
            values.Insert(0, values[0]);
        }
        // picture range
        return new DashboardTrace(values.Select(v => Math.Clamp(v, 15, 95)).ToList(), score);
    }

    /// <summary>One trace per score, <paramref name="current"/> drawn bright.</summary>
    public static Scene History(IReadOnlyList<DashboardTrace> traces, int current = -1)
        => Statistic("verlauf", ("reihen", traces), ("current", current < traces.Count ? current : -1));

    /// <summary>Changes one bead stands for.</summary>
    public static int PerBead(IReadOnlyList<ChartDay> days)
        => Math.Max(1, (days.Select(d => d.Count).DefaultIfEmpty(0).Max() + BeadLimit - 1) / BeadLimit);

    /// <summary>One column per day, the last one chosen.</summary>
    public static Scene Beads(IReadOnlyList<ChartDay> days)
    {
        var per = PerBead(days);
        return Statistic("puls",
            ("werte", days.Select(d => (d.Count + per - 1) / per).ToList()),
            ("echt", days.Select(d => d.Count).ToList()),
            ("tag", days.Count - 1),
            ("daten", days.Select(d => d.Day.ToString("d. MMM", Nr.DashboardWording.Culture)).ToList()));
    }

    /// <summary>Requests one ball stands for, so that forty balls are enough.</summary>
    public static int PerBall(IReadOnlyList<DistributionSegment> kinds)
    {
        var per = Math.Max(1, (kinds.Sum(k => k.Count) + BallLimit - 1) / BallLimit);
        // rounding adds balls
        while (kinds.Sum(k => (k.Count + per - 1) / per) > BallLimit)
        {
            per++;
        }
        return per;
    }

    /// <summary>One ball per request, <paramref name="current"/> is a kind or -1.</summary>
    public static Scene Balls(IReadOnlyList<DistributionSegment> kinds, int current = -1)
    {
        var per = PerBall(kinds);
        return Statistic("glas",
            ("antraege", kinds.Select(k => new object[] { k.Designation, (k.Count + per - 1) / per }).ToList()),
            ("echt", kinds.Select(k => k.Count).ToList()),
            ("current", current));
    }

    /// <summary>A ring split by outcome.</summary>
    public static Scene Outcomes(IReadOnlyList<DistributionSegment> outcomes, int current = -1)
        => Statistic("ring",
            ("massnahmen", outcomes.Select(o => new object[] { o.Designation, o.Count }).ToList()),
            ("current", current));

    private static Scene Statistic(string picture, params (string Key, object? Value)[] entries)
    {
        var data = new Dictionary<string, object?>(StringComparer.Ordinal) { ["bild"] = picture };
        foreach (var (key, value) in entries)
        {
            if (value is not null)
            {
                data[key] = value;
            }
        }
        return new Scene("statistik", data);
    }

    private static string KindOf(InventoryCell cell) => cell.Type switch
    {
        DashboardRecordType.Person => "personen",
        DashboardRecordType.Faction or DashboardRecordType.PersonGroup or DashboardRecordType.Party => "organisationen",
        DashboardRecordType.Operation => "operationen",
        DashboardRecordType.Case => cell.Done ? "fertig" : "offen",
        _ => "sonstige",
    };

    private static string Others(int taskforces, int routes)
    {
        var first = taskforces switch { 0 => "Keine Taskforce", 1 => "Eine Taskforce", _ => $"{taskforces} Taskforces" };
        var second = routes switch { 0 => "keine Route", 1 => "eine Route", _ => $"{routes} Routen" };
        return $"{first} und {second}.";
    }

    // script's cell
    private sealed record Dots(
        [property: JsonPropertyName("art")] string Kind,
        [property: JsonPropertyName("einstufung")] string Classification,
        [property: JsonPropertyName("gefahr")] string Hazard,
        [property: JsonPropertyName("alter")] string Age,
        [property: JsonPropertyName("zu")] string? Restricted,
        [property: JsonPropertyName("zahl")] int Particles,
        [property: JsonPropertyName("echt")] int? Records);
}
