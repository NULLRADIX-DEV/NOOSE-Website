using NOOSE_Website.Models.Analysis;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Navigation.Shell;

namespace NOOSE_Website.Models.LeadDesk;

/// <summary>Which deletions the list shows.</summary>
public sealed record TrashFilter(bool Mine = false, bool ThisWeek = false);

/// <summary>One deleted record with its place on the list.</summary>
public sealed record TrashLine(TrashItem Item, string KindName, int Place, int Of);

/// <summary>The bin: its kinds in groups and its rows by day; only of what the service returned.</summary>
public static class TrashRows
{
    public const string Address = "/papierkorb";
    public const string ByDay = "neu";
    public const string ByName = "bezeichnung";
    public const string ByReference = "aktenzeichen";

    /// <summary>Value of <c>?arten=</c> that also lists the empty kinds.</summary>
    public const string AllKinds = "alle";

    private const int PlaceLimit = 90;

    // kinds in page order, each once
    private static readonly (string Title, string[] Keys)[] Groups =
    [
        ("Akten", ["personen", "fraktionen", "personengruppen", "parteien", "drogenrouten", "vorgaenge", "operationen", "beweismittelprotokolle", "taskforces", "ermittlungen", "informanten", "anordnungen"]),
        ("Dienst", ["aufgaben", "brett", "kalender", "besprechungen", "aktivitaeten", "praesentationen", "funk", "abmeldungen", "entfuehrungen", "schusswaffengebrauch"]),
        ("Kammer und Kasse", ["asservate-items", "asservate-eintraege", "kasse-buchungen", "finanzierungen", "verpflegung"]),
        ("Administration", ["disziplinarverfahren", "dienstzeugnisse", "parlamentarische-anfragen"]),
        ("Bürger", ["hinweise", "tickets", "fahndungs-einsprueche", "oeffentliche-seiten", "oeffentliche-fahndungen", "oeffentliche-fraktionsprofile", "pressemitteilungen", "oeffentliche-warnungen", "oeffentliche-lageberichte"]),
        ("Nachschlagen", ["gesetzbuecher", "gesetze", "dienstverordnung", "handbuch-kapitel", "handbuch-artikel", "neuerungen", "feedback"]),
    ];

    /// <summary>Kinds this page sorts into a group.</summary>
    public static IEnumerable<string> Known => Groups.SelectMany(g => g.Keys);

    public static string Of(string? kind, bool allKinds = false)
        => (kind, allKinds) switch
        {
            (null, false) => Address,
            (null, true) => $"{Address}?arten={AllKinds}",
            (_, false) => $"{Address}?tab={kind}",
            _ => $"{Address}?tab={kind}&arten={AllKinds}",
        };

    /// <summary>The kind of a <c>?tab=</c> value; anything unknown shows all.</summary>
    public static TrashKind? Kind(IReadOnlyList<TrashKind> kinds, string? tab)
        => kinds.FirstOrDefault(k => string.Equals(k.Key, tab, StringComparison.OrdinalIgnoreCase));

    /// <summary>The kinds as sibling pages with their number; empty ones only on demand or when open.</summary>
    /// <param name="items">Null while the numbers are still loading.</param>
    public static IReadOnlyList<SideBlock> Blocks(IReadOnlyList<TrashKind> kinds, IReadOnlyList<TrashItem>? items, string? current, bool allKinds)
    {
        var counts = items?.CountBy(i => i.Kind).ToDictionary(c => c.Key, c => c.Value, StringComparer.OrdinalIgnoreCase);
        int? Count(TrashKind kind) => counts is null ? null : counts.GetValueOrDefault(kind.Key);
        SideLink Link(TrashKind kind) => new(kind.Label, Of(kind.Key, allKinds), Count(kind), kind.Key == current, kind.Key);
        bool Shown(TrashKind kind) => allKinds || kind.Key == current || Count(kind) > 0;

        var blocks = new List<SideBlock> { new(null, [new SideLink("Alles", Of(null, allKinds), items?.Count, current is null)]) };
        foreach (var (title, keys) in Groups)
        {
            var links = keys.Select(k => Kind(kinds, k)).OfType<TrashKind>().Where(Shown).Select(Link).ToList();
            if (links.Count > 0)
            {
                blocks.Add(new SideBlock(title, links));
            }
        }
        // a kind nobody sorted yet must not vanish
        var others = kinds.Where(k => !Known.Contains(k.Key, StringComparer.OrdinalIgnoreCase)).Where(Shown).Select(Link).ToList();
        if (others.Count > 0)
        {
            blocks.Add(new SideBlock("Weiteres", others));
        }
        blocks.Add(new SideBlock("Arten", [new SideLink(allKinds ? "Nur gefüllte zeigen" : "Auch leere zeigen", Of(current, !allKinds), null, false)]));
        return blocks;
    }

    /// <summary>How much lies there and what went last.</summary>
    public static string Sentence(IReadOnlyList<TrashItem> items, DateTime nowUtc)
    {
        if (items.Count == 0)
        {
            return "Hier liegt nichts.";
        }
        var last = items.Where(i => i.DeletedAt is not null).MaxBy(i => i.DeletedAt);
        var first = $"{NumberWords.Start(NumberWords.Count(items.Count, "ein Eintrag", "Einträge"))}";
        if (last?.DeletedAt is not { } at)
        {
            return $"{first}.";
        }
        var day = ListWording.Day(at, nowUtc);
        var by = string.IsNullOrWhiteSpace(last.DeletedBy) ? string.Empty : $" von {last.DeletedBy}";
        return $"{first}, zuletzt gelöscht {char.ToLowerInvariant(day[0])}{day[1..]}{by}.";
    }

    public static IReadOnlyList<FilterPreset<TrashFilter>> Presets { get; } =
    [
        new("alle", "Alles", new()),
        new("eigene", "Von mir gelöscht", new(Mine: true)),
        new("woche", "Aus dieser Woche", new(ThisWeek: true)),
    ];

    public static IReadOnlyList<ListPreset> Orders { get; } = [new(ByDay, "Zuletzt gelöscht"), new(ByName, "Nach Bezeichnung"), new(ByReference, "Nach Aktenzeichen")];

    public static bool Matches(TrashItem item, TrashFilter filter, string? me, DateTime nowUtc)
        => (!filter.Mine || (me is not null && item.DeletedById == me)) && (!filter.ThisWeek || item.DeletedAt >= nowUtc.AddDays(-7));

    public static bool Found(TrashItem item, string? search)
    {
        if (string.IsNullOrWhiteSpace(search))
        {
            return true;
        }
        var text = search.Trim();
        return new[] { item.Title, item.Reference, item.Detail, item.DeletedBy }.Any(v => v?.Contains(text, StringComparison.OrdinalIgnoreCase) == true);
    }

    public static IReadOnlyList<TrashLine> Ordered(IEnumerable<TrashItem> items, IReadOnlyList<TrashKind> kinds, string order)
    {
        var words = StringComparer.CurrentCultureIgnoreCase;
        var ordered = (order switch
        {
            ByName => items.OrderBy(i => i.Title, words),
            ByReference => items.OrderBy(i => string.IsNullOrWhiteSpace(i.Reference)).ThenBy(i => i.Reference, words),
            _ => items.OrderByDescending(i => i.DeletedAt),
        }).ThenBy(i => i.Id, StringComparer.Ordinal).ToList();
        var names = kinds.ToDictionary(k => k.Key, k => k.Label, StringComparer.OrdinalIgnoreCase);
        return ordered.Select((item, i) => new TrashLine(item, names.GetValueOrDefault(item.Kind, "Eintrag"), i, ordered.Count)).ToList();
    }

    public static string RowId(TrashItem item) => $"{item.Kind}:{item.Id}";

    /// <param name="mixed">True where several kinds stand together.</param>
    public static RowView View(TrashLine line, string order, bool mixed, DateTime nowUtc)
    {
        var item = line.Item;
        var detail = Plain(item.Detail);
        var place = string.Join(", ", new[] { mixed ? line.KindName : null, detail }.OfType<string>());
        var time = item.DeletedAt is { } at ? MonthWords.Local(at).ToString(order == ByDay ? "HH:mm" : "dd.MM.yyyy") : null;
        var facts = new (string Label, string? Value)[]
            {
                ("Gelöscht", item.DeletedAt is { } moment ? MonthWords.Moment(moment) : null), ("Von", item.DeletedBy), ("Aktenzeichen", item.Reference),
            }
            .Where(f => !string.IsNullOrWhiteSpace(f.Value)).Select(f => (f.Label, f.Value!)).ToList();
        return new RowView(RowId(item), string.Empty, Plain(item.Title) ?? line.KindName, item.Reference, place.Length > PlaceLimit ? place[..PlaceLimit].TrimEnd() + "…" : place, null,
            string.Join(", ", new[] { item.DeletedBy, time }.Where(v => !string.IsNullOrWhiteSpace(v))), false,
            order == ByDay && item.DeletedAt is { } day ? ListWording.Day(day, nowUtc) : null,
            LeadScenes.Bin(line.Of, line.Place), new PreviewView(line.KindName, null, facts, detail)) { Short = string.Empty };
    }

    // the services join their details with dots
    private static string? Plain(string? text)
        => string.IsNullOrWhiteSpace(text) ? null : text.Replace(" · ", ", ", StringComparison.Ordinal);
}
