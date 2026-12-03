using NOOSE_Website.Data.Entities.Recruiting;
using System.ComponentModel.DataAnnotations.Schema;

namespace NOOSE_Website.Data.Entities.Personnel;

/// <summary>A question drawn for one pool attempt; old rows are the history.</summary>
[Table("AgentTestGezogeneFragen")]
public class AgentTestDrawnQuestion
{
    public string Id { get; set; } = Guid.NewGuid().ToString();

    public string AssignmentId { get; set; } = string.Empty;
    public AgentTestAssignment? Assignment { get; set; }

    public string QuestionId { get; set; } = string.Empty;
    public BewerbungTestQuestion? Question { get; set; }

    [Column("Versuch")]
    public int Attempt { get; set; }

    [Column("Sortierung")]
    public int Sorting { get; set; }

    [Column("GezogenAm")]
    public DateTime DrawnAt { get; set; }
}
