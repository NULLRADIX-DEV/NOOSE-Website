using System.ComponentModel.DataAnnotations.Schema;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Data.Entities.Errors;

/// <summary>One unexpected error under its number, however often it happened.</summary>
/// <remarks>Not auditable on purpose: no agent, record or value of a request.</remarks>
[Table("Fehlergruppen")]
public class ErrorGroup
{
    [Column("Nummer")]
    public string Number { get; set; } = string.Empty;

    [Column("Typ")]
    public string Type { get; set; } = string.Empty;

    [Column("Ort")]
    public string Place { get; set; } = string.Empty;

    [Column("Text")]
    public string Text { get; set; } = string.Empty;

    [Column("Aufrufkette")]
    public string Trace { get; set; } = string.Empty;

    /// <summary>Route template of the page; never an id.</summary>
    [Column("Seite")]
    public string? Page { get; set; }

    [Column("ErstmalsAm")]
    public DateTime FirstSeenUtc { get; set; }

    [Column("ErstmalsFassung")]
    public string FirstBuild { get; set; } = string.Empty;

    [Column("ZuletztAm")]
    public DateTime LastSeenUtc { get; set; }

    [Column("ZuletztFassung")]
    public string LastBuild { get; set; } = string.Empty;

    [Column("Status")]
    public ErrorStatus Status { get; set; }

    /// <summary>Build the error was last seen in when it was marked done.</summary>
    [Column("ErledigtFassung")]
    public string? ResolvedBuild { get; set; }

    /// <summary>True once a done error showed up again in a newer build.</summary>
    [Column("WiederDa")]
    public bool Returned { get; set; }
}
