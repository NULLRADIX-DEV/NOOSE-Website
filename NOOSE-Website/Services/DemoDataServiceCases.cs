using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Cases;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.DrugRoutes;
using NOOSE_Website.Data.Entities.Jobs;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Data.Entities.Taskforces;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Services;

/// <summary>Fills every section of one demo drug route and one demo case.</summary>
public partial class DemoDataService
{
    private const string ShownRoute = "Rancho-Route";
    private const string ShownRouteNote = "Die Übergabe am Steg läuft seit zwei Wochen immer mit demselben Boot.";
    private const string ShownRouteTask = "Kennzeichen der Vorausfahrzeuge abgleichen";
    private const string ShownCaseTask = "Zollpapiere der dritten Lieferung anfordern";
    private const string ShownCaseSource = "Frachtlisten Terminal Nord";
    private const string ShownTaskforceSource = "Schichtplan Terminal Nord";

    private async Task<int> SeedFileExtrasAsync(AppDbContext db, DemoRecords records, List<Restamp> restamps, CancellationToken ct)
    {
        var added = 0;
        var route = db.DrugRoutes.Local.FirstOrDefault(r => r.Designation == ShownRoute)
            ?? await db.DrugRoutes.FirstOrDefaultAsync(r => r.Designation == ShownRoute, ct);
        var file = records.Cases.GetValueOrDefault(CaseHarbour);

        if (route is not null && !await db.Comments.IgnoreQueryFilters().AnyAsync(c => c.Text == ShownRouteNote, ct))
        {
            var note = new Comment { EntityType = nameof(DrugRoute), EntityId = route.Id, Text = ShownRouteNote, AuthorName = "Habicht" };
            db.Comments.Add(note);
            restamps.Add(new Restamp(typeof(Comment), note.Id, DateTime.UtcNow.AddDays(-2), Colleague("Habicht")));
            db.ClassificationHistory.Add(new ClassificationHistory
            {
                EntityType = nameof(DrugRoute),
                EntityId = route.Id,
                Value = route.Classification,
                Justification = "Sichtungen und Aussagen belegen den Weg der Ware.",
                Timestamp = DateTime.UtcNow.AddDays(-20),
                AgentId = DemoIdentity.AgentId,
                AgentName = DemoIdentity.Codename,
            });
            added += 2;
            if (file is not null)
            {
                db.Links.Add(new Link
                {
                    SourceType = nameof(DrugRoute),
                    SourceId = route.Id,
                    TargetType = nameof(Case),
                    TargetId = file.Id,
                    Label = "Ermittlung zur Strecke",
                });
                added++;
            }
        }

        if (file is not null && !await db.Sources.IgnoreQueryFilters().AnyAsync(s => s.Title == ShownCaseSource, ct))
        {
            db.Sources.Add(new Source
            {
                EntityType = nameof(Case),
                EntityId = file.Id,
                Type = SourceType.FreeText,
                Title = ShownCaseSource,
                Description = "Zwei Container ohne passende Empfänger in den letzten vier Wochen.",
                CreatedById = DemoIdentity.AgentId,
            });
            db.ClassificationHistory.Add(new ClassificationHistory
            {
                EntityType = nameof(Case),
                EntityId = file.Id,
                Value = file.Classification,
                Justification = "Zwei bestätigte Lieferungen.",
                Timestamp = DateTime.UtcNow.AddDays(-30),
                AgentId = DemoIdentity.AgentId,
                AgentName = DemoIdentity.Codename,
            });
            added += 2;
        }

        if (records.Taskforces.GetValueOrDefault(TaskforceHarbour) is { } taskforce
            && !await db.Sources.IgnoreQueryFilters().AnyAsync(s => s.Title == ShownTaskforceSource, ct))
        {
            db.Sources.Add(new Source
            {
                EntityType = nameof(Taskforce),
                EntityId = taskforce.Id,
                Type = SourceType.FreeText,
                Title = ShownTaskforceSource,
                Description = "Schichten, Fahrzeuge und Kennzeichen der letzten zwei Wochen.",
                CreatedById = DemoIdentity.AgentId,
            });
            added++;
            var suspect = db.People.Local.FirstOrDefault(p => p.Name == "Ricardo Mendez")
                ?? await db.People.FirstOrDefaultAsync(p => p.Name == "Ricardo Mendez", ct);
            if (suspect is not null)
            {
                db.Links.Add(new Link
                {
                    SourceType = nameof(Taskforce),
                    SourceId = taskforce.Id,
                    TargetType = nameof(Person),
                    TargetId = suspect.Id,
                    Label = "Zielperson",
                });
                added++;
            }
        }

        if (route is not null)
        {
            added += await SeedLateTaskAsync(db, ShownRouteTask, nameof(DrugRoute), route.Id, ct);
        }
        if (file is not null)
        {
            added += await SeedLateTaskAsync(db, ShownCaseTask, nameof(Case), file.Id, ct);
        }
        return added;
    }

    // one overdue task, so "Jetzt wichtig" has something to say
    private async Task<int> SeedLateTaskAsync(AppDbContext db, string title, string type, string id, CancellationToken ct)
    {
        if (await db.Jobs.IgnoreQueryFilters().AnyAsync(j => j.Title == title, ct))
        {
            return 0;
        }
        var job = new Job
        {
            CaseNumber = await caseNumbers.NextAsync(db, "A", ct),
            Title = title,
            Status = JobStatus.Open,
            Priority = JobPriority.Normal,
            DueDate = DateTime.UtcNow.Date.AddDays(-3),
            // keeps reminders quiet
            DueReminderStage = JobDueReminderStage.DueDay,
        };
        job.Assignments.Add(new JobAssignment { AgentId = DemoIdentity.AgentId });
        db.Jobs.Add(job);
        db.Links.Add(new Link { SourceType = nameof(Job), SourceId = job.Id, TargetType = type, TargetId = id });
        return 2;
    }
}
