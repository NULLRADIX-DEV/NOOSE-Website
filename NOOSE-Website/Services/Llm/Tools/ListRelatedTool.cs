using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.DrugRoutes;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.Groups;
using NOOSE_Website.Data.Entities.Parties;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Llm;

namespace NOOSE_Website.Services.Llm.Tools;

/// <summary>Lists everything one record is connected to, as far as the asking agent may open the other end.</summary>
/// <remarks>
/// A hidden counterpart is left out entirely, count included: a masked line would still say that it exists.
/// Connections live in three separate places, and only the third is a link row: memberships
/// (person ↔ faction/group/party), typed person-to-person relations, and hand-made links between any two
/// records. Reading only the link table made NOOSEI blind to exactly the connection agents ask about most.
/// </remarks>
public sealed class ListRelatedTool(IDbContextFactory<AppDbContext> dbFactory) : INooseiTool
{
    public string Name => "zeige_verbindungen";

    public string Description =>
        "Listet alle Verbindungen einer Akte auf: Mitgliedschaften (bei einer Person ihre Fraktionen, "
        + "Personengruppen, Parteien und Routen mit Rang; bei einer Fraktion, Personengruppe, Partei "
        + "oder Route ihre Mitglieder bzw. Beteiligten), Beziehungen zwischen Personen (Feind, Verbündeter, Familie, …) und manuell gesetzte "
        + "Verknüpfungen zu Vorgängen, Operationen und anderen Akten. "
        + "Nutze dies, um zu klären, wer zu wem gehört. Für die Frage, wie zwei bestimmte Akten "
        + "zusammenhängen, nimm stattdessen finde_verbindungsweg.";

    public JsonElement ParameterSchema { get; } = NooseiLimits.Schema($$"""
        {
          "type": "object",
          "additionalProperties": false,
          "required": ["typ", "id"],
          "properties": {
            "typ": { "type": "string", "enum": {{NooseiRecordTypes.EnumJson}} },
            "id": { "type": "string" },
            "max": { "type": "integer", "minimum": 1, "maximum": 40 }
          }
        }
        """);

    /// <summary>One connected record with the wording of the connection.</summary>
    private sealed record Related(
        string Section, string Relation, string Type, string Id,
        string? Name, string? CaseNumber,
        string? RoleLabel = null, string? Role = null, bool IsLead = false);

    public async Task<NooseiToolResult> InvokeAsync(JsonElement arguments, NooseiToolContext context, CancellationToken cancellationToken = default)
    {
        var type = NooseiRecordTypes.Clr(NooseiLimits.Text(arguments, "typ"), NooseiUse.Read);
        var id = NooseiLimits.Text(arguments, "id");
        if (type is null || id is null)
        {
            return NooseiToolResult.NotFound();
        }
        var max = NooseiLimits.Count(arguments, "max", 25);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await Visibility.IsRecordVisibleAsync(db, type, id, context.Scope, cancellationToken))
        {
            return NooseiToolResult.NotFound();
        }

        NamedRecords.Note(type, id);
        var rows = new List<Related>();
        if (type == nameof(Person))
        {
            rows.AddRange(await AffiliationsAsync(db, id, max, context.Scope, cancellationToken));
            rows.AddRange(await RelationsAsync(db, id, max, context.Scope, cancellationToken));
        }
        else
        {
            rows.AddRange(await MembersAsync(db, type, id, max, context.Scope, cancellationToken));
        }

        var sb = new StringBuilder();
        var refs = new List<LlmContextRef>();
        var written = Render(sb, rows, refs);
        written += await AppendLinksAsync(sb, db, type, id, max, context.Scope, refs, cancellationToken);

        return written == 0
            ? NooseiToolResult.Empty("Verbindungen")
            : new NooseiToolResult(NooseiLimits.Clip(sb.ToString()), refs);
    }

    // ---- sources ----

    /// <summary>Person → the organisations they belong to.</summary>
    private static async Task<List<Related>> AffiliationsAsync(AppDbContext db, string personId, int max, ViewerScope scope, CancellationToken ct)
    {
        var factions = db.Factions.OnlyVisible(db, scope.Clearance).Select(x => x.Id);
        var groups = db.PersonGroups.OnlyVisible(db, scope.Clearance).Select(x => x.Id);
        var parties = db.Parties.OnlyVisible(db, scope.Clearance).Select(x => x.Id);
        var routes = db.DrugRoutes.OnlyVisible(db, scope.Clearance).Select(x => x.Id);
        var rows = new List<Related>();
        rows.AddRange(await db.FactionMembers.AsNoTracking().Where(m => m.PersonId == personId && factions.Contains(m.FactionId))
            .Select(m => new Related(
                "Zugehörigkeiten", m.IsLead ? "Leitung" : "Mitglied", nameof(Faction), m.FactionId,
                m.Faction!.Name,
                m.Faction!.CaseNumber,
                "Rang", m.Rank, m.IsLead))
            .Take(max).ToListAsync(ct));
        rows.AddRange(await db.PersonGroupMembers.AsNoTracking().Where(m => m.PersonId == personId && groups.Contains(m.PersonGroupId))
            .Select(m => new Related(
                "Zugehörigkeiten", m.IsLead ? "Leitung" : "Mitglied", nameof(PersonGroup), m.PersonGroupId,
                m.PersonGroup!.Name,
                m.PersonGroup!.CaseNumber,
                "Rolle", m.Role, m.IsLead))
            .Take(max).ToListAsync(ct));
        rows.AddRange(await db.PartyMembers.AsNoTracking().Where(m => m.PersonId == personId && parties.Contains(m.PartyId))
            .Select(m => new Related(
                "Zugehörigkeiten", m.IsLead ? "Leitung" : "Mitglied", nameof(Party), m.PartyId,
                m.Party!.Name,
                m.Party!.CaseNumber,
                "Rolle", m.Role, m.IsLead))
            .Take(max).ToListAsync(ct));
        rows.AddRange(await db.DrugRoutePeople.AsNoTracking().Where(m => m.PersonId == personId && routes.Contains(m.DrugRouteId))
            .Select(m => new Related(
                "Zugehörigkeiten", "Beteiligt", nameof(DrugRoute), m.DrugRouteId,
                m.DrugRoute!.Designation,
                m.DrugRoute!.CaseNumber,
                "Rolle", m.Role))
            .Take(max).ToListAsync(ct));
        return rows;
    }

    /// <summary>Organisation → its members.</summary>
    private static async Task<List<Related>> MembersAsync(AppDbContext db, string type, string id, int max, ViewerScope scope, CancellationToken ct)
    {
        var people = db.People.OnlyVisible(db, scope.Clearance).Select(x => x.Id);
        return type switch
        {
            // ordering happens on the entity: a projected record's property has no SQL translation
            nameof(Faction) => await db.FactionMembers.AsNoTracking().Where(m => m.FactionId == id && people.Contains(m.PersonId))
                .OrderByDescending(m => m.IsLead)
                .Select(m => new Related(
                    "Mitglieder", m.IsLead ? "Leitung" : "Mitglied", nameof(Person), m.PersonId,
                    m.Person!.Name,
                    m.Person!.CaseNumber,
                    "Rang", m.Rank, m.IsLead))
                .Take(max).ToListAsync(ct),
            nameof(PersonGroup) => await db.PersonGroupMembers.AsNoTracking().Where(m => m.PersonGroupId == id && people.Contains(m.PersonId))
                .OrderByDescending(m => m.IsLead)
                .Select(m => new Related(
                    "Mitglieder", m.IsLead ? "Leitung" : "Mitglied", nameof(Person), m.PersonId,
                    m.Person!.Name,
                    m.Person!.CaseNumber,
                    "Rolle", m.Role, m.IsLead))
                .Take(max).ToListAsync(ct),
            nameof(Party) => await db.PartyMembers.AsNoTracking().Where(m => m.PartyId == id && people.Contains(m.PersonId))
                .OrderByDescending(m => m.IsLead)
                .Select(m => new Related(
                    "Mitglieder", m.IsLead ? "Leitung" : "Mitglied", nameof(Person), m.PersonId,
                    m.Person!.Name,
                    m.Person!.CaseNumber,
                    "Rolle", m.Role, m.IsLead))
                .Take(max).ToListAsync(ct),
            nameof(DrugRoute) => await db.DrugRoutePeople.AsNoTracking().Where(m => m.DrugRouteId == id && people.Contains(m.PersonId))
                .Select(m => new Related(
                    "Beteiligte", "Beteiligt", nameof(Person), m.PersonId,
                    m.Person!.Name,
                    m.Person!.CaseNumber,
                    "Rolle", m.Role))
                .Take(max).ToListAsync(ct),
            _ => [],
        };
    }

    /// <summary>Typed person-to-person relations, in whichever column this person sits.</summary>
    private static async Task<List<Related>> RelationsAsync(AppDbContext db, string personId, int max, ViewerScope scope, CancellationToken ct)
    {
        var people = db.People.OnlyVisible(db, scope.Clearance).Select(x => x.Id);
        var raw = await db.PersonRelations.AsNoTracking()
            .Where(r => (r.PersonAId == personId && people.Contains(r.PersonBId))
                || (r.PersonBId == personId && people.Contains(r.PersonAId)))
            .Select(r => new
            {
                r.Type,
                r.Note,
                OtherId = r.PersonAId == personId ? r.PersonBId : r.PersonAId,
                Name = r.PersonAId == personId ? r.PersonB!.Name : r.PersonA!.Name,
                CaseNumber = r.PersonAId == personId ? r.PersonB!.CaseNumber : r.PersonA!.CaseNumber,
            })
            .Take(max).ToListAsync(ct);

        return raw.Select(r => new Related(
            "Beziehungen", RelationTypeDisplay.Name(r.Type), nameof(Person), r.OtherId, r.Name, r.CaseNumber,
            "Notiz", MentionParser.Strip(r.Note ?? string.Empty).Trim())).ToList();
    }

    // ---- rendering ----

    private static int Render(StringBuilder sb, List<Related> rows, List<LlmContextRef> refs)
    {
        var written = 0;
        foreach (var group in rows.GroupBy(r => r.Section))
        {
            var items = group.ToList();
            sb.Append("— ").Append(group.Key).Append(" (").Append(items.Count).AppendLine(") —");
            foreach (var r in items)
            {
                sb.Append("• ").Append(r.Relation).Append(": ").Append(NooseiRecordTypes.German(r.Type)).Append(" | ");
                written++;
                if (string.IsNullOrWhiteSpace(r.Name))
                {
                    sb.AppendLine("(unbekannt)");
                    continue;
                }
                sb.Append(r.Name);
                if (!string.IsNullOrWhiteSpace(r.CaseNumber))
                {
                    sb.Append(" (").Append(r.CaseNumber).Append(')');
                }
                if (!string.IsNullOrWhiteSpace(r.Role))
                {
                    sb.Append(" | ").Append(r.RoleLabel).Append(": ").Append(r.Role);
                }
                sb.Append(" | id=").AppendLine(r.Id);
                refs.Add(new LlmContextRef(r.Type, r.Id, r.Name));
            }
        }
        return written;
    }

    private static async Task<int> AppendLinksAsync(
        StringBuilder sb, AppDbContext db, string type, string id, int max,
        ViewerScope scope, List<LlmContextRef> refs, CancellationToken ct)
    {
        // counted after the gate: the total would give a hidden one away
        var links = (await db.Links.AsNoTracking()
                .Where(l => (l.SourceType == type && l.SourceId == id) || (l.TargetType == type && l.TargetId == id))
                .OrderByDescending(l => l.CreatedAt)
                .Select(l => new { l.SourceType, l.SourceId, l.TargetType, l.TargetId, l.Label })
                .ToListAsync(ct))
            .Select(l => (Other: l.SourceType == type && l.SourceId == id
                ? (Type: l.TargetType, Id: l.TargetId) : (Type: l.SourceType, Id: l.SourceId), l.Label))
            .ToList();
        var names = await OpenCounterparts.ResolveAsync(db, links.Select(l => l.Other), scope, ct);
        links = links.Where(l => names.ContainsKey(l.Other)).Take(max).ToList();
        if (links.Count == 0)
        {
            return 0;
        }

        sb.Append("— Verknüpfungen (").Append(links.Count).AppendLine(") —");
        foreach (var (other, text) in links)
        {
            var label = string.IsNullOrWhiteSpace(text) ? "Verknüpfung" : MentionParser.Strip(text).Trim();
            sb.Append("• ").Append(label).Append(": ").Append(NooseiRecordTypes.German(other.Type)).Append(" | ");
            if (names[other] is not { } display)
            {
                sb.AppendLine("(nicht auflösbar)");
                continue;
            }
            sb.Append(display).Append(" | id=").AppendLine(other.Id);
            refs.Add(new LlmContextRef(other.Type, other.Id, display));
        }
        return links.Count;
    }
}
