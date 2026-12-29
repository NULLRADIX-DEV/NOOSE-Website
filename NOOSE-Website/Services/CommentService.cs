using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Models.Common;

namespace NOOSE_Website.Services;

public class CommentService(IDbContextFactory<AppDbContext> dbFactory, INotificationService notifications) : ICommentService
{
    public async Task<List<Comment>> GetForRecordAsync(string entityType, string entityId, ViewerScope scope, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await Visibility.IsRecordVisibleAsync(db, entityType, entityId, scope, cancellationToken))
        {
            return new();
        }

        var comments = await db.Comments
            .Where(k => k.EntityType == entityType && k.EntityId == entityId)
            .OrderByDescending(k => k.CreatedAt)
            .ToListAsync(cancellationToken);
        if (scope.PartnerAgency is { } agency)
        {
            comments = await PartnerVisibility.FilterChildrenAsync(db, entityType, entityId, nameof(Comment), comments, c => c.Id, agency, scope.MeId, cancellationToken);
        }
        return comments;
    }

    public async Task<Comment> CreateAsync(string entityType, string entityId, string text, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        // the quick capture writes from the header, far from the panel that hides itself
        Permission.RequireWriteAccess(actor);
        text = (text ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new InvalidOperationException("Die Notiz darf nicht leer sein.");
        }

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        // visibility check
        if (!await Visibility.IsRecordVisibleAsync(db, entityType, entityId, ViewerScope.From(actor), cancellationToken))
        {
            throw new UnauthorizedAccessException("Diese Akte ist für dich nicht zugänglich.");
        }
        var comment = new Comment
        {
            EntityType = entityType,
            EntityId = entityId,
            Text = text,
            AuthorName = actor.GetCodename(),
        };
        db.Comments.Add(comment);
        await db.SaveChangesAsync(cancellationToken);

        // notify mentions
        try
        {
            var who = string.IsNullOrWhiteSpace(actor.GetCodename()) ? "Ein Agent" : actor.GetCodename();
            await notifications.NotifyMentionedAsync(text, $"{who} hat dich in einer Notiz erwähnt.",
                SearchNavigation.For(entityType, entityId), entityType, entityId, actor, cancellationToken, nameof(Comment));
        }
        catch { /* best effort */ }

        return comment;
    }

    public async Task<Comment> EditAsync(string commentId, string text, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireWriteAccess(actor);
        text = (text ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new InvalidOperationException("Die Notiz darf nicht leer sein.");
        }

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var comment = await db.Comments.FirstOrDefaultAsync(k => k.Id == commentId, cancellationToken);
        if (comment is null)
        {
            throw new InvalidOperationException("Die Notiz wurde nicht gefunden.");
        }

        // author only; an unowned row belongs to nobody, so a null match must not open it
        if (comment.CreatedById is null || comment.CreatedById != actor.GetAgentId())
        {
            throw new UnauthorizedAccessException("Nur eigene Notizen können bearbeitet werden.");
        }

        // the record may have been classified since the comment was written
        if (!await Visibility.IsRecordVisibleAsync(db, comment.EntityType, comment.EntityId, ViewerScope.From(actor), cancellationToken))
        {
            throw new UnauthorizedAccessException("Diese Akte ist für dich nicht zugänglich.");
        }

        var oldText = comment.Text;
        if (oldText == text)
        {
            return comment;
        }
        MessageVersions.Keep(db, comment);
        comment.Text = text;
        await db.SaveChangesAsync(cancellationToken);

        await MentionNotify.DeltaAsync(notifications, oldText, text, "einer Notiz",
            comment.EntityType, comment.EntityId, actor, cancellationToken, childType: nameof(Comment));

        return comment;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<MessageWording>> GetVersionsAsync(string commentId, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        // internal writers only
        Permission.RequireWriteAccess(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var comment = await db.Comments.AsNoTracking().FirstOrDefaultAsync(k => k.Id == commentId, cancellationToken);
        return comment is null
            || !await Visibility.IsRecordVisibleAsync(db, comment.EntityType, comment.EntityId, ViewerScope.From(actor), cancellationToken)
            ? []
            : await MessageVersions.ReadAsync(db, comment, cancellationToken);
    }

    public async Task DeleteAsync(string commentId, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var comment = await db.Comments.FirstOrDefaultAsync(k => k.Id == commentId, cancellationToken);
        if (comment is null)
        {
            return;
        }
        // author or leadership
        if (!actor.IsLeadership() && comment.CreatedById != actor.GetAgentId())
        {
            throw new UnauthorizedAccessException("Diese Notiz darf nur der Verfasser oder die Führung löschen.");
        }
        await Permission.RequireMaySeeClassifiedAsync(db, actor, comment.EntityType, comment.EntityId, cancellationToken);
        db.Comments.Remove(comment); // soft delete
        await db.SaveChangesAsync(cancellationToken);
    }
}
