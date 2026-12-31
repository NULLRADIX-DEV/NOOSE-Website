using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Agents;
using NOOSE_Website.Data.Entities.Cases;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.People;

namespace NOOSE_Website.Services;

/// <summary>Demo records on every clearance level, a SAP list and a time-limited grant.</summary>
public partial class DemoDataService
{
    private const string SapCase = "Verdeckter Zugang zum Vinewood Syndikat";

    /// <summary>One person per level that no other demo person is on.</summary>
    private static readonly (string Name, DocumentClassification Level, Classification Classification, string Description)[] ClearancePeople =
    [
        ("Ronald Pike", DocumentClassification.Fap, Classification.ReviewCase,
            "Kurierfahrer mit wechselnden Auftraggebern. Die Akte ist im ganzen FIB lesbar, aber nie für Partnerbehörden."),
        ("Viktor Harlan", DocumentClassification.Tru, Classification.SuspicionCase,
            "Früherer Sprengmeister, gilt als bewaffnet. Das HRT bereitet den Zugriff vor."),
        ("Bernice Colt", DocumentClassification.Hrb, Classification.ReviewCase,
            "Bewarb sich mit gefälschten Zeugnissen. Die Administration Division prüft die Herkunft der Unterlagen."),
        ("Marlon Sykes", DocumentClassification.Sap, Classification.SuspicionCase,
            "Vertrauensperson im Umfeld des Vinewood Syndikats. Nur die Agenten auf der SAP-Liste kennen die Akte."),
        ("Olga Renner", DocumentClassification.DepartmentDoa, Classification.ReviewCase,
            "Betreibt einen Schlüsseldienst in Mirror Park. Interne Vorprüfung der DOA."),
        ("Desmond Clay", DocumentClassification.DepartmentGiu, Classification.SuspicionCase,
            "Vermittelt zwischen mehreren Straßenbanden. Interne Lageakte der GIU."),
        ("Irina Sokolowa", DocumentClassification.DepartmentCiu, Classification.SuspicionCase,
            "Kontaktperson einer ausländischen Handelsvertretung. Interne Lageakte der CIU."),
    ];

    private async Task<int> SeedClearancesAsync(AppDbContext db, Dictionary<string, Person> people, DemoRecords records,
        List<Restamp> restamps, CancellationToken ct)
    {
        var added = 0;
        foreach (var spec in ClearancePeople)
        {
            if (people.ContainsKey(spec.Name))
            {
                continue;
            }
            var person = new Person
            {
                CaseNumber = await caseNumbers.NextAsync(db, "P", ct),
                Name = spec.Name,
                Description = spec.Description,
                Look = PersonLook.Stored(DemoDataSeed.Looks.GetValueOrDefault(spec.Name)),
                Classification = spec.Classification,
                SecrecyLevel = spec.Level,
            };
            db.People.Add(person);
            people[spec.Name] = person;
            restamps.Add(new Restamp(typeof(Person), person.Id, DateTime.UtcNow.AddDays(-16), Greif));
            added++;
            if (spec.Level == DocumentClassification.Sap)
            {
                added += AddSapList(db, nameof(Person), person.Id, Marder, Eule);
            }
        }

        if (!records.Cases.ContainsKey(SapCase))
        {
            var item = new Case
            {
                CaseNumber = await caseNumbers.NextAsync(db, "V", ct),
                Title = SapCase,
                Type = "Verdeckte Ermittlung",
                Status = CaseStatus.InProcessing,
                Classification = Classification.SuspicionCase,
                SecrecyLevel = DocumentClassification.Sap,
                Description = "Eine Vertrauensperson soll an die Buchhaltung des Vinewood Syndikats herankommen.",
                Summary = "Der erste Kontakt steht. Die Akte ist nur für die Agenten auf der SAP-Liste und das Board sichtbar.",
            };
            item.Agents.Add(new CaseAgent { AgentId = Habicht, IsCaseLead = true });
            db.Cases.Add(item);
            records.Cases[SapCase] = item;
            restamps.Add(new Restamp(typeof(Case), item.Id, DateTime.UtcNow.AddDays(-14), Greif));
            added += 2 + AddSapList(db, nameof(Case), item.Id, Habicht, Eule);
        }

        // keep ended one
        if (!await db.AgentClearanceGrants.IgnoreQueryFilters().AnyAsync(g => g.AgentId == Habicht, ct))
        {
            db.AgentClearanceGrants.Add(new AgentClearanceGrant
            {
                AgentId = Habicht,
                Program = ClearanceProgram.Rap,
                GrantedById = Wolf,
                GrantedAt = DateTime.UtcNow,
                ValidUntil = DateTime.UtcNow.AddDays(7),
                Reason = "Unterstützt das HRT bei der Einsatzlage am Containerhafen.",
            });
            added++;
        }
        return added;
    }

    private static int AddSapList(AppDbContext db, string entityType, string entityId, params string[] agentIds)
    {
        db.SapGrants.AddRange(agentIds.Select(id => new SapGrant
        {
            EntityType = entityType, EntityId = entityId, AgentId = id, GrantedById = Greif, GrantedAt = DateTime.UtcNow,
        }));
        return agentIds.Length;
    }
}
