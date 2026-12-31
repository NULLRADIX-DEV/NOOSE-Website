using NOOSE_Website.Models.Abstractions;
using NOOSE_Website.Models.Enums;
using System.ComponentModel.DataAnnotations.Schema;

namespace NOOSE_Website.Data.Entities.Recruiting;

/// <summary>One job on the career page; the Administration Division writes it.</summary>
[Table("Stellenausschreibungen")]
public class JobPosting : IAuditable
{
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>Address segment; fixed at creation, so shared links stay valid.</summary>
    [Column("Kurzname")]
    public string Slug { get; set; } = string.Empty;

    [Column("Titel")]
    public string Title { get; set; } = string.Empty;

    [Column("Kurztext")]
    public string? Summary { get; set; }

    [Column("Art")]
    public JobPostingKind Kind { get; set; }

    [Column("Zielgruppe")]
    public JobAudience Audience { get; set; }

    public JobPostingStatus Status { get; set; }

    [Column("Einheit")]
    public string? Unit { get; set; }

    [Column("Standort")]
    public string? Location { get; set; }

    [Column("Dauer")]
    public string? Duration { get; set; }

    [Column("Verguetung")]
    public string? Pay { get; set; }

    /// <summary>Last day to apply; null without a deadline.</summary>
    [Column("Frist")]
    public DateTime? Deadline { get; set; }

    /// <summary>One line each, like the two lists below.</summary>
    [Column("Aufgaben")]
    public string? Tasks { get; set; }

    [Column("Auswahlschritte")]
    public string? Steps { get; set; }

    [Column("Angebot")]
    public string? Offer { get; set; }

    /// <summary>Requirements as JSON; read through <c>JobPostingRules.Requirements</c>.</summary>
    [Column("AnforderungenJson")]
    public string? RequirementsJson { get; set; }

    [Column("Reihenfolge")]
    public int Sorting { get; set; }

    [Column("VeroeffentlichtAm")]
    public DateTime? PublishedAt { get; set; }

    [Column("ErstelltAm")]
    public DateTime CreatedAt { get; set; }
    [Column("ErstelltVonId")]
    public string? CreatedById { get; set; }
    [Column("GeaendertAm")]
    public DateTime? ModifiedAt { get; set; }
    [Column("GeaendertVonId")]
    public string? ModifiedById { get; set; }
}
