using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.Groups;
using NOOSE_Website.Data.Entities.Parties;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Services;

/// <summary>A tie, a dok, a source and a note for every demo person group and party.</summary>
public partial class DemoDataService
{
    private sealed record OrgFileSpec(string Name, string Faction, LinkKind Kind, string Label, string Person, int DaysAgo,
        string Reason, string Info, string Source, string SourceText, string Author, string Note);

    private static readonly OrgFileSpec[] GroupFiles =
    [
        new("Hafenarbeiter-Netzwerk Terminal Nord", "Los Santos Vagos", LinkKind.Alliance, "Schleust Container für sie durch",
            "Pablo Cruz", 12, "Befragung zu den Nachtschichten am Terminal",
            "Gibt an, Containernummern vorab per Nachricht zu bekommen.",
            "Schichtplan Terminal Nord", "Abschrift der Dienstpläne der letzten vier Wochen.",
            "Habicht", "Die Nachtschicht am Mittwoch ist auffällig oft mit denselben Leuten besetzt."),
        new("Schutzgeld-Eintreiber Little Seoul", "Yakuza Kanto-kai", LinkKind.Conflict, "Streit um dieselben Geschäfte",
            "Haruto Sato", 18, "Vernehmung nach der Drohung im Blumenladen",
            "Bestreitet die Drohung, nennt aber zwei weitere Geschäfte.",
            "Aussagen der Geschädigten", "Drei Inhaber schildern dieselbe Forderung.",
            "Luchs", "Zwei Geschäfte wollen erst reden, wenn niemand in Uniform kommt."),
        new("Umfeld Lester Crest", "Vinewood Syndikat", LinkKind.Alliance, "Liefert Pläne und Zugangsdaten",
            "Michael De Santa", 9, "Gespräch über frühere Aufträge",
            "Kennt Crest seit Jahren, will von neuen Aufträgen nichts wissen.",
            "Funkaufklärung Mirror Park", "Zwei Nummern, die immer kurz nacheinander anrufen.",
            "Eule", "Crest wechselt die Nummer etwa alle zwei Wochen."),
        new("Familie Rodriguez", "Los Santos Vagos", LinkKind.Alliance, "Stellt die Führung",
            "Sofia Rodriguez", 27, "Befragung zu den Konten der Familie",
            "Nennt ein Konto, das sie nur dem Namen nach führt.",
            "Kontobewegungen der Familie", "Auswertung der freigegebenen Umsätze.",
            "Habicht", "Die Cousine wirkt, als würde sie nicht freiwillig mitmachen."),
        new("Fluchthelfer Sandy Shores", "The Lost MC", LinkKind.Alliance, "Versteckt Gesuchte für sie",
            "Clay Simons", 6, "Kontrolle an der Unterkunft",
            "Räumt ein, das Zimmer gegen Bargeld zu vergeben.",
            "Sichtung Route 68", "Notizen der Streife zu zwei Fahrzeugen bei Nacht.",
            "Wolf", "Die Fahrten beginnen meist kurz nach Mitternacht."),
    ];

    private static readonly OrgFileSpec[] PartyFiles =
    [
        new("Bewegung Neues San Andreas", "Merryweather Security", LinkKind.Alliance, "Wirbt dort um Mitglieder",
            "Frank Doyle", 15, "Gespräch zu den Spenden",
            "Gibt an, die Kasse nur auf dem Papier zu führen.",
            "Wahlkampfflugblatt", "Forderung nach privaten Sicherheitsdiensten.",
            "Luchs", "Zum letzten Stammtisch kamen auffällig viele Leute aus der Sicherheitsbranche."),
        new("Liste Vinewood Zukunft", "Vinewood Syndikat", LinkKind.Alliance, "Spenden aus ihrem Umfeld",
            "Patricia Madrazo", 11, "Befragung zum Spendenabend",
            "Will die Herkunft der größten Spende nicht kennen.",
            "Spendenliste der Liste", "Eingereichte Übersicht mit drei Briefkastenfirmen.",
            "Kranich", "Eine der Firmen teilt sich die Adresse mit einem Nachtclub."),
        new("Bürgerliste Sandy Shores", "The Lost MC", LinkKind.Alliance, "Kandidaten aus ihrem Umfeld",
            "Terry Marsh", 4, "Gespräch nach der Versammlung",
            "Bestätigt die Nähe zum Club, nennt keine Namen.",
            "Protokoll der Versammlung", "Mitschrift der öffentlichen Reden.",
            "Wolf", "Die Versammlung fand im Nebenraum des Clubhauses statt."),
    ];

    private async Task<int> SeedOrganisationFilesAsync(
        AppDbContext db, Dictionary<string, Person> people, Dictionary<string, Faction> factions, DemoRecords records,
        List<Restamp> restamps, CancellationToken ct)
    {
        var ties = (await db.Links.IgnoreQueryFilters().Select(l => new { l.SourceId, l.TargetId }).ToListAsync(ct))
            .Select(l => PairKey(l.SourceId, l.TargetId)).ToHashSet(StringComparer.Ordinal);
        var reasons = (await db.PersonDocs.IgnoreQueryFilters().Select(d => d.Reason).ToListAsync(ct))
            .ToHashSet(StringComparer.Ordinal);
        var titles = (await db.Sources.IgnoreQueryFilters().Select(s => s.Title).ToListAsync(ct))
            .ToHashSet(StringComparer.Ordinal);
        var notes = (await db.Comments.IgnoreQueryFilters().Select(c => c.Text).ToListAsync(ct))
            .ToHashSet(StringComparer.Ordinal);
        var added = 0;

        var files = GroupFiles
            .Select(s => (Spec: s, Type: nameof(PersonGroup), Id: records.Groups.GetValueOrDefault(s.Name)?.Id))
            .Concat(PartyFiles.Select(s => (Spec: s, Type: nameof(Party), Id: records.Parties.GetValueOrDefault(s.Name)?.Id)));
        foreach (var (spec, type, id) in files)
        {
            if (id is null)
            {
                continue;
            }
            if (factions.TryGetValue(spec.Faction, out var faction) && ties.Add(PairKey(id, faction.Id)))
            {
                db.Links.Add(new Link
                {
                    SourceType = type,
                    SourceId = id,
                    TargetType = nameof(Faction),
                    TargetId = faction.Id,
                    Kind = spec.Kind,
                    Label = spec.Label,
                    CreatedById = DemoIdentity.AgentId,
                });
                added++;
            }
            if (people.TryGetValue(spec.Person, out var person) && reasons.Add(spec.Reason))
            {
                db.PersonDocs.Add(new PersonDoc
                {
                    PersonId = person.Id,
                    Timestamp = DateTime.UtcNow.AddDays(-spec.DaysAgo),
                    Reason = spec.Reason,
                    OrgType = type,
                    OrgId = id,
                    ReceivedInformation = spec.Info,
                    CreatedById = DemoIdentity.AgentId,
                });
                added++;
            }
            if (titles.Add(spec.Source))
            {
                db.Sources.Add(new Source
                {
                    EntityType = type,
                    EntityId = id,
                    Type = SourceType.FreeText,
                    Title = spec.Source,
                    Description = spec.SourceText,
                    CreatedById = DemoIdentity.AgentId,
                });
                added++;
            }
            if (notes.Add(spec.Note))
            {
                var comment = new Comment { EntityType = type, EntityId = id, Text = spec.Note, AuthorName = spec.Author };
                db.Comments.Add(comment);
                restamps.Add(new Restamp(typeof(Comment), comment.Id, DateTime.UtcNow.AddDays(-spec.DaysAgo / 2), Colleague(spec.Author)));
                added++;
            }
        }
        return added;
    }
}
