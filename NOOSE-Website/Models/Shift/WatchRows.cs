using NOOSE_Website.Data.Entities;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.Groups;
using NOOSE_Website.Data.Entities.Notifications;
using NOOSE_Website.Models.Analysis;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Shift;

/// <summary>A followed record with its unread change and the way of its score.</summary>
public sealed record WatchLine(FollowedRecord Record, Notification? Change, IReadOnlyList<int> Trend);

/// <summary>Which followed records are shown.</summary>
/// <param name="Type">Entity type; null is every type.</param>
public sealed record WatchFilter(string? Type = null, bool Changed = false);

/// <summary>Rows, orders and sentences of the followed records.</summary>
public static class WatchRows
{
    public const string DefaultOrder = "neues";
    private const string ByFollowing = "gefolgt";
    private const string ByName = "name";

    private const string ChangedKey = "geaendert";

    public static IReadOnlyList<ListPreset> Orders { get; } =
        [new(DefaultOrder, "Neues zuerst"), new(ByFollowing, "Zuletzt gefolgt"), new(ByName, "Von A bis Z")];

    /// <summary>Everything, what changed and one entry per type in the list.</summary>
    public static IReadOnlyList<FilterPreset<WatchFilter>> Presets(IReadOnlyList<WatchLine> lines)
        =>
        [
            new("alle", "Alle Akten", new()),
            // a partner gets no notices of changes
            new(ChangedKey, "Mit Änderung", new(Changed: true), InternalOnly: true),
            .. lines.Select(l => l.Record.Type).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)
                .Select(t => new FilterPreset<WatchFilter>(t.ToLowerInvariant(), t == nameof(Agent) ? "Personalakten" : RecordTypeDisplay.Plural(t), new(t))),
        ];

    public static string? KeyOf(WatchFilter filter) => filter.Changed ? ChangedKey : filter.Type?.ToLowerInvariant();

    public static WatchFilter Read(string? key, IReadOnlyList<WatchLine> lines)
        => Presets(lines).FirstOrDefault(p => p.Key == key)?.Filter ?? new();

    /// <summary>One unread notice per record, by its address.</summary>
    public static IReadOnlyList<WatchLine> Of(IReadOnlyList<FollowedRecord> followed, IReadOnlyList<Notification> changes,
        Func<FollowedRecord, IReadOnlyList<int>> trend)
    {
        var byHref = changes.Where(n => !string.IsNullOrWhiteSpace(n.Href))
            .GroupBy(n => n.Href!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.MaxBy(n => n.CreatedAt)!, StringComparer.OrdinalIgnoreCase);
        // a record out of reach says nothing but that it is followed
        return followed.Select(r => new WatchLine(r, r.Accessible && r.Href is { } href ? byHref.GetValueOrDefault(href) : null,
            r.Accessible ? trend(r) : [])).ToList();
    }

    public static bool Matches(WatchLine line, WatchFilter filter, string? search)
        => (filter.Type is null || line.Record.Type == filter.Type)
            && (!filter.Changed || line.Change is not null)
            && (string.IsNullOrWhiteSpace(search) || Name(line.Record).Contains(search.Trim(), StringComparison.OrdinalIgnoreCase)
                || line.Record.Display.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase));

    public static IReadOnlyList<WatchLine> Ordered(IEnumerable<WatchLine> lines, string order) => order switch
    {
        ByFollowing => lines.OrderByDescending(l => l.Record.CreatedAt).ToList(),
        ByName => lines.OrderBy(l => Name(l.Record), StringComparer.CurrentCultureIgnoreCase).ToList(),
        _ => lines.OrderByDescending(l => l.Change is not null).ThenByDescending(l => l.Change?.CreatedAt).ThenByDescending(l => l.Record.CreatedAt).ToList(),
    };

    public static string Sentence(IReadOnlyList<WatchLine> lines, bool partner)
    {
        var records = NumberWords.Count(lines.Count, "einer Akte", "Akten");
        if (lines.Count == 0)
        {
            return partner ? "Sie folgen noch keiner Akte." : "Du folgst noch keiner Akte.";
        }
        if (partner)
        {
            return $"Sie folgen {records}.";
        }
        var changed = lines.Count(l => l.Change is not null);
        return changed switch
        {
            0 => $"Du folgst {records}, seit deinem letzten Blick blieb alles gleich.",
            1 when lines.Count == 1 => "Du folgst einer Akte, und sie hat sich geändert.",
            1 => $"Du folgst {records}, eine davon hat sich geändert.",
            _ => $"Du folgst {records}, {NumberWords.Of(changed)} davon haben sich geändert.",
        };
    }

    public static RowView View(WatchLine line, string order, DateTime nowUtc, bool anyChange)
    {
        var record = line.Record;
        var status = line.Change is { } change ? ListWording.Changed(change.CreatedAt, nowUtc) : null;
        return new RowView($"{record.Type}:{record.Id}", record.Href ?? string.Empty, Name(record), Word(record.Type),
            $"beobachtet {ListWording.Since(record.CreatedAt, nowUtc)}", null, status, line.Change is not null,
            order != DefaultOrder || !anyChange ? null : line.Change is null ? "Ohne Neues" : "Neu seit deinem letzten Blick",
            Picture(line), new PreviewView(Name(record), status, [], Trend(line.Trend)))
        {
            Short = Trend(line.Trend) ?? string.Empty,
        };
    }

    /// <summary>The way of a score in words; null with too little history.</summary>
    public static string? Trend(IReadOnlyList<int> values)
    {
        if (values.Count < 2)
        {
            return null;
        }
        var (first, last) = (values[0], values[^1]);
        var over = $"über {NumberWords.Of(values.Count)} Bewertungen";
        return first == last ? $"Der Score steht {over} wieder bei {last}."
            : $"Der Score {(last > first ? "stieg" : "fiel")} {over} von {first} auf {last}.";
    }

    private static string Name(FollowedRecord record) => record.Accessible ? RecordNames.Short(record.Display) : "Nicht mehr zugänglich";

    private static string Word(string type) => type == nameof(Agent) ? "Personalakte" : RecordTypeDisplay.Name(type);

    private static Scene Picture(WatchLine line)
        => line.Trend.Count >= 2 ? Scenes.Scenes.Curve(line.Trend)
            : line.Record.Type is nameof(Faction) or nameof(PersonGroup) ? Scenes.Scenes.Group(null)
            : Scenes.Scenes.Figure("auge");
}
