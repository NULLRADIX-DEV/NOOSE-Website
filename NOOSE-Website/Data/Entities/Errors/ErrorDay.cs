using System.ComponentModel.DataAnnotations.Schema;

namespace NOOSE_Website.Data.Entities.Errors;

/// <summary>How often one error happened on one Berlin day.</summary>
[Table("FehlerTage")]
public class ErrorDay
{
    [Column("Nummer")]
    public string Number { get; set; } = string.Empty;

    [Column("Tag")]
    public DateOnly Day { get; set; }

    [Column("Anzahl")]
    public long Count { get; set; }
}
