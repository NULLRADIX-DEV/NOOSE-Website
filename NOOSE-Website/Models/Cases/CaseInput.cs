using NOOSE_Website.Data.Entities.Cases;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Models.Cases;

/// <summary>Form model for creating/editing a case record.</summary>
public class CaseInput : IClearanceInput
{
    public string Title { get; set; } = string.Empty;
    public string? Type { get; set; }
    public CaseStatus Status { get; set; } = CaseStatus.Open;
    public string? Description { get; set; }
    public string? Summary { get; set; }
    public string? ClosingNote { get; set; }
    public Classification Classification { get; set; } = Classification.Unknown;
    public string? ClassificationJustification { get; set; }
    public DocumentClassification? SecrecyLevel { get; set; }

    /// <summary>Why the secrecy level is loosened; required by the service when the audience widens.</summary>
    public string? SecrecyReason { get; set; }

    /// <summary>SAP list of the record; null leaves a stored list unchanged, an empty one is refused.</summary>
    public IReadOnlyList<string>? SapAgentIds { get; set; }

    /// <summary>Form model of a stored record.</summary>
    public static CaseInput From(Case r) => new()
    {
        Title = r.Title,
        Type = r.Type,
        Status = r.Status,
        Description = r.Description,
        Summary = r.Summary,
        ClosingNote = r.ClosingNote,
        Classification = r.Classification,
        SecrecyLevel = r.SecrecyLevel,
    };
}
