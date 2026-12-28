using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Records;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Investigations;

/// <summary>Overview, side list counts and search of an investigation record; everything comes from the returned detail.</summary>
public static class InvestigationRecord
{
    /// <summary>Most overdue tasks under "Jetzt wichtig".</summary>
    public const int TaskLimit = 3;

    private const int FactText = 120;

    // long texts are searched further than a list shows them
    private const int SearchText = 4000;

    public static string Figure(InvestigationKind kind) => kind == InvestigationKind.Infiltration ? "maske" : "lupe";

    public static Scene Picture(InvestigationDetail detail, bool partner)
        => detail.People.Count > 0
            ? InvestigationEntries.PeopleWeb(detail.People, partner, -1)
            : Scenes.Scenes.Figure(Figure(detail.Kind));

    /// <summary>One sentence on where the file stands and against whom.</summary>
    public static string Sentence(InvestigationDetail detail)
    {
        var subject = detail.Kind == InvestigationKind.Infiltration ? "Die Infiltration" : "Die Ermittlung";
        var state = detail.Status switch
        {
            InvestigationStatus.Indicted => "Anklage ist erhoben",
            InvestigationStatus.Trial => "Die Hauptverhandlung läuft",
            InvestigationStatus.Dismissed => $"{subject} ist eingestellt",
            InvestigationStatus.Closed => $"{subject} ist abgeschlossen",
            _ => $"{subject} läuft",
        };
        // the list is empty without the right on the people
        var accused = detail.People.Where(p => p.Role.Contains("Beschuldigt", StringComparison.OrdinalIgnoreCase))
            .Select(p => p.Name).Take(3).ToList();
        var against = accused.Count switch
        {
            0 => string.Empty,
            1 => $" gegen {accused[0]}",
            _ => $" gegen {string.Join(", ", accused.Take(accused.Count - 1))} und {accused[^1]}",
        };
        return $"{state}{against}.";
    }

    public static string AccessWord(InvestigationAccessView access)
    {
        if (access.FullAccess)
        {
            return "Vollzugriff";
        }
        var edits = InvestigationTabs.Slugs.Count(access.CanEdit);
        return edits switch
        {
            0 => "Nur lesen",
            1 => "Bearbeiten in einem Bereich",
            _ => $"Bearbeiten in {edits} Bereichen",
        };
    }

    public static string TaskforceWord(InvestigationDetail detail)
    {
        if (detail.TaskforceId is null)
        {
            return "Keine, nur FIB";
        }
        var name = string.Join(", ", new[] { detail.TaskforceName, detail.TaskforceCaseNumber }.Where(x => !string.IsNullOrWhiteSpace(x)));
        return name.Length == 0 ? "Taskforce" : name;
    }

    private static string? TaskforceHref(InvestigationDetail detail)
        => detail.TaskforceId is { } id && detail.TaskforceVisible ? $"/taskforces/{id}?tab=ermittlungen" : null;

    private static string Prosecutors(InvestigationDetail detail)
        => detail.Prosecutors.Count == 0 ? "Noch nicht eingetragen" : string.Join(", ", detail.Prosecutors);

    public static IReadOnlyList<FactView> Facts(InvestigationDetail detail)
        => FactSelection.Take(
        [
            new FactView("Status", InvestigationDisplay.Name(detail.Status)),
            new FactView("Eröffnet", InvestigationEntries.Day(detail.OpenedAt)),
            new FactView("Staatsanwalt", Prosecutors(detail)),
            new FactView("Taskforce", TaskforceWord(detail), Href: TaskforceHref(detail)),
            new FactView("Az. SID", detail.SidCaseNumber),
            new FactView("Az. 5Net", detail.FiveNetCaseNumber),
            new FactView("Anklage", InvestigationEntries.Text(detail.Indictment, FactText)),
            new FactView("Dein Zugriff", AccessWord(detail.Access)),
        ]);

    /// <summary>The fields of the cover sheet; the indictment stands on its own because it carries links.</summary>
    public static IReadOnlyList<FactView> CoverFacts(InvestigationDetail detail) =>
    [
        new("Aktenzeichen", detail.CaseNumber),
        new("Az. SID", detail.SidCaseNumber),
        new("Az. 5Net", detail.FiveNetCaseNumber),
        new("Art", InvestigationDisplay.Name(detail.Kind)),
        new("Status", InvestigationDisplay.Name(detail.Status)),
        new("Eröffnet", InvestigationEntries.Day(detail.OpenedAt)),
        new("Staatsanwalt", Prosecutors(detail)),
        new("Taskforce", TaskforceWord(detail), Href: TaskforceHref(detail)),
    ];

    /// <summary>The viewer's level on every tab; empty with full access.</summary>
    public static IReadOnlyList<FactView> AccessFacts(InvestigationAccessView access)
        => access.FullAccess
            ? []
            : InvestigationTabs.All.Select(t =>
            {
                var level = access.Level(t.Slug);
                return new FactView(t.Label, level == InvestigationAccessLevel.Edit && !access.MayWrite
                    ? InvestigationAccessLevelDisplay.Name(InvestigationAccessLevel.Read)
                    : InvestigationAccessLevelDisplay.Name(level));
            }).ToList();

    public static List<UrgentView> Urgent(InvestigationDetail detail, DateTime nowUtc)
    {
        var lines = detail.Tasks.Where(t => InvestigationEntries.Overdue(t, nowUtc))
            .OrderBy(t => t.DueAt)
            .Take(TaskLimit)
            .Select(t => new UrgentView(UrgencyRules.TaskDue(t.DueAt!.Value, nowUtc), InvestigationEntries.Text(t.Text, FactText) ?? "Aufgabe",
                InvestigationSections.Address(detail.Id, InvestigationTabs.Tasks, t.Id), true))
            .ToList();
        var open = detail.Charges.Count(c => c.Check == InvestigationChargeCheck.Open);
        if (open > 0)
        {
            lines.Add(new UrgentView(open == 1 ? "Ein Tatvorwurf ist noch ungeprüft" : $"{open} Tatvorwürfe sind noch ungeprüft",
                "Trifft er zu?", InvestigationSections.Address(detail.Id, InvestigationTabs.Charges), false));
        }
        return lines;
    }

    public static IReadOnlyList<FileChapter> Chapters(InvestigationDetail detail, IReadOnlyList<SectionLink> links, bool partner,
        DateTime nowUtc)
    {
        var chapters = new List<FileChapter>();

        void Add(string slug, string key, string name, string heading, string word, Scene scene, List<EntryView> entries, int total,
            string empty)
        {
            if (links.FirstOrDefault(l => l.Slug == slug) is not { } link)
            {
                return;
            }
            var way = total > FileRecordEntries.ChapterLimit ? link with { Name = $"Alle {total} {word}" } : link;
            chapters.Add(new FileChapter(key, name, heading, scene, entries.Take(FileRecordEntries.ChapterLimit).ToList(), empty, [way]));
        }

        var charges = InvestigationEntries.Charges(detail);
        Add(InvestigationTabs.Charges, "vorwurf", "Tatvorwurf", "Was wird vorgeworfen?", "Tatvorwürfe",
            charges.FirstOrDefault()?.Scene ?? Scenes.Scenes.Figure("schrift"), charges, charges.Count, "Noch kein Tatvorwurf.");
        var people = InvestigationEntries.People(detail, partner);
        Add(InvestigationTabs.People, "personen", "Personen", "Wer ist beteiligt?", "Personen",
            InvestigationEntries.PeopleWeb(detail.People, partner, -1), people, people.Count, "Noch niemand eingetragen.");
        var evidence = InvestigationEntries.Evidence(detail);
        Add(InvestigationTabs.Evidence, "beweise", "Beweismittel", "Was ist sichergestellt?", "Beweismittel",
            Scenes.Scenes.Figure("kiste"), evidence, evidence.Count, "Noch keine Beweismittel.");
        var interrogations = InvestigationEntries.Interrogations(detail);
        Add(InvestigationTabs.Interrogations, "vernehmungen", "Vernehmungen", "Wer hat was gesagt?", "Vernehmungen",
            interrogations.FirstOrDefault()?.Scene ?? Scenes.Scenes.Figure("schrift"), interrogations, interrogations.Count,
            "Noch keine Vernehmung.");
        var open = InvestigationEntries.Tasks(detail, nowUtc).Where((_, i) => !detail.Tasks[i].Done).ToList();
        Add(InvestigationTabs.Tasks, "aufgaben", "To-Do", "Was ist noch zu tun?", "Aufgaben",
            Scenes.Scenes.Lines(detail.Tasks.Count, -1), open, detail.Tasks.Count, "Nichts mehr zu tun.");
        return chapters;
    }

    /// <summary>What happened last, only for who gets the history section; null rows are still loading.</summary>
    public static FileChapter? Course(IReadOnlyList<InvestigationHistoryEntry>? rows, IReadOnlyList<SectionLink> links)
    {
        if (links.FirstOrDefault(l => l.Slug == InvestigationTabs.History) is not { } link)
        {
            return null;
        }
        var shown = rows?.Take(FileRecordEntries.ChapterLimit).ToList();
        var dates = shown?.Select(r => RecordEntries.Moment(r.At)).ToList() ?? [];
        var entries = shown?.Select((r, i) => new EntryView(r.What, dates[i], r.Tab, r.Who ?? "System", Scene: RecordEntries.Path(dates, i)))
            .ToList();
        return new FileChapter("verlauf", "Verlauf", "Was ist zuletzt passiert?", Scenes.Scenes.Figure("schrift"), entries,
            "Noch kein Verlauf.", [link with { Name = "Ganzer Verlauf" }]);
    }

    /// <summary>Numbers behind the side list; only sections the viewer gets.</summary>
    public static Dictionary<string, int> Counts(InvestigationDetail detail, IReadOnlyList<SectionLink> links)
    {
        var all = new (string Slug, int Count)[]
        {
            (InvestigationTabs.Charges, detail.Charges.Count),
            (InvestigationTabs.People, detail.People.Count),
            (InvestigationTabs.Evidence, detail.Evidence.Count),
            (InvestigationTabs.Interrogations, detail.Interrogations.Count),
            // what is still to do
            (InvestigationTabs.Tasks, detail.Tasks.Count(t => !t.Done)),
            (InvestigationTabs.Notes, detail.Notes.Count),
            (InvestigationTabs.Participants, detail.Participants.Count),
        };
        return all.Where(x => links.Any(l => l.Slug == x.Slug)).ToDictionary(x => x.Slug, x => x.Count, StringComparer.Ordinal);
    }

    /// <summary>Entries of every shown section, for the search inside the record.</summary>
    public static IReadOnlyList<SectionEntries> BySection(InvestigationDetail detail, IReadOnlyList<SectionLink> links, bool partner,
        DateTime nowUtc)
    {
        var cover = CoverFacts(detail).Where(f => !string.IsNullOrWhiteSpace(f.Value))
            .Select(f => new EntryView(f.Label, f.Value))
            .ToList();
        if (InvestigationEntries.Text(detail.Indictment, SearchText) is { } indictment)
        {
            cover.Add(new EntryView("Anklage", More: indictment));
        }
        var sections = new Dictionary<string, List<EntryView>>(StringComparer.Ordinal)
        {
            [InvestigationTabs.Overview] = cover,
            [InvestigationTabs.Charges] = InvestigationEntries.Charges(detail),
            [InvestigationTabs.Narrative] = RecordEntries.Plain(detail.NarrativeHtml, SearchText) is { } narrative
                ? [new EntryView("Tathergang", More: narrative)]
                : [],
            [InvestigationTabs.People] = InvestigationEntries.People(detail, partner)
                .Select((e, i) => e with { More = InvestigationEntries.Text(detail.People[i].Note, SearchText) }).ToList(),
            [InvestigationTabs.Evidence] = InvestigationEntries.Evidence(detail)
                .Select((e, i) => e with { More = InvestigationEntries.Text(detail.Evidence[i].Description, SearchText) }).ToList(),
            [InvestigationTabs.Interrogations] = InvestigationEntries.Interrogations(detail)
                .Select((e, i) => e with { More = Protocol(detail.Interrogations[i]) }).ToList(),
            [InvestigationTabs.Tasks] = InvestigationEntries.Tasks(detail, nowUtc),
            [InvestigationTabs.Notes] = InvestigationEntries.Notes(detail)
                .Select((e, i) => e with { More = InvestigationEntries.Text(detail.Notes[i].Text, SearchText) }).ToList(),
            [InvestigationTabs.Participants] = InvestigationEntries.Participants(detail),
        };
        // a section the viewer does not get is never searched
        return links.Where(l => sections.ContainsKey(l.Slug))
            .Select(l => new SectionEntries(l, sections[l.Slug]))
            .ToList();
    }

    private static string? Protocol(InvestigationInterrogationView v)
        => InvestigationEntries.Text(string.Join(' ', new[] { v.Summary, v.Summons, v.Officers, v.ProsecutorPresent, v.ProtocolReference }
            .Concat(v.Entries.SelectMany(e => new[] { e.Question, e.Answer }))
            .Where(x => !string.IsNullOrWhiteSpace(x))), SearchText);
}
