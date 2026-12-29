using NOOSE_Website.Models.CounterIntel;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Analysis;

/// <summary>Which findings show: all, the new ones or those of one level.</summary>
public sealed record FlagFilter(bool Fresh = false, CounterIntelSeverity? Grade = null);

/// <summary>One finding with whether the viewer sees it for the first time.</summary>
public sealed record FlagRow(InsiderFlag Flag, bool Fresh, int Place);

/// <summary>What the pages of the counter-intelligence say; every figure comes from its guarded services.</summary>
public static class CounterIntelInsights
{
    public static readonly IReadOnlyList<FilterPreset<FlagFilter>> FlagPresets =
    [
        new("alle", "Alle", new()),
        new("neu", "Neu für dich", new(true)),
        .. CounterIntelSeverityDisplay.All.Reverse().Select(s => new FilterPreset<FlagFilter>($"{s}", CounterIntelSeverityDisplay.Name(s), new(Grade: s))),
    ];

    public static InsightView Situation(CounterIntelOverview overview, CounterIntelHeatmap heatmap, IReadOnlyList<InsiderFlag> flags)
        => new("Benimmt sich jemand auffällig?", [Swarm(overview, flags), Hours(heatmap, overview.WindowDays)]);

    private static InsightTopic Swarm(CounterIntelOverview overview, IReadOnlyList<InsiderFlag> flags)
    {
        var rules = flags.Select(f => f.Rule).Distinct().Count();
        var agents = flags.Select(f => f.AgentId).Distinct().Count();
        var note = $"Gezählt werden die Zugriffe der letzten {overview.WindowDays} Tage, ohne die Aufsicht und das System.";
        var way = ("Regeln ansehen", AnalysisPages.Address(AnalysisPages.Evidence, AnalysisPages.Rules));
        if (overview.DistinctAgents == 0 && flags.Count == 0)
        {
            return Insight.Nothing("lage", "Lage", $"In den letzten {overview.WindowDays} Tagen hat niemand eine Akte geöffnet.") with { Note = note, Way = way };
        }
        var night = overview.TotalAccesses == 0 ? 0 : (double)overview.OffHoursAccesses / overview.TotalAccesses;
        IReadOnlyList<InsightRow> rows =
        [
            new(NumberWords.Digits(flags.Count), "Auffälligkeiten", flags.Count == 0 ? "alles ruhig" : rules == 1 ? "aus einer Regel" : $"aus {NumberWords.Of(rules)} Regeln",
                AnalysisPages.Address(AnalysisPages.Evidence, AnalysisPages.Flags), new PreviewView("Wer aus dem Schwarm ausbricht, hat eine Regel ausgelöst.", null, []), flags.Count > 0),
            new(NumberWords.Digits(overview.DistinctAgents), "Aktive Agenten", null, AnalysisPages.Address(AnalysisPages.Evidence, AnalysisPages.Profile),
                new PreviewView("Agenten mit mindestens einem Zugriff.", null, [])),
            new(NumberWords.Digits(overview.TotalAccesses), "Zugriffe", null, AnalysisPages.Address(AnalysisPages.Evidence, AnalysisPages.Accesses),
                new PreviewView("So oft wurde eine Akte geöffnet.", null, [])),
            new(NumberWords.Digits(overview.DistinctRecords), "Geöffnete Akten", Preview: new PreviewView("Verschiedene Akten, die jemand geöffnet hat.", null, [])),
            new(NumberWords.Digits(overview.OffHoursAccesses), "Außerhalb der Dienstzeit", NumberWords.Share(overview.OffHoursAccesses, overview.TotalAccesses),
                Preview: new PreviewView("Zugriffe zwischen 22 und 6 Uhr.", null, [])),
        ];
        int[] parts = [4, 1, 0, 2, 3];
        var only = Math.Max(agents, overview.DistinctAgents) == 1;
        return Insight.Whole("lage", "Lage",
            only ? $"Der einzige aktive Agent fällt {(agents == 1 ? null : "nicht ")}auf."
                : flags.Count == 0
                ? $"Keiner von {NumberWords.Count(overview.DistinctAgents, "einem aktiven Agenten", "aktiven Agenten")} fällt auf."
                : $"{NumberWords.Part(agents, Math.Max(agents, overview.DistinctAgents), "aktiven Agenten", "einer")} {NumberWords.Verb(agents, "fällt", "fallen")} auf.",
            rows, current => AnalysisScenes.Outbreak(overview.DistinctAgents, agents, night, current < 0 ? -1 : parts[current])) with
        {
            Note = note, Way = way,
        };
    }

    private static InsightTopic Hours(CounterIntelHeatmap heatmap, int days)
    {
        if (heatmap.Agents.Count == 0 || heatmap.MaxCount == 0)
        {
            return Insight.Nothing("uhrzeiten", "Uhrzeiten", $"In den letzten {days} Tagen hat niemand eine Akte geöffnet.");
        }
        var top = heatmap.Agents.SelectMany(a => a.Hours.Select((n, hour) => (a.AgentName, Hour: hour, Count: n))).MaxBy(x => x.Count);
        var least = heatmap.Agents.MinBy(a => a.Hours.Sum())!;
        var ends = new SceneEnds($"am meisten: {NumberWords.Digits(top.Count)}, {top.Hour} Uhr", $"am wenigsten: {NumberWords.Digits(least.Hours.Sum())}");
        return Insight.Paged("uhrzeiten", "Uhrzeiten",
            heatmap.Agents.Count == 1 ? $"Am meisten liest {top.AgentName} gegen {top.Hour} Uhr." : $"Am meisten liest {top.AgentName} gegen {top.Hour} Uhr, am wenigsten {least.AgentName}.", heatmap.Agents,
            a => new InsightRow(NumberWords.Digits(a.Hours.Sum()), a.AgentName, $"meist um {a.Hours.ToList().IndexOf(a.Hours.Max())} Uhr", ProfileAddress(a.AgentId),
                new PreviewView(string.Join(", ", a.Hours.Select((n, hour) => (Count: n, Hour: hour)).Where(x => x.Count > 0).Select(x => $"{x.Hour} Uhr: {NumberWords.Digits(x.Count)}")), null, [])),
            (page, current, from) => AnalysisScenes.Windows(page.Select(a => a.AgentName).ToList(), page.Select(a => a.Hours).ToList(), current, true, from, ends)) with
        {
            Preview = new PreviewView("Jede Säule ist ein Agent, von oben nach unten die Stunden. Je breiter und heller, desto mehr Zugriffe.", null, []),
        };
    }

    public static string ProfileAddress(string agentId) => AnalysisPages.Address(AnalysisPages.Evidence, AnalysisPages.Profile, ("agent", agentId));

    /// <summary>The agents to choose from; nothing but their names is known here.</summary>
    public static InsightList Agents(IReadOnlyList<AgentOption> agents)
        => new("Welchen Agenten schaust du dir an?", "Alle Agenten", "Agent", agents
            .Select(a => new RowView(a.Id, ProfileAddress(a.Id), a.Name, null, "Was liest dieser Agent?", null, null, false, null, AnalysisScenes.Print([new ScenePart(a.Name, 1)], 0),
                new PreviewView($"Zeigt, was {a.Name} öffnet und wann.", null, []))).ToList());

    /// <summary>One agent's habits; without a profile the agent opened nothing.</summary>
    public static InsightView Agent(AgentAccessProfile? profile, string name)
    {
        if (profile is null || profile.Total == 0)
        {
            return new($"Was liest {name}?", [Insight.Nothing("akten", "Aktenarten", $"{name} hat in dieser Zeit keine Akte geöffnet.")]);
        }
        var kinds = profile.ByType.OrderByDescending(t => t.Count).ToList();
        var habits = kinds.Select(t => new ScenePart(AuditEntityDisplay.Label(t.EntityType), t.Count)).ToList();
        var broken = (double)profile.OffHours / profile.Total;
        var preview = new PreviewView("Jede Rille steht für Zugriffe. Wo der Abdruck aufbricht, wurde außerhalb der Dienstzeit gelesen.", null,
        [
            ("Zugriffe", NumberWords.Digits(profile.Total)), ("Verschiedene Akten", NumberWords.Digits(profile.DistinctRecords)),
            ("Außerhalb der Dienstzeit", $"{NumberWords.Digits(profile.OffHours)}, {NumberWords.Share(profile.OffHours, profile.Total)}"),
        ]);
        var breadth = NumberWords.Count(profile.DistinctRecords, "eine Akte", "verschiedene Akten");
        var late = profile.OffHours switch { 0 => "keiner", 1 => "einer", _ => NumberWords.Of(profile.OffHours) };
        var sentence = $"{(profile.Total == 1 ? "Ein Zugriff" : $"{NumberWords.Digits(profile.Total)} Zugriffe")} auf {breadth}, {late} davon außerhalb der Dienstzeit.";
        var kindsTopic = Insight.Whole("akten", "Aktenarten", sentence,
            habits.Select(h => new InsightRow(NumberWords.Digits(h.Count), h.Name, NumberWords.Share(h.Count, profile.Total))).ToList(),
            current => AnalysisScenes.Print(habits, broken, current)) with { Preview = preview };
        if (profile.Recent.Count == 0)
        {
            return new($"Was liest {profile.AgentName}?", [kindsTopic]);
        }
        return new($"Was liest {profile.AgentName}?",
        [
            kindsTopic,
            Insight.Whole("zuletzt", "Zuletzt", $"Zuletzt geöffnet am {profile.Recent[0].WhenLocal:dd.MM.yyyy} um {profile.Recent[0].WhenLocal:HH:mm} Uhr.",
                profile.Recent.Select(r => new InsightRow($"{r.WhenLocal:HH:mm}", AuditEntityDisplay.Label(r.EntityType), $"{r.WhenLocal:dd.MM.yyyy}", r.Href)).ToList(),
                current => AnalysisScenes.Print(habits, broken, current < 0 ? -1 : kinds.FindIndex(k => k.EntityType == profile.Recent[current].EntityType))) with
            {
                Preview = preview,
            },
        ]);
    }

    public static bool Matches(FlagRow row, FlagFilter filter, string? word)
        => (!filter.Fresh || row.Fresh) && (filter.Grade is null || row.Flag.Grade == filter.Grade)
            && (string.IsNullOrWhiteSpace(word) || new[] { row.Flag.AgentName, row.Flag.Rule, row.Flag.Detail }.Any(t => t.Contains(word.Trim(), StringComparison.CurrentCultureIgnoreCase)));

    /// <summary>Worst rule first, the hits of a rule together.</summary>
    public static IReadOnlyList<FlagRow> Ordered(IReadOnlyList<InsiderFlag> flags, Func<InsiderFlag, bool> fresh)
        => flags.GroupBy(f => f.Rule).OrderByDescending(g => g.First().Grade).SelectMany(g => g)
            .Select((f, i) => new FlagRow(f, fresh(f), i)).ToList();

    public static RowView View(FlagRow row, string own)
    {
        var flag = row.Flag;
        return new RowView($"{row.Place}:{flag.RuleId}:{flag.AgentId}", string.IsNullOrWhiteSpace(flag.Href) ? own : flag.Href, flag.AgentName, row.Fresh ? "Neu" : null, flag.Detail,
            new LevelView(CounterIntelSeverityDisplay.Name(flag.Grade), (int)flag.Grade + 1, Urgent: flag.Grade == CounterIntelSeverity.Critical), null, false, flag.Rule,
            AnalysisScenes.Against((int)flag.Grade, row.Place), new PreviewView(flag.Detail, row.Fresh ? "Neu seit deinem letzten Blick" : null, [("Regel", flag.Rule), ("Schwere", CounterIntelSeverityDisplay.Name(flag.Grade))]));
    }

    public static InsightView Rules(IReadOnlyList<CounterIntelRuleView> rules, IReadOnlyDictionary<string, int> hits, IReadOnlyList<string?> descriptions)
    {
        const string question = "Wann schlägt es an?";
        const string note = "Eine Regel schlägt an, sobald ein Agent ihre Schwelle erreicht. Mit Glocke meldet sie neue Treffer der Führung, nie dem, um den es geht.";
        if (rules.Count == 0)
        {
            return new(question, [Insight.Nothing("regeln", "Regeln", "Es gibt keine Regel, also fällt auch niemand auf.") with { Note = "Mit „Standard-Regeln“ kommen die mitgelieferten Muster zurück." }]);
        }
        var active = rules.Count(r => r.IsActive);
        var struck = rules.Count(r => r.IsActive && hits.GetValueOrDefault(r.Id) > 0);
        var items = rules.Select((r, i) => (Rule: r, Hits: r.IsActive ? hits.GetValueOrDefault(r.Id) : 0, About: descriptions[i])).ToList();
        return new(question,
        [
            Insight.Paged("regeln", "Regeln",
                active == 0 ? "Gerade ist keine Regel eingeschaltet."
                    : active == 1 ? $"Die eine eingeschaltete Regel hat {(struck == 0 ? "nicht " : null)}angeschlagen."
                    : $"{NumberWords.Part(struck, active, "Regeln")} {NumberWords.Verb(struck, "hat", "haben")} angeschlagen.",
                items,
                x => new InsightRow(x.Rule.IsActive ? NumberWords.Digits(x.Hits) : "aus", x.Rule.Name, CounterIntelSeverityDisplay.Name(x.Rule.Severity),
                    Preview: new PreviewView(string.IsNullOrWhiteSpace(x.About) ? Conditions(x.Rule.Definition) : x.About,
                        x.Rule.Notify ? null : "Meldet sich nicht in der Glocke",
                        [("Treffer", x.Rule.IsActive ? NumberWords.Digits(x.Hits) : "ausgeschaltet"), ("Schwere", CounterIntelSeverityDisplay.Name(x.Rule.Severity))],
                        string.IsNullOrWhiteSpace(x.About) ? null : Conditions(x.Rule.Definition)), Urgent: x.Hits > 0 && x.Rule.Severity == CounterIntelSeverity.Critical),
                (page, current, from) => AnalysisScenes.Wires(page.Select(x => (x.Rule.IsActive, x.Hits)).ToList(), current, from)) with
            {
                Note = note,
                Preview = new PreviewView("Jeder Draht ist eine Regel. Was zittert, hat angeschlagen, was durchhängt, ist aus.", null, []),
            },
        ]);
    }

    /// <summary>The conditions of a rule in one plain sentence.</summary>
    public static string Conditions(CounterIntelRuleDefinition definition)
        => $"{CounterIntelRuleDisplay.Summary(definition).Replace(" · ", ", ", StringComparison.Ordinal).Replace("≥", "ab", StringComparison.Ordinal)}.";
}
