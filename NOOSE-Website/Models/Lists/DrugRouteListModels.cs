using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services.Lists;

namespace NOOSE_Website.Models.Lists;

/// <summary>Filters and paging of the drug route list.</summary>
public sealed record DrugRouteListQuery(ListRequest Request, ArchiveFilter Archive, DocumentClassification? Secrecy = null);

/// <summary>One drug route list row.</summary>
public sealed record DrugRouteListRow(string Id, string CaseNumber, string Designation, string? Substance, string Group,
    string? FactionId, string? FactionName, int StationCount, string? TitleImagePhotoId, Classification Classification,
    DocumentClassification SecrecyLevel, DateTime Reference, bool IsArchived);
