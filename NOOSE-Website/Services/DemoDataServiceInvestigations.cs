using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Cases;
using NOOSE_Website.Data.Entities.Investigations;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Data.Entities.Warrants;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Services;

/// <summary>One investigation with something in every section, and one infiltration.</summary>
public partial class DemoDataService
{
    private const string ShownInvestigation = "Überfall auf das Zolllager";
    private const string ShownInfiltration = "Zugang zum Vinewood Syndikat";

    private async Task<int> SeedInvestigationsAsync(AppDbContext db, Dictionary<string, Person> people, DemoRecords records,
        CancellationToken ct)
    {
        if (await db.Investigations.IgnoreQueryFilters().AnyAsync(i => i.Title == ShownInvestigation, ct))
        {
            return 0;
        }
        var taskforce = records.Taskforces.GetValueOrDefault(TaskforceHarbour);
        var file = new Investigation
        {
            CaseNumber = await caseNumbers.NextAsync(db, InvestigationService.CaseNumberPrefix, ct),
            Title = ShownInvestigation,
            TaskforceId = taskforce?.Id,
            Status = InvestigationStatus.Investigating,
            SidCaseNumber = "IR-9-2026-014",
            FiveNetCaseNumber = "DOC-72764",
            OpenedAt = DateTime.UtcNow.Date.AddDays(-19),
            NarrativeHtml = "<p>Vier Maskierte drangen in der Nacht in das Zolllager am Containerhafen ein.</p>"
                + "<p>Zwei Beamte wurden verletzt, die beschlagnahmte Ladung fehlt seitdem.</p>",
        };
        db.Investigations.Add(file);
        db.InvestigationParticipants.Add(new InvestigationParticipant
        {
            InvestigationId = file.Id, AgentId = DemoIdentity.AgentId, Role = InvestigationRole.Lead,
        });
        db.InvestigationParticipants.Add(new InvestigationParticipant
        {
            InvestigationId = file.Id, AgentId = Colleague("Habicht"), Role = InvestigationRole.Investigator,
        });
        var added = 3;

        (string Paragraph, string Book, string Description, InvestigationChargeCheck Check)[] charges =
        [
            ("§ 250", "StGB", "Schwerer Raub", InvestigationChargeCheck.Applies),
            ("§ 224", "StGB", "Gefährliche Körperverletzung", InvestigationChargeCheck.Open),
        ];
        var order = 0;
        foreach (var charge in charges)
        {
            db.InvestigationCharges.Add(new InvestigationCharge
            {
                InvestigationId = file.Id, Paragraph = charge.Paragraph, LawBook = charge.Book, Description = charge.Description,
                Check = charge.Check, SortOrder = ++order,
            });
            added++;
        }

        var accused = new InvestigationPerson
        {
            InvestigationId = file.Id, Name = "Ricardo Mendez", PersonId = people.GetValueOrDefault("Ricardo Mendez")?.Id,
            Role = "Beschuldigter", Status = InvestigationPersonStatus.Cautioned,
        };
        var witness = new InvestigationPerson
        {
            InvestigationId = file.Id, Name = "Rosa Delgado", Role = "Zeuge", Phone = "555-0148",
            Status = InvestigationPersonStatus.StatementTaken, Note = "Hat den Fluchtwagen von der Rampe aus gesehen.",
        };
        var officer = new InvestigationPerson
        {
            InvestigationId = file.Id, Name = "Officer Grant", Role = "Geschädigter", Status = InvestigationPersonStatus.Contacted,
        };
        db.InvestigationPeople.AddRange(accused, witness, officer);
        added += 3;

        (string Name, string? Owner, InvestigationEvidenceStatus Status, string Description)[] evidence =
        [
            ("Aufzeichnung der Zufahrtskamera", "Hafenverwaltung", InvestigationEvidenceStatus.Analysed, "Ein dunkler Transporter um 21:14 Uhr."),
            ("Aufgebrochenes Torschloss", null, InvestigationEvidenceStatus.UnderAnalysis, "Werkzeugspuren am Riegel."),
            ("Handschuh mit Anhaftungen", null, InvestigationEvidenceStatus.Secured, "Gefunden an der Rampe 3."),
        ];
        var number = 0;
        foreach (var item in evidence)
        {
            db.InvestigationEvidence.Add(new InvestigationEvidence
            {
                InvestigationId = file.Id, Number = ++number, Name = item.Name, Owner = item.Owner, Status = item.Status,
                Description = item.Description, Officer = "Habicht", SecuredAt = DateTime.UtcNow.Date.AddDays(-18).AddHours(9), HasTime = true,
            });
            added++;
        }

        var interrogation = new InvestigationInterrogation
        {
            InvestigationId = file.Id, InvestigationPersonId = witness.Id, Name = witness.Name, Role = witness.Role,
            Summons = "Telefonisch", HeldAt = DateTime.UtcNow.Date.AddDays(-12).AddHours(14), Officers = "Habicht",
            Summary = "Erkennt einen Transporter ohne Kennzeichen wieder.", Usable = true,
        };
        interrogation.Entries.Add(new InvestigationInterrogationEntry
        {
            SortOrder = 1, Question = "Wo standen Sie?", Answer = "Oben an der Rampe, beim Rauchen.",
        });
        interrogation.Entries.Add(new InvestigationInterrogationEntry
        {
            SortOrder = 2, Question = "Was haben Sie gesehen?", Answer = "Vier Leute, einer hat gehinkt.",
        });
        (string Question, string Answer)[] further =
        [
            ("Haben Sie jemanden erkannt?", "Nein. Sie trugen alle dunkle Jacken und hatten die Kapuzen auf."),
            ("Wie lange waren sie im Lager?", "Zehn Minuten, vielleicht zwölf. Danach ging alles sehr schnell."),
            ("Können Sie den Wagen beschreiben?", "Ein weißer Transporter ohne Kennzeichen. Hinten rechts war eine Beule."),
            ("Würden Sie eine der Stimmen wiedererkennen?", "Eine ja. Tief und heiser, der hat die anderen angetrieben."),
        ];
        for (var i = 0; i < further.Length; i++)
        {
            interrogation.Entries.Add(new InvestigationInterrogationEntry
            {
                SortOrder = i + 3, Question = further[i].Question, Answer = further[i].Answer,
            });
        }
        db.InvestigationInterrogations.Add(interrogation);
        db.InvestigationInterrogations.Add(new InvestigationInterrogation
        {
            InvestigationId = file.Id, InvestigationPersonId = accused.Id, Name = accused.Name, Role = accused.Role,
            HeldAt = DateTime.UtcNow.Date.AddDays(-6).AddHours(10), Officers = "Habicht", Summary = "Schweigt zur Sache.", Usable = false,
        });
        added += 4;

        (string Text, bool Done, int Due)[] tasks =
        [
            ("Funkzellendaten auswerten", false, -3),
            ("Halter des Transporters ermitteln", false, 5),
            ("Verletzte Beamte befragen", true, -10),
        ];
        order = 0;
        foreach (var task in tasks)
        {
            db.InvestigationTasks.Add(new InvestigationTask
            {
                InvestigationId = file.Id, Text = task.Text, Done = task.Done, SortOrder = ++order,
                DoneAt = task.Done ? DateTime.UtcNow.AddDays(-9) : null, AssigneeId = DemoIdentity.AgentId,
                DueAt = DateTime.UtcNow.Date.AddDays(task.Due),
            });
            added++;
        }

        db.InvestigationNotes.Add(new InvestigationNote
        {
            InvestigationId = file.Id, AuthorName = "Habicht", Text = "Die Hafenverwaltung gibt das zweite Band erst am Montag heraus.",
        });
        added++;

        if (records.Cases.TryGetValue(CaseHarbour, out var harbour))
        {
            db.InvestigationLinks.Add(new InvestigationLink
            {
                InvestigationId = file.Id, RecordType = nameof(Case), RecordId = harbour.Id, Label = "Selber Umschlagplatz",
            });
            added++;
        }

        if (accused.PersonId is { } personId)
        {
            db.Warrants.Add(new Warrant
            {
                CaseNumber = await caseNumbers.NextAsync(db, WarrantRules.CaseNumberPrefix, ct),
                Type = WarrantType.Search,
                Status = WarrantStatus.Requested,
                PersonId = personId,
                InvestigationId = file.Id,
                Subject = "Durchsuchung der Lagerhalle 4",
                Justification = "Der Transporter wurde dort gesehen.",
                ValidityDays = 7,
                RequesterName = "Habicht",
            });
            added++;
        }

        var infiltration = new Investigation
        {
            CaseNumber = await caseNumbers.NextAsync(db, InvestigationService.CaseNumberPrefix, ct),
            Title = ShownInfiltration,
            Kind = InvestigationKind.Infiltration,
            Status = InvestigationStatus.Investigating,
            OpenedAt = DateTime.UtcNow.Date.AddDays(-40),
        };
        db.Investigations.Add(infiltration);
        db.InvestigationParticipants.Add(new InvestigationParticipant
        {
            InvestigationId = infiltration.Id, AgentId = DemoIdentity.AgentId, Role = InvestigationRole.Lead,
        });
        return added + 2;
    }
}
