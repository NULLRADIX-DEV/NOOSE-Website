using NOOSE_Website.Data.Entities.Abductions;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.Groups;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Organisations;
using NOOSE_Website.Models.Records;
using NOOSE_Website.Navigation.Shell;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Abductions;

/// <summary>Switches of the abduction list.</summary>
public sealed record AbductionFilter(bool Held = false, bool Leaked = false, bool Open = false);

/// <summary>Which compromised records show; the default are the open ones.</summary>
public sealed record CompromiseFilter(bool All = false);

/// <summary>Pages, rows and overview of abductions; only what the service returned to the viewer.</summary>
public static class AbductionRules
{
    public const string ListAddress = "/entfuehrungen";

    public const string ListTab = "uebersicht";
    public const string Compromised = "kompromittiert";
    public const string Master = "stammdaten";
    public const string Sources = "quellen";
    public const string Comments = "kommentare";
    public const string History = "historie";

    private const string Group = "Vorfall";

    public static IReadOnlyList<FilterPreset<AbductionFilter>> Presets { get; } =
    [
        new("alle", "Alle", new()),
        new("gefangen", "In Gefangenschaft", new(Held: true)),
        new("abfluss", "Mit Abfluss", new(Leaked: true)),
        new("offen", "Noch kompromittiert", new(Open: true)),
    ];

    public static IReadOnlyList<ListPreset> Orders { get; } =
    [
        new("offen", "Offene zuerst"),
        new("neu", "Die neuesten zuerst"),
        new("opfer", "Nach Opfer"),
        new("taeter", "Nach Täter"),
    ];

    public static IReadOnlyList<FilterPreset<CompromiseFilter>> CompromisePresets { get; } =
        [new("offen", "Noch offen", new()), new("alle", "Auch bereinigte", new(true))];

    public static IReadOnlyList<ListPreset> CompromiseOrders { get; } = [new("neu", "Die neuesten zuerst"), new("name", "Nach Akte")];

    public static string Address(string id) => $"{ListAddress}/{Uri.EscapeDataString(id)}";

    public static string CompromiseAddress(string id) => $"{ListAddress}?tab={Compromised}&eintrag={Uri.EscapeDataString(id)}";

    public static IReadOnlyList<SideLink> Pages(bool compromised) =>
    [
        new("Entführungen", ListAddress, null, !compromised),
        new("Kompromittierte Akten", $"{ListAddress}?tab={Compromised}", null, compromised),
    ];

    public static bool Matches(AbductionDisplay row, AbductionFilter filter, string? search)
    {
        var a = row.Abduction;
        if ((filter.Held && a.Outcome != AbductionOutcome.StillHeld) || (filter.Leaked && !a.InformationLeaked)
            || (filter.Open && row.CompromisedActiveCount == 0))
        {
            return false;
        }
        return string.IsNullOrWhiteSpace(search)
            || new[] { a.CaseNumber, row.VictimCodename, row.PerpetratorName, a.Location }
                .Any(v => v?.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase) == true);
    }

    public static IReadOnlyList<AbductionDisplay> Ordered(IEnumerable<AbductionDisplay> rows, string order)
        => (order switch
        {
            "neu" => rows.OrderByDescending(r => r.Abduction.Timestamp),
            "opfer" => rows.OrderBy(r => r.VictimCodename, StringComparer.CurrentCultureIgnoreCase),
            "taeter" => rows.OrderBy(r => r.PerpetratorName ?? "~", StringComparer.CurrentCultureIgnoreCase),
            _ => rows.OrderByDescending(r => r.Abduction.Outcome == AbductionOutcome.StillHeld)
                .ThenByDescending(r => r.Abduction.Timestamp),
        }).ToList();

    /// <summary>"6 Stunden", "3 Tage" or "seit 2 Tagen" while the agent is still held.</summary>
    public static string Duration(AgentAbduction a, DateTime nowUtc)
    {
        var held = a.Outcome == AbductionOutcome.StillHeld && a.ReleasedAt is null;
        if (!held && a.ReleasedAt is null)
        {
            return "unbekannt";
        }
        if (a.ReleasedAt is { } day && !KnownTime.Of(day, a.ReleaseHasTime))
        {
            // hour unknown
            var days = Math.Max(1, MeetingTime.Day(day).DayNumber - MeetingTime.Day(a.Timestamp).DayNumber);
            return days == 1 ? "1 Tag" : $"{days} Tage";
        }
        var span = (a.ReleasedAt ?? nowUtc) - a.Timestamp;
        var (count, one, many, since) = span.TotalHours < 48
            ? (Math.Max(1, (int)Math.Round(span.TotalHours)), "Stunde", "Stunden", "Stunden")
            : ((int)Math.Round(span.TotalDays), "Tag", "Tage", "Tagen");
        return held
            ? $"seit {count} {(count == 1 ? one : since)}"
            : $"{count} {(count == 1 ? one : many)}";
    }

    /// <summary>The path of one abduction with its hours, walked up to where it stands.</summary>
    public static Scenes.Scene Path(AgentAbduction a, DateTime nowUtc)
    {
        List<string> words = [$"Entführt {MonthWords.Moment(a.Timestamp)}"];
        if (a.TruthSerum)
        {
            words.Add("Serum");
        }
        words.Add(Duration(a, nowUtc));
        words.Add(a.Outcome == AbductionOutcome.StillHeld
            ? "noch nicht zurück"
            : $"{AbductionOutcomeDisplay.Name(a.Outcome)}{(a.ReleasedAt is { } at ? $" {KnownTime.Text(at, KnownTime.Of(at, a.ReleaseHasTime))}" : "")}");
        var steps = words.Select((w, i) => new Scenes.SceneLabel($"neben still {(i % 2 == 1 ? "u" : "o")}", w)).ToList();
        return Scenes.Scenes.Process(steps, a.Outcome == AbductionOutcome.StillHeld ? steps.Count - 2 : steps.Count - 1);
    }

    public static LevelView Leak(AgentAbduction a)
        => a.InformationLeaked
            ? new($"Abfluss {LeakSeverityDisplay.Name(a.LeakSeverity).ToLowerInvariant()}", (int)a.LeakSeverity, 4,
                a.LeakSeverity == LeakSeverity.Critical)
            : new("Kein Abfluss", 0);

    public static RowView View(AbductionDisplay row, bool grouped, DateTime nowUtc)
    {
        var a = row.Abduction;
        var held = a.Outcome == AbductionOutcome.StillHeld;
        var preview = new PreviewView(null, row.CompromisedActiveCount > 0
            ? row.CompromisedActiveCount == 1 ? "Eine Akte kompromittiert" : $"{row.CompromisedActiveCount} Akten kompromittiert"
            : null,
        [
            ("Täter", row.PerpetratorName ?? "unbekannt"),
            ("Zeitpunkt", MonthWords.Moment(a.Timestamp)),
            ("Dauer", Duration(a, nowUtc)),
        ]);
        return new RowView(a.Id, Address(a.Id), row.VictimCodename, a.CaseNumber,
            string.IsNullOrWhiteSpace(a.Location) ? row.PerpetratorName ?? string.Empty : a.Location, Leak(a),
            AbductionOutcomeDisplay.Name(a.Outcome), held, grouped ? held ? "Noch in Gefangenschaft" : "Beendet" : null,
            Path(a, nowUtc), preview);
    }

    public static string TypeLabel(string type) => type switch
    {
        nameof(Person) => "Person",
        "Agent" => "Agent",
        nameof(Faction) => "Fraktion",
        nameof(PersonGroup) => "Personengruppe",
        "Operation" => "Operation",
        nameof(Document) => "Dokument",
        "Case" => "Vorgang",
        "Taskforce" => "Taskforce",
        _ => type,
    };

    public static bool Matches(CompromisedRecord row, CompromiseFilter filter, string? search)
        => (filter.All || row.Status == CompromiseStatus.Compromised)
            && (string.IsNullOrWhiteSpace(search)
                || new[] { row.TargetDisplay, row.AbductionCaseNumber }
                    .Any(v => v.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase)));

    public static IReadOnlyList<CompromisedRecord> Ordered(IEnumerable<CompromisedRecord> rows, string order)
        => (order == "name"
            ? rows.OrderBy(r => r.TargetDisplay, StringComparer.CurrentCultureIgnoreCase)
            : rows.OrderByDescending(r => r.CompromisedAt)).ToList();

    public static RowView View(CompromisedRecord row)
    {
        var open = row.Status == CompromiseStatus.Compromised;
        var preview = new PreviewView(null, null,
        [
            ("Durch", row.AbductionCaseNumber),
            ("Seit", MonthWords.Moment(row.CompromisedAt)),
            ("Notiz", RecordEntries.Plain(row.Note, 120) ?? string.Empty),
        ]);
        return new RowView(row.CompromiseId, CompromiseAddress(row.CompromiseId), row.TargetDisplay, TypeLabel(row.TargetType),
            $"durch {row.AbductionCaseNumber}", null, CompromiseStatusDisplay.Name(row.Status), open, null,
            Scenes.Scenes.Figure(open ? "schloss" : "haken"), preview);
    }

    public static IReadOnlyList<SectionLink> Sections(string id)
    {
        var record = Address(id);
        return
        [
            new(OrgSections.List, "Alle Entführungen", string.Empty, string.Empty, ListAddress),
            new(OrgSections.Overview, "Überblick", Group, "Was ist passiert?", record),
            new(Master, "Stammdaten", Group, "Was steht im Vermerk?", $"{record}?tab={Master}"),
            new(Compromised, "Kompromittierte Akten", Group, "Welche Akten sind betroffen?", $"{record}?tab={Compromised}"),
            new(Sources, "Quellen", Group, "Worauf stützt sich das?", $"{record}?tab={Sources}"),
            new(Comments, "Notizen", Group, "Was sollten Kollegen wissen?", $"{record}?tab={Comments}"),
            new(History, "Zeitstrahl", Group, "Was ist der Reihe nach passiert?", $"{record}?tab={History}"),
        ];
    }

    public static SectionLink Find(IReadOnlyList<SectionLink> links, string? tab)
        => links.FirstOrDefault(l => l.Slug == tab && l.Slug != OrgSections.List)
            ?? links.First(l => l.Slug == OrgSections.Overview);

    public static FileView Overview(AbductionDisplay row, DateTime nowUtc)
    {
        var a = row.Abduction;
        var held = a.Outcome == AbductionOutcome.StillHeld;
        var by = row.PerpetratorName is { } name ? $"von {name}" : "von unbekannten Tätern";
        return new FileView(Path(a, nowUtc), $"Entführung {a.CaseNumber}",
            $"{row.VictimCodename} wurde {by} am {MonthWords.Moment(a.Timestamp)} entführt.",
            [
                new("Ausgang", AbductionOutcomeDisplay.Name(a.Outcome), Urgent: held),
                new("Täter", row.PerpetratorName ?? "unbekannt", Href: row.PerpetratorRoute),
                new("Dauer", Duration(a, nowUtc)),
            ])
        {
            Agents = NamedAgent.Of(a.VictimAgentId, row.VictimCodename),
        };
    }

    public static IReadOnlyList<UrgentView> Urgent(AbductionDisplay row)
    {
        List<UrgentView> lines = [];
        if (row.Abduction.Outcome == AbductionOutcome.StillHeld)
        {
            lines.Add(new($"{row.VictimCodename} ist noch in Gefangenschaft", "Befreiung läuft.", null, true));
        }
        if (row.CompromisedActiveCount > 0)
        {
            lines.Add(new(row.CompromisedActiveCount == 1 ? "Eine Akte ist kompromittiert" : $"{row.CompromisedActiveCount} Akten sind kompromittiert",
                "Prüfen und neu einstufen.", $"{Address(row.Abduction.Id)}?tab={Compromised}", true));
        }
        return lines;
    }

    public static IReadOnlyList<EntryView> CompromisedEntries(IReadOnlyList<CompromisedRecord> records, int take = int.MaxValue)
        => records.Take(take)
            .Select(r => new EntryView(r.TargetDisplay, CompromiseStatusDisplay.Name(r.Status), TypeLabel(r.TargetType),
                RecordEntries.Plain(r.Note), r.TargetRoute, r.Status == CompromiseStatus.Compromised, Scenes.Scenes.Figure("schloss")))
            .ToList();

    /// <summary>The chapters of the overview, ordered by use.</summary>
    /// <param name="notes">The remarks as this viewer reads them.</param>
    public static IReadOnlyList<FileChapter> Chapters(AbductionDisplay row, string? notes, IReadOnlyList<CompromisedRecord>? records,
        IReadOnlyList<SectionLink> links, DateTime nowUtc)
    {
        var a = row.Abduction;
        var path = Path(a, nowUtc);
        List<SectionLink> Only(params string[] slugs) => links.Where(l => slugs.Contains(l.Slug)).ToList();

        List<EntryView> course = [];
        if (a.Outcome != AbductionOutcome.StillHeld)
        {
            course.Add(new(AbductionOutcomeDisplay.Name(a.Outcome), a.ReleasedAt is { } end ? RecordEntries.Moment(end, KnownTime.Of(end, a.ReleaseHasTime)) : null, Scene: path));
        }
        if (a.TruthSerum)
        {
            course.Add(new("Wahrheitsserum verabreicht", Scene: path));
        }
        course.Add(new("Entführt", RecordEntries.Moment(a.Timestamp), a.Location, Scene: path));

        List<EntryView> leak = [];
        if (a.InformationLeaked)
        {
            leak.Add(new("Schweregrad", LeakSeverityDisplay.Name(a.LeakSeverity), Scene: Scenes.Scenes.Figure("schloss")));
            var kinds = string.Join(", ", LeakCategoryDisplay.Flags(a.LeakCategories).Select(LeakCategoryDisplay.Name));
            if (kinds.Length > 0)
            {
                leak.Add(new("Betroffen", More: kinds, Scene: Scenes.Scenes.Figure("schloss")));
            }
        }

        List<EntryView> state = [];
        if (notes is not null)
        {
            state.Add(new("Bemerkungen", More: notes, Scene: Scenes.Scenes.Figure("schrift")));
        }

        return
        [
            new("verlauf", "Verlauf", "Was ist passiert?", path, course, "Noch nichts passiert.", Only(History)),
            new("abfluss", "Abfluss", "Was ist abgeflossen?", Scenes.Scenes.Figure("schloss"), leak,
                "Kein Informationsabfluss dokumentiert.", []),
            new("akten", "Akten", "Welche Akten sind betroffen?", Scenes.Scenes.Figure("klammer"),
                records is null ? null : CompromisedEntries(records, FileRecordEntries.ChapterLimit),
                "Keine Akte als kompromittiert markiert.", Only(Compromised)),
            new("stand", "Stand", "Was sollte man wissen?", Scenes.Scenes.Figure("schrift"), state, "Keine Bemerkungen.",
                Only(Master, Sources, Comments)),
        ];
    }
}
