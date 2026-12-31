using System.Globalization;
using NOOSE_Website.Data.Entities.Warrants;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Organisations;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Warrants;

/// <summary>Filter of the warrant list; null means every state.</summary>
public sealed record WarrantListFilter(WarrantState? State = null);

/// <summary>Filters, orders and rows of the warrant list; only what the service listed for the viewer.</summary>
public static class WarrantListRules
{
    public const string DefaultOrder = "wartend";

    private const int PlaceLimit = 80;

    public static IReadOnlyList<FilterPreset<WarrantListFilter>> Presets { get; } =
    [
        new("alle", "Alle", new()),
        .. WarrantStateDisplay.All.Select(s => new FilterPreset<WarrantListFilter>(s.ToString(), WarrantStateDisplay.Name(s), new(s))),
    ];

    public static IReadOnlyList<ListPreset> Orders { get; } =
    [
        new(DefaultOrder, "Wartende zuerst"),
        new("neu", "Die neuesten zuerst"),
        new("name", "Nach Person"),
        new("ablauf", "Läuft zuerst ab"),
    ];

    public static string KnownOrder(string? key) => Orders.Any(o => o.Key == key) ? key! : DefaultOrder;

    public static bool Matches(WarrantView row, WarrantListFilter filter, string? search)
        => (filter.State is null || row.State == filter.State)
            && (string.IsNullOrWhiteSpace(search)
                || new[] { row.Warrant.CaseNumber, row.PersonName, row.Warrant.Subject }
                    .Any(v => v.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase)));

    public static IReadOnlyList<WarrantView> Ordered(IEnumerable<WarrantView> rows, string order)
        => (KnownOrder(order) switch
        {
            "neu" => rows.OrderByDescending(r => r.Warrant.CreatedAt),
            "name" => rows.OrderBy(r => r.PersonName, StringComparer.CurrentCultureIgnoreCase),
            "ablauf" => rows.OrderBy(r => r.State != WarrantState.Valid).ThenBy(r => r.Warrant.ValidUntil),
            _ => rows.OrderBy(r => Rank(r.State)).ThenByDescending(r => r.Warrant.CreatedAt),
        }).ToList();

    private static int Rank(WarrantState state) => state switch
    {
        WarrantState.Requested => 0,
        WarrantState.Valid => 1,
        _ => 2,
    };

    private static string GroupName(WarrantState state) => Rank(state) switch
    {
        0 => "Wartet auf Unterschrift",
        1 => "Gültig",
        _ => "Nicht mehr gültig",
    };

    /// <summary>How many wait, and how many of them on the viewer.</summary>
    public static string Sentence(IReadOnlyList<WarrantView> rows)
    {
        var waiting = rows.Count(r => r.State == WarrantState.Requested);
        var mine = rows.Count(r => r.State == WarrantState.Requested && r.MaySign);
        var words = waiting switch
        {
            0 => "Nichts wartet auf eine Unterschrift.",
            1 => "Eine Anordnung wartet auf eine Unterschrift.",
            _ => $"{waiting} Anordnungen warten auf eine Unterschrift.",
        };
        return mine == 0 ? words : $"{words} {(mine == 1 ? "Eine davon" : $"{mine} davon")} darfst du unterzeichnen.";
    }

    public static RowView View(WarrantView row, bool grouped)
    {
        var w = row.Warrant;
        var status = row.State switch
        {
            WarrantState.Requested => "Wartet",
            WarrantState.Valid when w.ValidUntil is { } until => $"Bis {Day(until)}",
            _ => WarrantStateDisplay.Name(row.State),
        };
        var subject = w.Subject.ReplaceLineEndings(" ");
        var place = subject.Length <= PlaceLimit ? subject : RecordEntries.Plain(subject, PlaceLimit) ?? string.Empty;
        var preview = new PreviewView(RecordEntries.Plain(w.Subject, 240), null,
        [
            ("Beantragt von", w.RequesterName ?? string.Empty),
            ("Beantragt am", WarrantRecord.Moment(w.CreatedAt)),
            ("Gültig bis", w.ValidUntil is { } end ? WarrantRecord.Moment(end) : string.Empty),
        ]) { Agents = NamedAgent.Of(w.CreatedById, w.RequesterName) };
        return new RowView(row.Warrant.Id, WarrantSections.Address(w.Id), row.PersonName, WarrantRecord.ShortType(w.Type), place,
            new LevelView(w.CaseNumber, 0, 0), status, row.State == WarrantState.Requested && row.MaySign,
            grouped ? GroupName(row.State) : null, WarrantRecord.Paper(row), preview)
        {
            Short = string.Empty,
        };
    }

    private static string Day(DateTime utc)
        => DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime().ToString("dd.MM.", CultureInfo.InvariantCulture);
}

/// <summary>The sections of one warrant and their addresses.</summary>
public static class WarrantSections
{
    public const string ListAddress = "/anordnungen";
    public const string Paper = "anordnung";
    public const string Course = "verlauf";
    public const string Links = "verknuepfungen";

    private const string Group = "Akte";

    public static string Address(string id) => $"{ListAddress}/{Uri.EscapeDataString(id)}";

    /// <summary>A partner has no list and no links; a warrant of an investigation leads back to it.</summary>
    public static IReadOnlyList<SectionLink> For(Warrant warrant, bool partner)
    {
        var record = Address(warrant.Id);
        var links = new List<SectionLink>();
        if (warrant.InvestigationId is { } investigation)
        {
            links.Add(new(OrgSections.List, "Zur Ermittlung", string.Empty, string.Empty,
                $"/ermittlungen/{Uri.EscapeDataString(investigation)}"));
        }
        else if (!partner)
        {
            links.Add(new(OrgSections.List, "Alle Anordnungen", string.Empty, string.Empty, ListAddress));
        }
        links.Add(new(OrgSections.Overview, "Überblick", Group, "Was gilt?", record));
        links.Add(new(Paper, "Anordnung", Group, "Was wurde angeordnet?", $"{record}?tab={Paper}"));
        links.Add(new(Course, "Verlauf", Group, "Was ist der Reihe nach passiert?", $"{record}?tab={Course}"));
        if (!partner)
        {
            links.Add(new(Links, "Verknüpfungen", Group, "Womit hängt sie zusammen?", $"{record}?tab={Links}"));
        }
        return links;
    }

    public static SectionLink Find(IReadOnlyList<SectionLink> links, string? tab)
        => links.FirstOrDefault(l => l.Slug == tab && l.Slug != OrgSections.List)
            ?? links.First(l => l.Slug == OrgSections.Overview);
}

/// <summary>What the page of one warrant says; plain text only.</summary>
public static class WarrantRecord
{
    public static string Moment(DateTime utc)
        => DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime().ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture);

    public static string ShortType(WarrantType type) => type switch
    {
        WarrantType.Search => "Durchsuchung",
        WarrantType.Seizure => "Beschlagnahme",
        WarrantType.Arrest => "Festnahme",
        _ => "Anordnung",
    };

    /// <summary>The paper on the stage.</summary>
    public static Scenes.Scene Paper(WarrantView view)
        => Scenes.Scenes.Paper(WarrantTypeDisplay.Name(view.Warrant.Type), view.PersonName,
            $"{view.Warrant.CaseNumber}, {WarrantStateDisplay.Name(view.State)}",
            $"{view.Warrant.Subject}\n\n{string.Join('\n', WarrantRules.LegalBasisLines(view.Warrant))}", false, null);

    /// <summary>What the state means, in one sentence.</summary>
    public static string Banner(WarrantView v) => v.State switch
    {
        WarrantState.Requested => v.Warrant.InvestigationId is null
            ? "Wartet auf die Unterschrift der Führung. Bis dahin gilt nichts und es gibt kein Papier."
            : "Wartet auf die Unterschrift der FIB-Führung oder des zuständigen Staatsanwalts. Bis dahin gilt nichts und es gibt kein Papier.",
        WarrantState.Valid => $"Gültig bis {Until(v.Warrant.ValidUntil)}. Das Papier darf vorgezeigt werden.",
        WarrantState.Expired => $"Abgelaufen am {Until(v.Warrant.ValidUntil)}. Das Papier gilt nicht mehr.",
        WarrantState.Cancelled => $"Aufgehoben am {Until(v.Warrant.CancelledAt)}. Das Papier gilt nicht mehr.",
        WarrantState.Rejected => "Abgelehnt. Diese Anordnung ist nie in Kraft getreten.",
        _ => string.Empty,
    };

    private static string Until(DateTime? utc) => utc is { } at ? Moment(at) : "unbekannt";

    public static string Validity(Warrant w)
        => w.ValidFrom is { } from && w.ValidUntil is { } until
            ? $"{Moment(from)} bis {Moment(until)}"
            : $"{WarrantRules.ValidityLabel(w.ValidityDays)} ab Unterschrift (beantragt)";

    public static IReadOnlyList<FactView> Facts(WarrantView view, bool partner)
    {
        var w = view.Warrant;
        return
        [
            new("Status", WarrantStateDisplay.Name(view.State), Urgent: view.State == WarrantState.Requested && view.MaySign),
            new("Betroffene Person", view.PersonName, Href: partner ? null : $"/personen/{w.PersonId}"),
            new("Gültigkeit", w.ValidUntil is { } until
                ? $"Bis {Moment(until)}"
                : $"{WarrantRules.ValidityLabel(w.ValidityDays)} ab Unterschrift"),
        ];
    }

    /// <summary>The course of the request, oldest first.</summary>
    public static List<EntryView> Course(WarrantView view)
    {
        var w = view.Warrant;
        var steps = new List<(string Title, DateTime At, string? Note)>
        {
            ($"Beantragt von {w.RequesterName ?? "unbekannt"}", w.CreatedAt, null),
        };
        if (w.DecidedAt is { } decided)
        {
            var who = string.Join(", ", new[]
            {
                w.DeciderName ?? "unbekannt",
                w.DeciderRank is { } rank ? RankDisplay.Name(rank) : null,
                w.DeciderFunction,
            }.Where(x => !string.IsNullOrWhiteSpace(x)));
            steps.Add(($"{(w.Status == WarrantStatus.Rejected ? "Abgelehnt" : "Unterzeichnet")} von {who}", decided, w.DecisionNote));
        }
        if (w.CancelledAt is { } cancelled)
        {
            steps.Add(($"Aufgehoben von {w.CancelledByName ?? "unbekannt"}", cancelled, w.CancellationReason));
        }
        if (view.State == WarrantState.Expired && w.ValidUntil is { } expired)
        {
            steps.Add(("Abgelaufen", expired, null));
        }
        var dates = steps.Select(s => RecordEntries.Moment(s.At)).ToList();
        return steps.Select((s, i) => new EntryView(s.Title, RecordEntries.Moment(s.At), More: s.Note, Scene: RecordEntries.Path(dates, i))
            {
                Agents = i == 0 ? NamedAgent.Of(w.CreatedById, w.RequesterName)
                    : i == 1 && w.DecidedAt is not null ? NamedAgent.Of(w.DeciderId, w.DeciderName) : [],
            })
            .ToList();
    }

    /// <summary>What stands on the paper, for the overview.</summary>
    public static List<EntryView> OnPaper(WarrantView view, bool partner)
    {
        var w = view.Warrant;
        var entries = new List<EntryView>
        {
            new("Gegenstand", More: RecordEntries.Plain(w.Subject, 240), Scene: Paper(view)),
            new("Rechtsgrundlage", More: string.Join(", ", WarrantRules.LegalBasisLines(w)), Scene: Paper(view)),
        };
        if (w.InvestigationId is { } investigation)
        {
            entries.Add(new("Ermittlung", More: view.InvestigationLabel is { } label ? PageText.Commas(label) : "Zur Ermittlungsakte",
                Href: $"/ermittlungen/{investigation}", Scene: Scenes.Scenes.Figure("lupe")));
        }
        else if (w.CaseId is { } caseId && !partner)
        {
            entries.Add(new(view.CaseTitle ?? "Vorgang", "Vorgang", view.CaseCaseNumber, Href: $"/vorgaenge/{caseId}",
                Scene: Scenes.Scenes.Figure("klammer")));
        }
        return entries;
    }
}
