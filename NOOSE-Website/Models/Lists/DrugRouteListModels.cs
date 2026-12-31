using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services.Lists;

namespace NOOSE_Website.Models.Lists;

/// <summary>Filters and paging of the drug route list.</summary>
/// <param name="Category">Id of a category, or the key for routes without one; null means all.</param>
public sealed record DrugRouteListQuery(ListRequest Request, ArchiveFilter Archive, DocumentClassification? Secrecy = null,
    string? Category = null);

/// <summary>One drug route list row.</summary>
public sealed record DrugRouteListRow(string Id, string CaseNumber, string Designation, string? Substance, string Group,
    string? FactionId, string? FactionName, int StationCount, string? TitleImagePhotoId, Classification Classification,
    DocumentClassification SecrecyLevel, DateTime Reference, bool IsArchived, string? Category = null);
