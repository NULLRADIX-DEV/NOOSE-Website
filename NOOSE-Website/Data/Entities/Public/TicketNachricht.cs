using NOOSE_Website.Models.Abstractions;
using NOOSE_Website.Models.Enums;
using System.ComponentModel.DataAnnotations.Schema;

namespace NOOSE_Website.Data.Entities.Public;

/// <summary>A ticket message; either the internal note thread or the conversation with the citizen (by audience).</summary>
/// <remarks>
/// One table, two threads, exactly like <see cref="HinweisNachricht"/>. <see cref="AuthorAgentId"/> is set on internal
/// rows only — a citizen-facing row structurally carries no agent, so the outward projection has nothing to strip and
/// cannot forget to. Outside, every agency line reads as the constant sender.
/// </remarks>
[Table("TicketNachrichten")]
public class TicketNachricht : IEditableMessage, ISoftDelete
{
    public string Id { get; set; } = Guid.NewGuid().ToString();

    [Column("TicketId")]
    public string TicketId { get; set; } = string.Empty;
    public Ticket? Ticket { get; set; }

    [Column("Zielgruppe")]
    public TicketMessageAudience Audience { get; set; }

    [Column("Text")]
    public string Text { get; set; } = string.Empty;

    /// <summary>True when the citizen wrote it; only meaningful for the citizen audience.</summary>
    [Column("VonBuerger")]
    public bool AuthorIsCitizen { get; set; }

    /// <summary>True for sanitized rich text from the desk; plain text otherwise.</summary>
    [Column("IstHtml")]
    public bool IsHtml { get; set; }

    /// <summary>Written by the system, not by the account it is stamped with; nobody changes it.</summary>
    [Column("IstAutomatisch")]
    public bool IsAutomatic { get; set; }

    /// <summary>Internal thread only; a citizen-facing row leaves this null.</summary>
    [Column("AutorAgentId")]
    public string? AuthorAgentId { get; set; }
    public Agent? AuthorAgent { get; set; }

    /// <summary>Server-assigned file name of the attachment; null when the line carries none.</summary>
    [Column("Anhang")]
    public string? AttachmentFileName { get; set; }

    /// <summary>The sender's own file name, for display only; it is content and stays out of the audit row.</summary>
    [Column("AnhangName")]
    public string? AttachmentOriginalName { get; set; }

    [Column("AnhangTyp")]
    public string? AttachmentContentType { get; set; }

    [Column("ErstelltAm")]
    public DateTime CreatedAt { get; set; }
    [Column("ErstelltVonId")]
    public string? CreatedById { get; set; }
    [Column("GeaendertAm")]
    public DateTime? ModifiedAt { get; set; }
    [Column("GeaendertVonId")]
    public string? ModifiedById { get; set; }

    [Column("IstGeloescht")]
    public bool IsDeleted { get; set; }
    [Column("GeloeschtAm")]
    public DateTime? DeletedAt { get; set; }
    [Column("GeloeschtVonId")]
    public string? DeletedById { get; set; }
}
