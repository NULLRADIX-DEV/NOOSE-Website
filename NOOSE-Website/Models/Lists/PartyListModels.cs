using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services.Lists;

namespace NOOSE_Website.Models.Lists;

/// <summary>Filters and paging of the party list.</summary>
public sealed record PartyListQuery(ListRequest Request, ArchiveFilter Archive, DocumentClassification? Secrecy = null);

/// <summary>One party list row.</summary>
public sealed record PartyListRow(string Id, string CaseNumber, string Name, bool IsArchived, int MemberCount,
    string? TitleImagePhotoId, Classification Classification, DocumentClassification SecrecyLevel,
    RecencyLevel Level, DateTime Reference);
