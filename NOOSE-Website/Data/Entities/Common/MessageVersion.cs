using System.ComponentModel.DataAnnotations.Schema;

namespace NOOSE_Website.Data.Entities.Common;

/// <summary>An earlier wording of a message; written once when its author changes it.</summary>
/// <remarks>Exactly one of the references is set, and the row goes with the message it points at.</remarks>
[Table("NachrichtFassungen")]
public class MessageVersion
{
    public string Id { get; set; } = Guid.NewGuid().ToString();

    [Column("BewerbungNachrichtId")]
    public string? ApplicationMessageId { get; set; }

    [Column("TicketNachrichtId")]
    public string? TicketMessageId { get; set; }

    [Column("HinweisNachrichtId")]
    public string? TipMessageId { get; set; }

    [Column("AdminChatId")]
    public string? AdministrationMessageId { get; set; }

    [Column("KommentarId")]
    public string? CommentId { get; set; }

    public string? FeedbackId { get; set; }

    /// <summary>The wording as it was stored, mention tokens included.</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>True for sanitized rich text; plain text otherwise.</summary>
    [Column("IstHtml")]
    public bool IsHtml { get; set; }

    /// <summary>UTC time from which this wording stood.</summary>
    [Column("VerfasstAm")]
    public DateTime WrittenAt { get; set; }

    /// <summary>UTC time at which the next wording took its place.</summary>
    [Column("ErsetztAm")]
    public DateTime ReplacedAt { get; set; }
}
