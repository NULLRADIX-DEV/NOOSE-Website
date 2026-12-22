using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services.Lists;

namespace NOOSE_Website.Models.Lists;

/// <summary>Filters and paging of the faction list.</summary>
public sealed record FactionListQuery(ListRequest Request, ArchiveFilter Archive, Classification? Classification,
    RecencyLevel? Recency, bool BadFactionsOnly,
    DocumentClassification? Secrecy = null);

/// <summary>One faction list row.</summary>
public sealed record FactionListRow(string Id, string CaseNumber, string Name, string Kind, bool IsBadFaction,
    bool IsArchived, int MemberCount, string? TitleImagePhotoId, Classification Classification, int? ThreatScore,
    int? ThreatConfidence, HazardLevel Hazard, DocumentClassification SecrecyLevel,
    RecencyLevel Level, DateTime Reference, FactionRecencyFacet OldestFacet);
