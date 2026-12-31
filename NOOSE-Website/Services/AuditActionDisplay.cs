using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Services;

/// <summary>Label per audit action; shared by the log filter and the change log.</summary>
public static class AuditActionDisplay
{
    /// <summary>Actions the log filter offers, in reading order.</summary>
    public static readonly AuditAction[] All =
    [
        AuditAction.Created, AuditAction.Modified, AuditAction.Deleted, AuditAction.Restored,
        AuditAction.Archived, AuditAction.Unarchived, AuditAction.Justified,
    ];

    /// <summary>German label for an action.</summary>
    public static string Name(AuditAction action) => action switch
    {
        AuditAction.Created => "Erstellt",
        AuditAction.Modified => "Geändert",
        AuditAction.Deleted => "Gelöscht",
        AuditAction.Restored => "Wiederhergestellt",
        AuditAction.Archived => "Archiviert",
        AuditAction.Unarchived => "Aus dem Archiv geholt",
        AuditAction.Justified => "Begründung",
        _ => action.ToString(),
    };
}
