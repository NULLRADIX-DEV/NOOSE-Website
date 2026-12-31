using System.ComponentModel.DataAnnotations.Schema;

namespace NOOSE_Website.Data.Entities.Taskforces;

/// <summary>An earlier wording of a chat message; written once when its author changes it.</summary>
[Table("TaskforceNachrichtFassungen")]
public class TaskforceMessageVersion
{
    public string Id { get; set; } = Guid.NewGuid().ToString();

    [Column("NachrichtId")]
    public string MessageId { get; set; } = string.Empty;
    public TaskforceMessage? Message { get; set; }

    /// <summary>Raw text incl. inline @{Type:Id} mention tokens.</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>UTC time from which this wording stood.</summary>
    [Column("VerfasstAm")]
    public DateTime WrittenAt { get; set; }

    /// <summary>UTC time at which the next wording took its place.</summary>
    [Column("ErsetztAm")]
    public DateTime ReplacedAt { get; set; }
}
