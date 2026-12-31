namespace NOOSE_Website.Models.Enums;

/// <summary>Category of an investigation lead (drives grouping and wording).</summary>
public enum LeadKind
{
    /// <summary>Two records likely connected (shared neighbours) but not yet linked.</summary>
    LinkPrediction = 0,

    /// <summary>A conflict edge appeared recently.</summary>
    NewConflict = 1,

    /// <summary>A high-classification record whose data has gone stale.</summary>
    StaleHighClassification = 2,

    /// <summary>Two person records that look like the same person (name, alias or phone).</summary>
    Duplicate = 3,
}
