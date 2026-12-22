using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities;
using NOOSE_Website.Data.Entities.Regulation;
using NOOSE_Website.Data.Entities.Jobs;
using NOOSE_Website.Data.Entities.DrugRoutes;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.Groups;
using NOOSE_Website.Data.Entities.Operations;
using NOOSE_Website.Data.Entities.Parties;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Taskforces;
using NOOSE_Website.Data.Entities.Appointments;
using NOOSE_Website.Data.Entities.Cases;
using NOOSE_Website.Data.Entities.Meetings;
using NOOSE_Website.Data.Entities.Public;
using NOOSE_Website.Models.Abstractions;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Common;

namespace NOOSE_Website.Services;

/// <summary>Resolves (type, id) references to display name, classification flag, and href.</summary>
public static class RecordsReference
{
    /// <summary>One resolved reference; Level is the clearance of a classified record type, else Open.</summary>
    public readonly record struct Resolution(string Display, bool Classified, string? Href,
        DocumentClassification Level = DocumentClassification.None)
    {
        /// <summary>Flagged without a level: this resolver cannot tell who may read it.</summary>
        public bool IsCovert => Classified && Level == DocumentClassification.None;
    }

    /// <summary>Batch-resolves all (type, id) refs; respects taskforce visibility.</summary>
    /// <param name="viewer">When given, classified records the viewer may not read stay unresolved,
    /// and so do the sources and pictures hanging on them.</param>
    public static async Task<Dictionary<(string Type, string Id), Resolution>> ResolveAsync(
        AppDbContext db, IReadOnlyCollection<(string Type, string Id)> refs, CancellationToken ct = default,
        bool mayAllTaskforces = true, string? meId = null, DocumentViewerScope? viewer = null)
    {
        var map = new Dictionary<(string, string), Resolution>();
        if (refs.Count == 0)
        {
            return map;
        }

        await ResolveRecordsAsync(db, refs, map, mayAllTaskforces, meId, viewer, ct);

        var sourceIds = refs.Where(r => r.Type == nameof(Source)).Select(r => r.Id).Distinct().ToList();
        if (sourceIds.Count > 0)
        {
            var sources = await db.Sources.Where(q => sourceIds.Contains(q.Id))
                .Select(q => new { q.Id, q.Title, q.Type, q.Url, q.EntityType, q.EntityId, q.TargetType, q.TargetId })
                .ToListAsync(ct);
            var parentsRefs = sources.Select(q => (q.EntityType, q.EntityId)).Distinct().ToList();
            await ResolveRecordsAsync(db, parentsRefs, map, mayAllTaskforces, meId, viewer, ct);
            // apart from the map: nobody asked for the targets
            var targets = new Dictionary<(string, string), Resolution>();
            if (viewer is not null)
            {
                await ResolveRecordsAsync(db, sources.Where(q => q.TargetType != null && q.TargetId != null)
                    .Select(q => (q.TargetType!, q.TargetId!)).Distinct().ToList(), targets, mayAllTaskforces, meId, viewer, ct);
            }
            foreach (var q in sources)
            {
                // hidden parent hides it
                if (!map.TryGetValue((q.EntityType, q.EntityId), out var parents) && viewer is not null)
                {
                    continue;
                }
                var href = q.Type switch
                {
                    SourceType.Upload => $"/dateien/quellen/{q.Id}",
                    SourceType.Link => string.IsNullOrWhiteSpace(q.Url) ? null : q.Url,
                    _ => parents.Href is { } h ? $"{h}?tab=quellen" : null,
                };
                // the title mostly repeats the target's name
                var targetHidden = viewer is not null && q.TargetType is { } type && q.TargetId is { } id
                    && RecordVisibility.CarriesLevel(type) && !targets.ContainsKey((type, id));
                map[(nameof(Source), q.Id)] = new Resolution(
                    targetHidden ? SourceVisibility.HiddenTarget : string.IsNullOrWhiteSpace(q.Title) ? "Quelle" : q.Title,
                    parents.Classified, href, parents.Level);
            }
        }

        // pasted text images: the picture inherits the secrecy of the record it hangs on, like a source does
        var imageIds = refs.Where(r => r.Type == nameof(TextImage)).Select(r => r.Id).Distinct().ToList();
        if (imageIds.Count > 0)
        {
            var images = await db.TextImages.Where(b => imageIds.Contains(b.Id))
                .Select(b => new { b.Id, b.EntityType, b.EntityId })
                .ToListAsync(ct);
            var carrierRefs = images.Select(b => (b.EntityType, b.EntityId)).Distinct().ToList();
            await ResolveRecordsAsync(db, carrierRefs, map, mayAllTaskforces, meId, viewer, ct);
            foreach (var b in images)
            {
                // hidden carrier hides it
                if (!map.TryGetValue((b.EntityType, b.EntityId), out var carrier) && viewer is not null)
                {
                    continue;
                }
                map[(nameof(TextImage), b.Id)] = new Resolution("Bild", carrier.Classified,
                    $"/dateien/textbilder/{b.Id}", carrier.Level);
            }
        }

        return map;
    }

    private static async Task ResolveRecordsAsync(
        AppDbContext db, IReadOnlyCollection<(string Type, string Id)> refs,
        Dictionary<(string, string), Resolution> map, bool mayAllTaskforces, string? meId, DocumentViewerScope? viewer,
        CancellationToken ct)
    {
        IQueryable<T> Gate<T>(IQueryable<T> query) where T : class, IClassifiableRecord
            => viewer is { } v ? query.OnlyVisible(db, v.Clearance) : query;

        List<string> OpenIds(string type) => refs
            .Where(r => r.Type == type && !map.ContainsKey((type, r.Id)))
            .Select(r => r.Id).Distinct().ToList();

        var personIds = OpenIds(nameof(Person));
        if (personIds.Count > 0)
        {
            foreach (var x in await Gate(db.People.Where(p => personIds.Contains(p.Id)))
                .Select(p => new { p.Id, p.Name, p.CaseNumber, p.SecrecyLevel }).ToListAsync(ct))
            {
                map[(nameof(Person), x.Id)] = new($"{x.Name} ({x.CaseNumber})",
                    x.SecrecyLevel != DocumentClassification.None, SearchNavigation.For(nameof(Person), x.Id), x.SecrecyLevel);
            }
        }

        var factionIds = OpenIds(nameof(Faction));
        if (factionIds.Count > 0)
        {
            foreach (var x in await Gate(db.Factions.Where(f => factionIds.Contains(f.Id)))
                .Select(f => new { f.Id, f.Name, f.CaseNumber, f.SecrecyLevel }).ToListAsync(ct))
            {
                map[(nameof(Faction), x.Id)] = new($"{x.Name} ({x.CaseNumber})",
                    x.SecrecyLevel != DocumentClassification.None, SearchNavigation.For(nameof(Faction), x.Id), x.SecrecyLevel);
            }
        }

        var groupsIds = OpenIds(nameof(PersonGroup));
        if (groupsIds.Count > 0)
        {
            foreach (var x in await Gate(db.PersonGroups.Where(g => groupsIds.Contains(g.Id)))
                .Select(g => new { g.Id, g.Name, g.CaseNumber, g.SecrecyLevel }).ToListAsync(ct))
            {
                map[(nameof(PersonGroup), x.Id)] = new($"{x.Name} ({x.CaseNumber})",
                    x.SecrecyLevel != DocumentClassification.None, SearchNavigation.For(nameof(PersonGroup), x.Id), x.SecrecyLevel);
            }
        }

        var partyIds = OpenIds(nameof(Party));
        if (partyIds.Count > 0)
        {
            foreach (var x in await Gate(db.Parties.Where(p => partyIds.Contains(p.Id)))
                .Select(p => new { p.Id, p.Name, p.CaseNumber, p.SecrecyLevel }).ToListAsync(ct))
            {
                map[(nameof(Party), x.Id)] = new($"{x.Name} ({x.CaseNumber})",
                    x.SecrecyLevel != DocumentClassification.None, SearchNavigation.For(nameof(Party), x.Id), x.SecrecyLevel);
            }
        }

        var drugRouteIds = OpenIds(nameof(DrugRoute));
        if (drugRouteIds.Count > 0)
        {
            foreach (var x in await Gate(db.DrugRoutes.Where(r => drugRouteIds.Contains(r.Id)))
                .Select(r => new { r.Id, r.Designation, r.CaseNumber, r.SecrecyLevel }).ToListAsync(ct))
            {
                map[(nameof(DrugRoute), x.Id)] = new($"{x.Designation} ({x.CaseNumber})",
                    x.SecrecyLevel != DocumentClassification.None, SearchNavigation.For(nameof(DrugRoute), x.Id), x.SecrecyLevel);
            }
        }

        var operationIds = OpenIds(nameof(Operation));
        if (operationIds.Count > 0)
        {
            foreach (var x in await Gate(db.Operations.Where(o => operationIds.Contains(o.Id)))
                .Select(o => new { o.Id, o.Title, o.CaseNumber, o.SecrecyLevel }).ToListAsync(ct))
            {
                map[(nameof(Operation), x.Id)] = new($"{x.Title} ({x.CaseNumber})",
                    x.SecrecyLevel != DocumentClassification.None, SearchNavigation.For(nameof(Operation), x.Id), x.SecrecyLevel);
            }
        }

        var taskforceIds = OpenIds(nameof(Taskforce));
        if (taskforceIds.Count > 0)
        {
            var visible = await TaskforceVisibility.VisibleIdsAsync(db, taskforceIds, mayAllTaskforces, meId, ct);
            if (visible.Count > 0)
            {
                foreach (var x in await db.Taskforces.Where(t => visible.Contains(t.Id))
                    .Select(t => new { t.Id, t.Name, t.CaseNumber }).ToListAsync(ct))
                {
                    map[(nameof(Taskforce), x.Id)] = new($"{x.Name} ({x.CaseNumber})", false, SearchNavigation.For(nameof(Taskforce), x.Id));
                }
            }
        }

        var caseIds = OpenIds(nameof(Case));
        if (caseIds.Count > 0)
        {
            foreach (var x in await Gate(db.Cases.Where(v => caseIds.Contains(v.Id)))
                .Select(v => new { v.Id, v.Title, v.CaseNumber, v.SecrecyLevel }).ToListAsync(ct))
            {
                map[(nameof(Case), x.Id)] = new($"{x.Title} ({x.CaseNumber})",
                    x.SecrecyLevel != DocumentClassification.None, SearchNavigation.For(nameof(Case), x.Id), x.SecrecyLevel);
            }
        }

        var jobIds = OpenIds(nameof(Job));
        if (jobIds.Count > 0)
        {
            var visible = await JobVisibility.VisibleIdsAsync(db, jobIds, mayAllTaskforces, meId, ct);
            if (visible.Count > 0)
            {
                foreach (var x in await db.Jobs.Where(a => visible.Contains(a.Id))
                    .Select(a => new { a.Id, a.Title, a.CaseNumber }).ToListAsync(ct))
                {
                    map[(nameof(Job), x.Id)] = new($"{x.Title} ({x.CaseNumber})", false, SearchNavigation.For(nameof(Job), x.Id));
                }
            }
        }

        var appointmentIds = OpenIds(nameof(Appointment));
        if (appointmentIds.Count > 0)
        {
            var visible = await AppointmentVisibility.VisibleIdsAsync(db, appointmentIds, mayAllTaskforces, meId, ct);
            if (visible.Count > 0)
            {
                foreach (var x in await db.Appointments.Where(t => visible.Contains(t.Id))
                    .Select(t => new { t.Id, t.Title, t.CaseNumber }).ToListAsync(ct))
                {
                    map[(nameof(Appointment), x.Id)] = new($"{x.Title} ({x.CaseNumber})", false, SearchNavigation.For(nameof(Appointment), x.Id));
                }
            }
        }

        // agenda items are deliberately absent: ResolveAsync carries no rank, so it must not expose their titles
        var meetingIds = OpenIds(nameof(Meeting));
        if (meetingIds.Count > 0)
        {
            foreach (var x in await db.Meetings.Where(m => meetingIds.Contains(m.Id))
                .Select(m => new { m.Id, m.Title, m.CaseNumber }).ToListAsync(ct))
            {
                map[(nameof(Meeting), x.Id)] = new($"{x.Title} ({x.CaseNumber})", false, SearchNavigation.For(nameof(Meeting), x.Id));
            }
        }

        var documentIds = OpenIds(nameof(Document));
        if (documentIds.Count > 0)
        {
            var documents = db.Documents.Where(d => documentIds.Contains(d.Id));
            if (viewer is { } reader)
            {
                // all three layers
                documents = documents.OnlyVisible(db, reader);
            }
            foreach (var x in await documents
                .Select(d => new { d.Id, d.Title, d.SecrecyLevel }).ToListAsync(ct))
            {
                map[(nameof(Document), x.Id)] = new(
                    string.IsNullOrWhiteSpace(x.Title) ? "Dokument" : x.Title,
                    x.SecrecyLevel != DocumentClassification.None, SearchNavigation.For(nameof(Document), x.Id), x.SecrecyLevel);
            }
        }

        // no classification: every internal reader sees the same paragraph
        var paragraphIds = OpenIds(nameof(RegulationParagraph));
        if (paragraphIds.Count > 0)
        {
            // repealed ones stay readable, a trashed paragraph or section does not
            var live = await (from p in db.RegulationParagraphs
                              where paragraphIds.Contains(p.Id)
                              join s in db.RegulationSections on p.SectionId equals s.Id
                              select p.Id).ToListAsync(ct);
            foreach (var (id, label) in await RegulationVisibility.LabelsAsync(db, live, ct))
            {
                map[(nameof(RegulationParagraph), id)] = new(label, false, SearchNavigation.For(nameof(RegulationParagraph), id));
            }
        }

        // citizen tips: case number only, never the citizen
        var tipIds = OpenIds(nameof(Hinweis));
        if (tipIds.Count > 0)
        {
            foreach (var x in await db.Hinweise.Where(h => tipIds.Contains(h.Id))
                .Select(h => new { h.Id, h.CaseNumber }).ToListAsync(ct))
            {
                map[(nameof(Hinweis), x.Id)] = new($"Bürgerhinweis {x.CaseNumber}", false,
                    SearchNavigation.For(nameof(Hinweis), x.Id));
            }
        }

        // citizen tickets: case number only, never the subject, which the citizen wrote and which can name them.
        // Flagged classified on purpose: this resolver carries no participant list, only meId, so it cannot tell an
        // attached agent from an uninvolved one. Flagged without a level it renders as "verdeckte Akte" for EVERY viewer
        // (CounterpartDisplay takes no rank), so a cross-reference never names a ticket. The case number is shown by
        // the link panel alone, which asks TicketVisibility per row.
        var ticketIds = OpenIds(nameof(Ticket));
        if (ticketIds.Count > 0)
        {
            foreach (var x in await db.Tickets.Where(t => ticketIds.Contains(t.Id))
                .Select(t => new { t.Id, t.CaseNumber }).ToListAsync(ct))
            {
                map[(nameof(Ticket), x.Id)] = new($"Bürger-Ticket {x.CaseNumber}", true,
                    SearchNavigation.For(nameof(Ticket), x.Id));
            }
        }

        // the workspace and its two files; callers filter visibility before they ask
        if (OpenIds(nameof(Data.Entities.Administration.AdministrationWorkspace)).Count > 0)
        {
            map[(nameof(Data.Entities.Administration.AdministrationWorkspace), Data.Entities.Administration.AdministrationWorkspace.SingletonId)] =
                new("Administration Division", false, "/administration");
        }
        var proceedingIds = OpenIds(nameof(Data.Entities.Administration.DisciplinaryProceeding));
        if (proceedingIds.Count > 0)
        {
            foreach (var x in await db.DisciplinaryProceedings.Where(d => proceedingIds.Contains(d.Id))
                .Select(d => new { d.Id, d.CaseNumber }).ToListAsync(ct))
            {
                map[(nameof(Data.Entities.Administration.DisciplinaryProceeding), x.Id)] = new(
                    $"Disziplinarverfahren {x.CaseNumber}", false, Administration.DisciplinaryService.Href(x.Id));
            }
        }
        var inquiryIds = OpenIds(nameof(Data.Entities.Administration.ParliamentaryInquiry));
        if (inquiryIds.Count > 0)
        {
            foreach (var x in await db.ParliamentaryInquiries.Where(p => inquiryIds.Contains(p.Id))
                .Select(p => new { p.Id, p.CaseNumber }).ToListAsync(ct))
            {
                map[(nameof(Data.Entities.Administration.ParliamentaryInquiry), x.Id)] = new(
                    $"Parlamentarische Anfrage {x.CaseNumber}", false, Administration.ParliamentService.InternalHref(x.Id));
            }
        }

        // codename, never real name
        var agentIds = OpenIds(nameof(Agent));
        if (agentIds.Count > 0)
        {
            foreach (var x in await db.Users.Where(u => agentIds.Contains(u.Id))
                .Select(u => new { u.Id, u.Codename }).ToListAsync(ct))
            {
                map[(nameof(Agent), x.Id)] = new(string.IsNullOrWhiteSpace(x.Codename) ? "(unbenannter Agent)" : x.Codename,
                    false, SearchNavigation.For(nameof(Agent), x.Id));
            }
        }
    }
}
