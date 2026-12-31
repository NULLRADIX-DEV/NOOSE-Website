using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Models.Common;

/// <summary>The clearance fields every record form carries.</summary>
public interface IClearanceInput
{
    DocumentClassification? SecrecyLevel { get; set; }

    string? SecrecyReason { get; set; }

    IReadOnlyList<string>? SapAgentIds { get; set; }
}
