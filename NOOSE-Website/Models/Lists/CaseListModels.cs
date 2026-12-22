using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services.Lists;

namespace NOOSE_Website.Models.Lists;

/// <summary>Filters and paging of the case list.</summary>
public sealed record CaseListQuery(ListRequest Request, ArchiveFilter Archive, CaseStatus? Status,
    Classification? Classification, RecencyLevel? Recency,
    DocumentClassification? Secrecy = null);

/// <summary>One case list row.</summary>
public sealed record CaseListRow(string Id, string CaseNumber, string Title, string Type, CaseStatus Status,
    Classification Classification, DocumentClassification SecrecyLevel, bool IsArchived,
    RecencyLevel Level, DateTime Reference);
