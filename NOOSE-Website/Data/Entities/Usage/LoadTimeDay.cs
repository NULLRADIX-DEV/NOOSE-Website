using System.ComponentModel.DataAnnotations.Schema;
using NOOSE_Website.Services.Usage;

namespace NOOSE_Website.Data.Entities.Usage;

/// <summary>Page load timings of one Berlin day, one page and one build, counted into one time band.</summary>
/// <remarks>Not auditable on purpose: no agent, record or time of day.</remarks>
[Table("LadezeitTage")]
public class LoadTimeDay
{
    [Column("Tag")]
    public DateOnly Day { get; set; }

    [Column("Art")]
    public LoadTimeKind Kind { get; set; }

    /// <summary>Route template of the page, plus the section slug for a section switch; never an id.</summary>
    [Column("Schluessel")]
    public string Key { get; set; } = string.Empty;

    [Column("Build")]
    public string Build { get; set; } = string.Empty;

    /// <summary>Index into <see cref="LoadTimeRules.Bands"/> of the ready time.</summary>
    [Column("Stufe")]
    public int Band { get; set; }

    [Column("Anzahl")]
    public long Count { get; set; }

    [Column("SummeFertigMs")]
    public long ReadyMsSum { get; set; }

    [Column("SummeErsteMs")]
    public long FirstMsSum { get; set; }

    [Column("SummeAbfragen")]
    public long QueriesSum { get; set; }

    [Column("SummeDbMs")]
    public long DbMsSum { get; set; }
}
