using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Models.Abstractions;

/// <summary>One of the seven record types that carry their own clearance level.</summary>
/// <remarks>
/// Documents carry the same three legacy columns but read them differently: there <c>IsClassified</c> means
/// leadership-exclusive, here it means restricted at all, so they must not share a predicate on the old flags.
/// </remarks>
public interface IClassifiableRecord
{
    string Id { get; }

    DocumentClassification SecrecyLevel { get; }

    [Obsolete("Read SecrecyLevel; legacy mirror only.")]
    bool IsClassified { get; set; }

    [Obsolete("Read SecrecyLevel; legacy mirror only.")]
    bool IsTRUClassified { get; set; }

    [Obsolete("Read SecrecyLevel; legacy mirror only.")]
    bool IsHRBClassified { get; set; }
}
