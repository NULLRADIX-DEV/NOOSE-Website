using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.WantedDesk;

/// <summary>One wanted person; only what the person list returned to the viewer.</summary>
public sealed record WantedRow(string Id, string CaseNumber, string Name, IReadOnlyList<string> Aliases,
    Classification Classification, LifeStatus Life, int? Score, int? Confidence, DocumentClassification Secrecy,
    bool IsWanted, string? Reason);

/// <summary>Filter of the wanted board; null shows everyone.</summary>
public sealed record WantedFilter(string? Step = null);

/// <summary>Filters, orders and rows of the wanted board.</summary>
public static class WantedBoardRules
{
    public const string Fugitive = "flucht";
    public const string Manual = "manuell";

    public const string DefaultOrder = "dringend";

    public static IReadOnlyList<FilterPreset<WantedFilter>> Presets { get; } =
    [
        new("alle", "Alle", new()),
        .. ClassificationDisplay.All.Where(c => c != Classification.Unknown)
            .Select(c => new FilterPreset<WantedFilter>(c.ToString(), c == Classification.SecuredStateThreatening ? "Gesichert" : ClassificationDisplay.Name(c), new(c.ToString()))),
        new(Fugitive, "Nur Flüchtige", new(Fugitive)),
        new(Manual, "Von Hand", new(Manual)),
    ];

    public static IReadOnlyList<ListPreset> Orders { get; } =
    [
        new(DefaultOrder, "Dringendste zuerst"),
        new("gefahr", "Nach Gefahr"),
        new("name", "Nach Name"),
    ];

    /// <summary>Who stands on the board among the people the viewer was given.</summary>
    public static IReadOnlyList<WantedRow> Board(IEnumerable<Person> people, HazardLevel threshold, DateTime nowUtc)
        => people.Where(p => WantedBoard.IsOnBoard(p, threshold))
            .Select(p => new WantedRow(p.Id, p.CaseNumber, p.Name, p.Aliases.Select(a => a.AliasName).ToList(),
                p.Classification, LifeStatusLogic.Effective(p.LifeStatus, p.DeadUntil, nowUtc), p.ThreatScore, p.ThreatConfidence,
                p.SecrecyLevel, p.IsWanted, p.WantedReason))
            .ToList();

    public static bool Matches(WantedRow row, WantedFilter filter, string? search)
    {
        var step = filter.Step switch
        {
            null => true,
            Fugitive => row.Life == LifeStatus.Fugitive,
            Manual => row.IsWanted,
            var key => row.Classification.ToString() == key,
        };
        if (!step || string.IsNullOrWhiteSpace(search))
        {
            return step;
        }
        var term = search.Trim();
        return row.Aliases.Append(row.Name).Append(row.CaseNumber)
            .Any(v => v.Contains(term, StringComparison.OrdinalIgnoreCase));
    }

    public static IReadOnlyList<WantedRow> Ordered(IEnumerable<WantedRow> rows, string order)
        => (order switch
        {
            "gefahr" => rows.OrderByDescending(r => r.Score ?? -1).ThenBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase),
            "name" => rows.OrderBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase),
            _ => rows.OrderByDescending(r => r.IsWanted).ThenByDescending(r => r.Classification)
                .ThenByDescending(r => r.Score ?? -1).ThenBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase),
        }).ToList();

    /// <summary>How many stand on the board and where the line runs.</summary>
    public static string Sentence(IReadOnlyList<WantedRow> rows, HazardLevel threshold)
    {
        var manual = rows.Count(r => r.IsWanted);
        var words = rows.Count switch
        {
            0 => "Niemand steht auf der Fahndung.",
            1 => "Eine Person steht auf der Fahndung.",
            _ => $"{rows.Count} Personen stehen auf der Fahndung.",
        };
        if (manual > 0)
        {
            words += manual == 1 ? " Eine ist von Hand ausgeschrieben." : $" {manual} sind von Hand ausgeschrieben.";
        }
        return $"{words} Ab Gefahrenstufe {HazardLevelLogic.Name(threshold)} erscheint jeder von selbst.";
    }

    /// <summary>The row of a wanted person; <paramref name="extras"/> holds what the viewer may see beyond it.</summary>
    /// <param name="reason">The reason as this viewer reads it.</param>
    public static RowView View(WantedRow row, PersonRowExtras? extras, string? reason, bool grouped)
    {
        var (status, urgent) = Status(row);
        var preview = new PreviewView(reason ?? extras?.Summary, extras?.Urgent,
        [
            ("Einstufung", ClassificationDisplay.Name(row.Classification)),
            ("Bedrohung", row.Score is { } score
                ? $"{score} von 100" + (row.Confidence is { } sure ? $", {sure} % sicher" : "")
                : string.Empty),
            ("Aktenzeichen", row.CaseNumber),
        ]);
        var aliases = string.Join(", ", row.Aliases);
        return new RowView(row.Id, $"/personen/{row.Id}", row.Name, aliases.Length > 0 ? aliases : null,
            reason ?? extras?.Seen ?? string.Empty, LevelView.FromScore(row.Score), status, urgent,
            grouped ? row.IsWanted ? "Ausgeschrieben" : "Über der Gefahrenschwelle" : null,
            Scenes.Scenes.Portrait(extras?.Look), preview);
    }

    private static (string Status, bool Urgent) Status(WantedRow row)
    {
        if (row.Life == LifeStatus.Fugitive)
        {
            return ("Flüchtig", true);
        }
        if (row.IsWanted)
        {
            return ("Zur Fahndung", true);
        }
        if (row.Life != LifeStatus.Alive)
        {
            return (LifeStatusDisplay.Name(row.Life), false);
        }
        return row.Secrecy != DocumentClassification.None
            ? (DocumentClassificationDisplay.ChipLabel(row.Secrecy), false)
            : (ClassificationDisplay.Name(row.Classification), false);
    }
}
