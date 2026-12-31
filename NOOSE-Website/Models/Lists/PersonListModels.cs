using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.People;
using NOOSE_Website.Services.Lists;

namespace NOOSE_Website.Models.Lists;

/// <summary>Filters and paging of the people list.</summary>
public sealed record PersonListQuery(ListRequest Request, ArchiveFilter Archive, Classification? Classification,
    RecencyLevel? Recency, KeeperFilter? Keeper, string? ActingAgentId,
    DocumentClassification? Secrecy = null, bool? Wanted = null);

/// <summary>One people list row.</summary>
public sealed record PersonListRow(string Id, string CaseNumber, string Name, bool IsArchived,
    IReadOnlyList<string> Aliases, LifeStatus LifeStatus, DateTime? DeadUntil, LifeStatus EffectiveLifeStatus,
    Classification Classification, int? ThreatScore, int? ThreatConfidence, DocumentClassification SecrecyLevel, RecencyLevel Recency, DateTime Reference, string? KeeperId, string? DeputyId);
