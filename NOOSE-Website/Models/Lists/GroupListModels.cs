using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services.Lists;

namespace NOOSE_Website.Models.Lists;

/// <summary>Filters and paging of the person group list.</summary>
public sealed record GroupListQuery(ListRequest Request, ArchiveFilter Archive, GroupsKind? Kind, DocumentClassification? Secrecy = null);

/// <summary>One person group list row.</summary>
public sealed record GroupListRow(string Id, string CaseNumber, string Name, GroupsKind Kind, bool IsArchived,
    int MemberCount, string? TitleImagePhotoId, Classification Classification, DocumentClassification SecrecyLevel, RecencyLevel Level, DateTime Reference);
