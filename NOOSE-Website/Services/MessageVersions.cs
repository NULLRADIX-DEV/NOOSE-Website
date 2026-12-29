using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Administration;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Feedback;
using NOOSE_Website.Data.Entities.Public;
using NOOSE_Website.Data.Entities.Recruiting;
using NOOSE_Website.Data.Entities.Taskforces;
using NOOSE_Website.Models.Abstractions;
using NOOSE_Website.Models.Common;

namespace NOOSE_Website.Services;

/// <summary>Keeps and reads the earlier wordings of messages; the caller checks the rights.</summary>
public static class MessageVersions
{
    /// <summary>Adds the present wording to the history; call it before the text changes. The save itself stamps the message.</summary>
    /// <param name="standingSince">UTC time of the present wording, if not the last change of the row.</param>
    public static void Keep(AppDbContext db, IEditableMessage message, DateTime? standingSince = null)
    {
        var now = DateTime.UtcNow;
        var written = standingSince ?? message.ModifiedAt ?? message.CreatedAt;
        if (message is TaskforceMessage)
        {
            db.TaskforceMessageVersions.Add(new TaskforceMessageVersion { MessageId = message.Id, Text = message.Text, WrittenAt = written, ReplacedAt = now });
        }
        else
        {
            var version = new MessageVersion { Text = message.Text, IsHtml = message.IsHtml, WrittenAt = written, ReplacedAt = now };
            Attach(version, message);
            db.MessageVersions.Add(version);
        }
    }

    /// <summary>The present wording, then the earlier ones, newest first; empty when unchanged.</summary>
    public static async Task<IReadOnlyList<MessageWording>> ReadAsync(AppDbContext db, IEditableMessage message, CancellationToken cancellationToken = default)
    {
        var id = message.Id;
        var earlier = message is TaskforceMessage
            ? await db.TaskforceMessageVersions.AsNoTracking()
                .Where(v => v.MessageId == id)
                .OrderByDescending(v => v.ReplacedAt)
                .Select(v => new MessageWording(v.Text, false, v.WrittenAt, v.ReplacedAt))
                .ToListAsync(cancellationToken)
            : await Of(db.MessageVersions.AsNoTracking(), message, id)
                .OrderByDescending(v => v.ReplacedAt)
                .Select(v => new MessageWording(v.Text, v.IsHtml, v.WrittenAt, v.ReplacedAt))
                .ToListAsync(cancellationToken);
        return earlier.Count == 0
            ? []
            : [new MessageWording(message.Text, message.IsHtml, earlier[0].ReplacedAt!.Value, null), .. earlier];
    }

    private static void Attach(MessageVersion version, IEditableMessage message)
    {
        switch (message)
        {
            case BewerbungMessage:
                version.ApplicationMessageId = message.Id;
                break;
            case TicketNachricht:
                version.TicketMessageId = message.Id;
                break;
            case HinweisNachricht:
                version.TipMessageId = message.Id;
                break;
            case AdministrationMessage:
                version.AdministrationMessageId = message.Id;
                break;
            case Comment:
                version.CommentId = message.Id;
                break;
            case Feedback:
                version.FeedbackId = message.Id;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(message), message.GetType().Name, null);
        }
    }

    private static IQueryable<MessageVersion> Of(IQueryable<MessageVersion> versions, IEditableMessage message, string id) => message switch
    {
        BewerbungMessage => versions.Where(v => v.ApplicationMessageId == id),
        TicketNachricht => versions.Where(v => v.TicketMessageId == id),
        HinweisNachricht => versions.Where(v => v.TipMessageId == id),
        AdministrationMessage => versions.Where(v => v.AdministrationMessageId == id),
        Comment => versions.Where(v => v.CommentId == id),
        Feedback => versions.Where(v => v.FeedbackId == id),
        _ => throw new ArgumentOutOfRangeException(nameof(message), message.GetType().Name, null),
    };
}
