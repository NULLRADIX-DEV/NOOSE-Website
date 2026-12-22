using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Models.Abstractions;

/// <summary>One of the nine record types that carry their own clearance level.</summary>
public interface IClassifiableRecord
{
    string Id { get; }

    DocumentClassification SecrecyLevel { get; }
}
