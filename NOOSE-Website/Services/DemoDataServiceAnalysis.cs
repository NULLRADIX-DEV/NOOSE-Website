using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Data.Entities.Usage;
using NOOSE_Website.Infrastructure.Audit;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services.Usage;

namespace NOOSE_Website.Services;

/// <summary>Demo reads, edits, feature use and load times, so statistics and evidence log have something to draw.</summary>
public partial class DemoDataService
{
    private const int LogDays = 30;

    private static async Task<int> SeedAnalysisAsync(AppDbContext db, Dictionary<string, Person> people, Dictionary<string, Faction> factions, CancellationToken ct)
        => await SeedLogsAsync(db, people, factions, ct) + await SeedFeatureUseAsync(db, ct) + await SeedLoadTimesAsync(db, ct);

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
