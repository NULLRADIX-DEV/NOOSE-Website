using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities;
using NOOSE_Website.Data.Entities.Announcements;
using NOOSE_Website.Data.Entities.Appointments;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.Jobs;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Data.Entities.Public;
using NOOSE_Website.Data.Entities.Requests;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Services;

/// <summary>Demo rows of the leadership pages: every kind of waiting request, special accounts and a filled bin.</summary>
public partial class DemoDataService
{
    /// <summary>Create the accounts outside the transaction.</summary>
    private async Task<int> EnsureLeadAccountsAsync()
    {
        var now = DateTime.UtcNow;
        Agent[] accounts =
        [
            new() { Id = "demo-agent-marlin", DiscordUsername = "marlin.ls", Status = AgentStatus.Pending, RegisteredAt = now.AddHours(-9) },
            new()
            {
                Id = "demo-agent-uhu", DiscordUsername = "uhu", Codename = "Uhu", Status = AgentStatus.Active, IsTeamLead = true,
                RegisteredAt = now.AddDays(-350), ReleasedAt = now.AddDays(-349), ReleasedById = DemoIdentity.AgentId,
            },
            new()
            {
                Id = "demo-agent-kraehe", DiscordUsername = "kraehe", Codename = "Krähe", RealName = "Milan Verhoeven", Status = AgentStatus.Blocked,
                Rank = Rank.Trainee, Division = Division.Id, RegisteredAt = now.AddDays(-60), ReleasedAt = now.AddDays(-59),
                ReleasedById = DemoIdentity.AgentId, BlockedReason = "Zugang an Dritte weitergegeben, das Gespräch steht noch aus.",
            },
        ];
        var added = 0;
        foreach (var account in accounts)
        {
            if (await userManager.FindByIdAsync(account.Id) is not null)
            {
                continue;
            }
            account.UserName = account.DiscordId = account.Id;
            var result = await userManager.CreateAsync(account);
            if (!result.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Demo-Konto {account.Id} konnte nicht angelegt werden: " + string.Join("; ", result.Errors.Select(e => e.Description)));
            }
            added++;
        }
        return added;
    }

    /// <summary>Seed the requests nobody has decided yet.</summary>
    private async Task<int> SeedWaitingAsync(
        AppDbContext db, Dictionary<string, Person> people, List<SeededNotice> notices, List<Restamp> restamps, CancellationToken ct)
    {
        var added = 0;
        var now = DateTime.UtcNow;
        if (await db.Users.FirstOrDefaultAsync(a => a.Id == Wolf && a.NameChangeRequestedAt == null && a.Codename == "Wolf", ct) is { } wolf)
        {
            (wolf.PendingCodename, wolf.PendingRealName, wolf.PendingBadgeNumber) = ("Steppenwolf", wolf.RealName, wolf.BadgeNumber);
            wolf.NameChangeRequestedAt = now.AddHours(-20);
            added++;
        }

        var open = await db.Requests.IgnoreQueryFilters().Where(r => r.Type != RequestType.Upgrade).Select(r => r.Type).ToListAsync(ct);
        void Add(Request request, string by, int daysAgo)
        {
            request.RequesterName ??= CodenameOf(by);
            db.Requests.Add(request);
            restamps.Add(new Restamp(typeof(Request), request.Id, now.AddDays(-daysAgo), by));
            added++;
        }

        // a person nobody searches for yet
        var searched = notices.Select(n => n.Person.Id).ToHashSet();
        if (!open.Contains(RequestType.Veroeffentlichung)
            && people.Values.Where(p => !searched.Contains(p.Id) && p.SecrecyLevel == DocumentClassification.None).MinBy(p => p.Name, StringComparer.Ordinal) is { } person)
        {
            var notice = new OeffentlicheFahndung
            {
                CaseNumber = await caseNumbers.NextAsync(db, WantedPrefix, ct),
                Kind = PublicWantedKind.Fahndung,
                Status = PublicWantedStatus.Beantragt,
                PersonId = person.Id,
                DisplayName = person.Name,
                ChargeHtml = Paragraph("Verdacht auf Hehlerei und Beihilfe zum Waffenhandel."),
                LastArea = "La Mesa",
            };
            db.OeffentlicheFahndungen.Add(notice);
            Add(new Request
            {
                Type = RequestType.Veroeffentlichung, TargetType = nameof(Person), TargetId = person.Id,
                TargetDesignation = $"{person.Name} ({person.CaseNumber})", TargetClassification = person.Classification,
                Justification = "Seit zwei Wochen untergetaucht. Ohne Hinweise aus der Bevölkerung kommen wir nicht weiter.", PublicationWantedId = notice.Id,
            }, Habicht, 2);
        }
        if (!open.Contains(RequestType.Kopfgeld) && notices.FirstOrDefault(n => n.Status == PublicWantedStatus.Veroeffentlicht) is { } wanted)
        {
            var share = new FahndungKopfgeldAnteil
            {
                WantedId = wanted.Notice.Id, Origin = BountyOrigin.NooseKasse, Amount = 25_000m, Account = KassenKonto.Schwarzgeld,
                Status = BountyShareStatus.Beantragt, Timestamp = now.AddDays(-1),
            };
            db.FahndungKopfgeldAnteile.Add(share);
            Add(new Request
            {
                Type = RequestType.Kopfgeld, TargetType = nameof(Person), TargetId = wanted.Person.Id,
                TargetDesignation = $"{wanted.Person.Name} ({wanted.Person.CaseNumber})", TargetClassification = wanted.Person.Classification,
                Justification = "Die letzten Hinweise kamen, als die Summe stieg.", BountyShareId = share.Id,
            }, Luchs, 1);
        }
        if (!open.Contains(RequestType.PartnerFreigabe) && people.GetValueOrDefault("Lamar Davis") is { } shared)
        {
            Add(new Request
            {
                Type = RequestType.PartnerFreigabe, TargetType = nameof(Person), TargetId = shared.Id, TargetDesignation = shared.Name,
                FreigabeAgency = PartnerAgency.LSPD, FreigabeIncludesChildren = true, FreigabeValidUntil = now.AddDays(30),
                Justification = "Das LSPD führt ein eigenes Verfahren gegen ihn, wir wollen beide zusammenlegen.",
            }, Marder, 2);
        }
        if (!open.Contains(RequestType.PartnerAnfrage))
        {
            Add(new Request
            {
                Type = RequestType.PartnerAnfrage, TargetType = PartnerShareService.InquiryTarget, TargetId = string.Empty,
                TargetDesignation = "Fahrer des schwarzen Pick-ups vom Hafen", FreigabeAgency = PartnerAgency.LSPD,
                FreigabePartnerAgentId = "demo-partner-kiebitz", Justification = "Er taucht in drei unserer Unfallberichte auf.",
                RequesterName = "Kiebitz",
            }, "demo-partner-kiebitz", 1);
        }
        return added;
    }

    /// <summary>Seed deleted records of several kinds, days and agents.</summary>
    private async Task<int> SeedBinAsync(AppDbContext db, List<Restamp> restamps, CancellationToken ct)
    {
        const string marker = "Funkgeräte neu ausgeben";
        if (await db.Jobs.IgnoreQueryFilters().AnyAsync(j => j.Title == marker, ct))
        {
            return 0;
        }
        var now = DateTime.UtcNow;
        var added = 0;
        T Deleted<T>(T row, string id, string by, double daysAgo) where T : class, Models.Abstractions.ISoftDelete
        {
            (row.IsDeleted, row.DeletedAt, row.DeletedById) = (true, now.AddDays(-daysAgo), by);
            restamps.Add(new Restamp(typeof(T), id, now.AddDays(-daysAgo - 6), by));
            added++;
            return row;
        }

        foreach (var (title, by, daysAgo) in new[] { (marker, Luchs, 0.1), ("Alte Lagekarte abhängen", DemoIdentity.AgentId, 1.2), ("Schlüsselliste prüfen", Falke, 9) })
        {
            var job = new Job { CaseNumber = await caseNumbers.NextAsync(db, "A", ct), Title = title, Status = JobStatus.Open, Priority = JobPriority.Normal };
            db.Jobs.Add(Deleted(job, job.Id, by, daysAgo));
        }
        var person = new Person
        {
            CaseNumber = await caseNumbers.NextAsync(db, "P", ct), Name = "Mara Lindholm", Description = "Doppelt angelegt, die Akte besteht schon.",
            CreatedById = DemoIdentity.AgentId,
        };
        db.People.Add(Deleted(person, person.Id, Falke, 0.3));
        var faction = new Faction { CaseNumber = await caseNumbers.NextAsync(db, "F", ct), Name = "Nordkai Logistik", Description = "War nur eine Tarnfirma.", CreatedById = DemoIdentity.AgentId };
        db.Factions.Add(Deleted(faction, faction.Id, Greif, 1.4));
        var announcement = new Announcement { CaseNumber = await caseNumbers.NextAsync(db, "N", ct), Title = "Grillabend auf dem Dach", Content = Paragraph("Fällt wegen Sturm aus.") };
        db.Announcements.Add(Deleted(announcement, announcement.Id, Kranich, 4));
        var appointment = new Appointment { CaseNumber = await caseNumbers.NextAsync(db, "TM", ct), Title = "Übung am Schießstand", Start = now.AddDays(3) };
        db.Appointments.Add(Deleted(appointment, appointment.Id, DemoIdentity.AgentId, 15));
        return added;
    }
}
