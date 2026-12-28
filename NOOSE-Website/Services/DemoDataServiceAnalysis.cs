using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Data.Entities.Usage;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Infrastructure.Audit;
using NOOSE_Website.Models.Dashboard;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Graph;
using NOOSE_Website.Models.Statistics;
using NOOSE_Website.Services.Usage;

namespace NOOSE_Website.Services;

/// <summary>Demo reads, edits, feature use, load times, report figures and a view of the net, so the analysis has something to draw.</summary>
public partial class DemoDataService
{
    private const int LogDays = 30;

    private static async Task<int> SeedAnalysisAsync(AppDbContext db, Dictionary<string, Person> people, Dictionary<string, Faction> factions, CancellationToken ct)
        => await SeedLogsAsync(db, people, factions, ct) + await SeedFeatureUseAsync(db, ct) + await SeedLoadTimesAsync(db, ct)
            + await SeedReportFiguresAsync(db, people, factions, ct) + await SeedNetViewAsync(db, factions, ct)
            + await SeedSearchesAsync(db, factions, ct) + await SeedConversationsAsync(db, people, factions, ct);

    /// <summary>Reports seeded as mere anchors get the figures of the demo records.</summary>
    private static async Task<int> SeedReportFiguresAsync(AppDbContext db, Dictionary<string, Person> people, Dictionary<string, Faction> factions, CancellationToken ct)
    {
        var bare = await db.SituationReports.Where(r => r.SnapshotJson == "{}").OrderByDescending(r => r.Year).ThenByDescending(r => r.Month).ToListAsync(ct);
        for (var i = 0; i < bare.Count; i++)
        {
            var month = new DateTime(bare[i].Year, bare[i].Month, 1);
            bare[i].SnapshotJson = JsonSerializer.Serialize(DemoReport(people.Values, factions.Values, month, i));
            bare[i].ReleasedSnapshotJson = JsonSerializer.Serialize(DemoReport(people.Values.Where(p => p.SecrecyLevel == DocumentClassification.None),
                factions.Values.Where(f => f.SecrecyLevel == DocumentClassification.None), month, i));
            bare[i].FinancingJson = JsonSerializer.Serialize(new FinancingReport(84000m - i * 9500m, 61000m - i * 8000m, 14 - i, 9 - i, 3,
                [new("Dienstwaffe", 6), new("Schutzweste", 4), new("Fahrzeugmiete", 2)],
                [new("Special Agent", 60000m, 41000m - i * 3000m), new("Section Chief", 90000m, 38000m), new("Trainee", 20000m, 22500m)]));
        }
        return bare.Count;
    }

    private static StatisticsReport DemoReport(IEnumerable<Person> people, IEnumerable<Faction> factions, DateTime month, int back)
    {
        var (persons, groups) = (people.ToList(), factions.ToList());
        List<DistributionSegment> Hazard(IEnumerable<int?> scores)
        {
            var levels = scores.CountBy(HazardLevelLogic.From).ToDictionary();
            return HazardLevelLogic.All.Select(l => new DistributionSegment(HazardLevelLogic.Name(l), levels.GetValueOrDefault(l))).ToList();
        }
        int[] measures = [3, 5, 2, 6, 4, 8, 7, 5, 9, 6, 11, 8];
        int[] entries = [1, 2, 2, 4, 3, 3, 6, 5, 4, 7, 5, 9];
        return new StatisticsReport(
            new DashboardMetrics(persons.Count - back, groups.Count + 6, 9 - back, 6, 4 + back, 5, 7 + 2 * back),
            ClassificationDisplay.All.Select(c => new DistributionSegment(ClassificationDisplay.Name(c), persons.Count(p => p.Classification == c))).ToList(),
            Hazard(persons.Select(p => p.ThreatScore)),
            LifeStatusDisplay.All.Select(s => new DistributionSegment(LifeStatusDisplay.Name(s), persons.Count(p => p.LifeStatus == s))).ToList(),
            Hazard(groups.Select(f => f.ThreatScore)),
            MeasureOutcomeDisplay.All.Select((o, i) => new DistributionSegment(MeasureOutcomeDisplay.Name(o), 11 - 3 * i)).ToList(),
            CaseStatusDisplay.All.Select((s, i) => new DistributionSegment(CaseStatusDisplay.Name(s), 5 - i)).ToList(),
            persons.Where(p => p.ThreatScore > 0).OrderByDescending(p => p.ThreatScore).Take(10)
                .Select(p => new StatisticsTopEntry(p.Name, p.CaseNumber, $"/personen/{p.Id}", p.ThreatScore ?? 0, HazardLevelLogic.From(p.ThreatScore))).ToList(),
            groups.Where(f => f.ThreatScore > 0).OrderByDescending(f => f.ThreatScore).Take(10)
                .Select(f => new StatisticsTopEntry(f.Name, f.CaseNumber, $"/fraktionen/{f.Id}", f.ThreatScore ?? 0, HazardLevelLogic.From(f.ThreatScore))).ToList(),
            Enumerable.Range(0, 12).Select(i => (Start: month.AddMonths(i - 11), At: (i + 12 - back) % 12))
                .Select(m => new StatisticsMonth(m.Start.Year, m.Start.Month, $"{m.Start:MM/yy}", measures[m.At], entries[m.At])).ToList());
    }

    /// <summary>One kept view of the net for the demo visitor, who may not store any.</summary>
    private static async Task<int> SeedNetViewAsync(AppDbContext db, Dictionary<string, Faction> factions, CancellationToken ct)
    {
        const string name = "Rund um die Grove Street";
        if (!factions.TryGetValue("Grove Street Families", out var faction)
            || await db.GraphCanvasLayouts.AnyAsync(g => g.AgentId == DemoIdentity.AgentId && g.Name == name, ct))
        {
            return 0;
        }
        db.GraphCanvasLayouts.Add(new GraphCanvasLayout
        {
            AgentId = DemoIdentity.AgentId,
            Name = name,
            LayoutJson = GraphViewPayload.Wrap("{}", new GraphViewState(Centrality: true, FocusMode: true, FocusType: nameof(Faction), FocusId: faction.Id,
                FocusName: faction.Name, Depth: 1)),
        });
        return 1;
    }

    private static async Task<int> SeedLogsAsync(AppDbContext db, Dictionary<string, Person> people, Dictionary<string, Faction> factions, CancellationToken ct)
    {
        var old = DateTime.UtcNow.AddDays(-2);
        if (await db.AccessLogs.AnyAsync(a => a.AgentId == Falke && a.Timestamp < old, ct))
        {
            return 0;
        }
        var records = people.Values.Where(p => p.SecrecyLevel == DocumentClassification.None).OrderBy(p => p.Name).Select(p => (Type: nameof(Person), p.Id))
            .Concat(factions.Values.Where(f => f.SecrecyLevel == DocumentClassification.None).OrderBy(f => f.Name).Select(f => (Type: nameof(Faction), f.Id)))
            .ToList();
        if (records.Count == 0)
        {
            return 0;
        }

        // reads per agent; the last one reads at night
        (string Id, string Name, int Reads, bool Night)[] readers =
        [
            (Falke, "Falke", 70, false), (Kranich, "Kranich", 54, false), (Habicht, "Habicht", 47, false), (Fuchs, "Fuchs", 41, false),
            (Eule, "Eule", 33, false), (Luchs, "Luchs", 24, false), (Specht, "Specht", 15, false), (Dachs, "Dachs", 26, true),
        ];
        var random = new Random(22);
        var today = DateTime.Today;
        var added = 0;
        foreach (var (id, name, reads, night) in readers)
        {
            for (var i = 0; i < reads; i++)
            {
                var hour = night ? random.Next(1, 5) : Math.Min(23, 13 + (random.Next(0, 6) + random.Next(0, 6)));
                var at = today.AddDays(-random.Next(2, LogDays - 1)).AddHours(hour).AddMinutes(random.Next(0, 60)).ToUniversalTime();
                var (type, record) = records[random.Next(records.Count)];
                db.AccessLogs.Add(new AccessLog { Timestamp = at, AgentId = id, AgentName = name, EntityType = type, EntityId = record });
                added++;
                // every third visit leaves a change
                if (night || i % 3 != 0)
                {
                    continue;
                }
                db.AuditLogs.Add(new AuditLog
                {
                    Timestamp = at.AddMinutes(4), AgentId = id, AgentName = name, EntityType = type, EntityId = record, Action = AuditAction.Modified,
                    ChangesJson = JsonSerializer.Serialize(new Dictionary<string, string?[]>
                    {
                        ["Description"] = ["Erste Erkenntnisse aus einer Observation.", "Erkenntnisse aus zwei Observationen, Umfeld ergänzt."],
                    }),
                });
                added++;
            }
        }
        return added;
    }

    private static async Task<int> SeedFeatureUseAsync(AppDbContext db, CancellationToken ct)
    {
        if (await db.UsageDays.AnyAsync(ct))
        {
            return 0;
        }
        var today = UsageCollector.DayOf(DateTime.UtcNow);
        var random = new Random(22);
        var added = 0;
        var features = UsageCatalog.All;
        for (var i = 0; i < features.Count; i++)
        {
            // some never, some by a lone agent
            var agents = (i % 5) switch { 0 => 9, 1 => 6, 2 => 4, 3 => 1, _ => 0 };
            for (var day = 1; agents > 0 && day <= 40; day += 2)
            {
                var present = Math.Max(1, agents - random.Next(0, 3));
                db.UsageDays.Add(new UsageDay { Day = today.AddDays(-day), Key = features[i].Key, Agents = present, Events = present * random.Next(2, 9) });
                added++;
            }
        }
        return added;
    }

    private static async Task<int> SeedLoadTimesAsync(AppDbContext db, CancellationToken ct)
    {
        if (await db.LoadTimeDays.AnyAsync(ct))
        {
            return 0;
        }
        (LoadTimeKind Kind, string Key, int Band, int Count)[] pages =
        [
            (LoadTimeKind.Page, "/dashboard", 5, 60), (LoadTimeKind.Page, "/personen", 6, 48), (LoadTimeKind.Page, "/personen/{Id}", 8, 41),
            (LoadTimeKind.Page, "/fraktionen", 5, 30), (LoadTimeKind.Page, "/vorgaenge", 4, 22), (LoadTimeKind.Page, "/kalender", 9, 17),
            (LoadTimeKind.Page, "/graph", 13, 9), (LoadTimeKind.Page, "/statistik", 11, 6),
            (LoadTimeKind.Section, "/personen/{Id}?tab=verlauf", 6, 19), (LoadTimeKind.Section, "/einstellungen?tab=system", 4, 12),
            (LoadTimeKind.FullLoad, "/dashboard", 14, 21), (LoadTimeKind.FullLoad, "/personen", 15, 8),
        ];
        var today = UsageCollector.DayOf(DateTime.UtcNow);
        var added = 0;
        foreach (var (kind, key, band, count) in pages)
        {
            // the newer build is a step faster
            foreach (var (build, from, step) in new[] { ("1.0.901", 24, 1), ("1.0.915", 10, 0) })
            {
                for (var day = from; day > from - 9; day -= 3)
                {
                    foreach (var spread in new[] { 0, 1 })
                    {
                        var at = Math.Min(band + step + spread, LoadTimeRules.Bands.Length - 1);
                        var middle = (LoadTimeRules.Bands[at] + LoadTimeRules.UpperOf(at)) / 2;
                        var times = Math.Max(1, count / (spread + 2));
                        db.LoadTimeDays.Add(new LoadTimeDay
                        {
                            Day = today.AddDays(-day), Kind = kind, Key = key, Build = build, Band = at, Count = times,
                            ReadyMsSum = (long)times * middle, FirstMsSum = (long)times * middle / 3, QueriesSum = times * (4 + at), DbMsSum = (long)times * middle / 4,
                        });
                        added++;
                    }
                }
            }
        }
        return added;
    }
}
