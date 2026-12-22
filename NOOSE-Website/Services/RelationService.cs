using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Common;

namespace NOOSE_Website.Services;

/// <inheritdoc cref="IRelationService" />
public class RelationService(
    IDbContextFactory<AppDbContext> dbFactory, IThreatScoreService threat, INotificationService notifications)
    : IRelationService
{
    private Task NotifyMentionsAsync(string? oldNote, string? newNote, string personId,
        ClaimsPrincipal actor, CancellationToken cancellationToken)
        => MentionNotify.DeltaAsync(notifications, oldNote, newNote, "einer Beziehung", nameof(Person), personId,
            actor, cancellationToken);

    public async Task<List<RelationDisplay>> GetForPersonAsync(string personId, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        // a relation follows both persons
        if (!await RecordVisibility.IsVisibleAsync(db, nameof(Person), personId, scope.Clearance, cancellationToken))
        {
            return new();
        }
        var raw = await db.PersonRelations
            .Include(b => b.PersonA)
            .Include(b => b.PersonB)
            .Where(b => b.PersonAId == personId || b.PersonBId == personId)
            .OrderByDescending(b => b.CreatedAt)
            .ToListAsync(cancellationToken);

        var visible = await RecordVisibility.VisibleLoadedIdsAsync(db, nameof(Person),
            raw.Select(b => b.PersonAId == personId ? b.PersonB : b.PersonA).OfType<Person>().Select(p => (p.Id, p.SecrecyLevel)),
            scope.Clearance, cancellationToken);
        // partners: only relations to released persons
        HashSet<string>? releasedOthers = null;
        if (scope.PartnerAgency is { } agency)
        {
            var otherIds = raw.Select(b => b.PersonAId == personId ? b.PersonBId : b.PersonAId).Distinct().ToList();
            releasedOthers = await PartnerVisibility.ReleasedParentIdsAsync(db, nameof(Person), otherIds, agency, scope.MeId, cancellationToken);
        }

        var result = new List<RelationDisplay>();
        foreach (var b in raw)
        {
            var other = b.PersonAId == personId ? b.PersonB : b.PersonA;
            if (other is null)
            {
                continue; // other side trashed
            }
            if (!visible.Contains(other.Id))
            {
                continue;
            }
            if (releasedOthers is not null && !releasedOthers.Contains(other.Id))
            {
                continue;
            }
            result.Add(new RelationDisplay(b.Id, b.Type, b.Note, other.Id, other.Name, other.CaseNumber));
        }
        return result;
    }

    public async Task CreateAsync(string personAId, string personBId, RelationType type, string? note, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(personBId) || personAId == personBId)
        {
            throw new InvalidOperationException("Bitte eine andere Person als Gegenüber auswählen.");
        }

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(Person), personAId, cancellationToken);
        // hidden equals missing
        if (!await RecordVisibility.IsVisibleAsync(db, nameof(Person), personBId, ClearanceScope.From(actor), cancellationToken))
        {
            throw new InvalidOperationException("Die gewählte Person wurde nicht gefunden.");
        }

        // no duplicate relation of same type, checked both directions
        var exists = await db.PersonRelations.AnyAsync(b => b.Type == type
            && ((b.PersonAId == personAId && b.PersonBId == personBId)
             || (b.PersonAId == personBId && b.PersonBId == personAId)),
            cancellationToken);
        if (exists)
        {
            throw new InvalidOperationException("Eine Beziehung dieses Typs besteht bereits zwischen den beiden Personen.");
        }

        db.PersonRelations.Add(new PersonRelation
        {
            PersonAId = personAId,
            PersonBId = personBId,
            Type = type,
            Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
        });
        await db.SaveChangesAsync(cancellationToken);
        // relation affects the score of both persons
        await threat.NewCalculatePersonScoreAsync(personAId, cancellationToken);
        await threat.NewCalculatePersonScoreAsync(personBId, cancellationToken);
        await NotifyMentionsAsync(null, note, personAId, actor, cancellationToken);
    }

    public async Task UpdateAsync(string relationId, RelationType type, string? note, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var relation = await db.PersonRelations.FindAsync([relationId], cancellationToken)
            ?? throw new InvalidOperationException("Beziehung nicht gefunden.");
        await RequireMaySeeBothAsync(db, actor, relation, cancellationToken);
        if (relation.Type != type)
        {
            var duplicate = await db.PersonRelations.AnyAsync(r =>
                r.Id != relationId &&
                r.Type == type &&
                ((r.PersonAId == relation.PersonAId && r.PersonBId == relation.PersonBId) ||
                 (r.PersonAId == relation.PersonBId && r.PersonBId == relation.PersonAId)),
                cancellationToken);
            if (duplicate)
                throw new InvalidOperationException(
                    "Eine Beziehung dieses Typs besteht bereits zwischen den beiden Personen.");
        }
        bool typeChanged = relation.Type != type;
        var oldNote = relation.Note;
        relation.Type = type;
        relation.Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        await db.SaveChangesAsync(cancellationToken);
        // type change affects P4 score of both persons
        if (typeChanged)
        {
            await threat.NewCalculatePersonScoreAsync(relation.PersonAId, cancellationToken);
            await threat.NewCalculatePersonScoreAsync(relation.PersonBId, cancellationToken);
        }
        await NotifyMentionsAsync(oldNote, relation.Note, relation.PersonAId, actor, cancellationToken);
    }

    public async Task RemoveAsync(string relationId, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var b = await db.PersonRelations.FirstOrDefaultAsync(x => x.Id == relationId, cancellationToken);
        if (b is null)
        {
            return;
        }
        await RequireMaySeeBothAsync(db, actor, b, cancellationToken);
        var personAId = b.PersonAId;
        var personBId = b.PersonBId;
        db.PersonRelations.Remove(b);
        await db.SaveChangesAsync(cancellationToken);
        // relation affects the score of both persons
        await threat.NewCalculatePersonScoreAsync(personAId, cancellationToken);
        await threat.NewCalculatePersonScoreAsync(personBId, cancellationToken);
    }

    private static async Task RequireMaySeeBothAsync(AppDbContext db, ClaimsPrincipal actor, PersonRelation relation,
        CancellationToken cancellationToken)
    {
        await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(Person), relation.PersonAId, cancellationToken);
        await Permission.RequireMaySeeClassifiedAsync(db, actor, nameof(Person), relation.PersonBId, cancellationToken);
    }
}
