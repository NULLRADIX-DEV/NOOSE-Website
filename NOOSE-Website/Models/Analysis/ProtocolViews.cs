using NOOSE_Website.Components.Common.Shared;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Analysis;

/// <summary>Filter of both logs as the address keeps it; days are local, "Bis" is a whole day.</summary>
public sealed record ProtocolFilter(string? Agent = null, string? Type = null, string? Record = null, AuditAction? Action = null, DateTime? From = null, DateTime? To = null)
{
    /// <summary>What the service is asked.</summary>
    public AuditLogFilter Query => new()
    {
        AgentId = Agent, EntityType = Type, EntityId = Record, Action = Action,
        FromUtc = From?.Date.ToUniversalTime(), ToUtc = To?.Date.AddDays(1).ToUniversalTime(),
    };
}

/// <summary>Rows and drawings of the change log and the access log.</summary>
public static class ProtocolViews
{
    /// <summary>Agents that get a tower of their own.</summary>
    public const int TowerLimit = 12;

    private const int PlaceLimit = 90;

    public static IReadOnlyList<ListPreset> Orders { get; } = [new("neu", "Das Neueste zuerst")];

    public static IReadOnlyList<FilterPreset<ProtocolFilter>> ChangePresets { get; } =
        [new("alle", "Alle", new()), .. AuditActionDisplay.All.Select(a => new FilterPreset<ProtocolFilter>($"{a}", AuditActionDisplay.Name(a), new(Action: a)))];

    public static IReadOnlyList<FilterPreset<ProtocolFilter>> AccessPresets(DateTime today) =>
        [new("alle", "Alle", new()), new("heute", "Heute", new(From: today.Date)), new("woche", "7 Tage", new(From: today.Date.AddDays(-6)))];

    public static IEnumerable<(string Name, string? Value)> Pairs(ProtocolFilter filter) =>
    [
        ("ag", filter.Agent), ("objtyp", filter.Type), ("objid", filter.Record), ("aktion", filter.Action?.ToString()),
        ("von", filter.From?.ToString("yyyy-MM-dd")), ("bis", filter.To?.ToString("yyyy-MM-dd")),
    ];

    public static ProtocolFilter Read(string query, bool withAction)
        => new(QueryState.Read(query, "ag"), QueryState.Read(query, "objtyp"), QueryState.Read(query, "objid"),
            withAction ? QueryState.ReadEnum<AuditAction>(query, "aktion") : null, Day(QueryState.Read(query, "von")), Day(QueryState.Read(query, "bis")));

    /// <summary>"1.204 Treffer, hier stehen die neuesten 1.000."; null while nothing is cut off.</summary>
    public static string? Cut(int total, int shown)
        => total <= shown ? null : $"{NumberWords.Digits(total)} Treffer, hier stehen die neuesten {NumberWords.Digits(shown)}. Filtere enger für ältere.";

    public static bool Matches(AuditChangeRow row, string? word)
        => Holds(word, row.AgentName, AuditEntityDisplay.Label(row.EntityType), AuditActionDisplay.Name(row.Action))
            || (!string.IsNullOrWhiteSpace(word) && Fields(row).Any(f => Holds(word, f.Field, f.Alt, f.New)));

    public static bool Matches(AuditAccessRow row, string? word) => Holds(word, row.AgentName, AuditEntityDisplay.Label(row.EntityType));

    // the type decides the enum: one field name means different things on different records
    public static IReadOnlyList<AuditDisplay.FieldChange> Fields(AuditChangeRow row) => AuditDisplay.Parse(row.ChangesJson, entityType: row.EntityType).ToList();

    public static RowView View(AuditChangeRow row, DateTime today, IReadOnlyDictionary<string, string> realNames, string href)
    {
        var local = row.TimestampUtc.ToLocalTime();
        var fields = Fields(row);
        var actor = AgentWords.Named(row.AgentName, row.AgentId, realNames);
        var what = fields.Count == 0 ? actor : $"{actor}: {string.Join(", ", fields.Select(f => f.Field))}";
        return new RowView($"{row.Id}", href, AuditEntityDisplay.Label(row.EntityType), AuditActionDisplay.Name(row.Action), RecordEntries.Plain(what, PlaceLimit) ?? actor, null,
            $"{local:HH:mm}", false, ChronicleViews.DayName(local, today), AnalysisScenes.Turn(fields.Count),
            new PreviewView(ChronicleViews.Changes(fields) ?? "Ohne einzelne Felder.", null,
                [("Wer", actor), ("Wann", local.ToString("dd.MM.yyyy HH:mm:ss")), ("Aktion", AuditActionDisplay.Name(row.Action))]) { Agents = NamedAgent.Of(row.AgentId, row.AgentName) });
    }

    public static RowView View(AuditAccessRow row, AccessTowers towers, DateTime today, IReadOnlyDictionary<string, string> realNames, string href)
    {
        var local = row.TimestampUtc.ToLocalTime();
        var actor = AgentWords.Named(row.AgentName, row.AgentId, realNames);
        var label = AuditEntityDisplay.Label(row.EntityType);
        return new RowView($"{row.Id}", href, actor, null, $"hat {label} geöffnet", null, $"{local:HH:mm}", false, ChronicleViews.DayName(local, today),
            towers.SceneOf(row, local.Hour), new PreviewView("Jede Säule ist ein Agent, von oben nach unten die Stunden des Tages.", null,
                [("Wer", actor), ("Akte", label), ("Wann", local.ToString("dd.MM.yyyy HH:mm:ss"))]) { Agents = NamedAgent.Of(row.AgentId, row.AgentName) });
    }

    private static bool Holds(string? word, params string?[] texts)
        => string.IsNullOrWhiteSpace(word) || texts.Any(t => t?.Contains(word.Trim(), StringComparison.CurrentCultureIgnoreCase) == true);

    private static DateTime? Day(string? value) => DateTime.TryParse(value, out var day) ? day.Date : null;
}

/// <summary>Who read at which hour, from the rows of the list alone.</summary>
public sealed class AccessTowers
{
    private readonly List<string> _agents;

    public AccessTowers(IReadOnlyList<AuditAccessRow> rows)
    {
        var groups = rows.GroupBy(KeyOf).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).Take(ProtocolViews.TowerLimit).ToList();
        _agents = groups.Select(g => g.Key).ToList();
        if (groups.Count == 0)
        {
            return;
        }
        Stock = AnalysisScenes.WindowStock(groups.Select(g => g.First().AgentName ?? "System").ToList(),
            groups.Select(g => (IReadOnlyList<int>)Hours(g)).ToList());
    }

    /// <summary>Figures the rows share; null without any row.</summary>
    public string? Stock { get; }

    public Scene SceneOf(AuditAccessRow row, int hour)
    {
        if (Stock is null)
        {
            return AnalysisScenes.Quiet;
        }
        var at = _agents.IndexOf(KeyOf(row));
        return AnalysisScenes.WindowAt(at, at < 0 ? -1 : hour);
    }

    private static string KeyOf(AuditAccessRow row) => row.AgentId ?? row.AgentName ?? string.Empty;

    private static int[] Hours(IEnumerable<AuditAccessRow> rows)
    {
        var hours = new int[24];
        foreach (var row in rows)
        {
            hours[row.TimestampUtc.ToLocalTime().Hour]++;
        }
        return hours;
    }
}
