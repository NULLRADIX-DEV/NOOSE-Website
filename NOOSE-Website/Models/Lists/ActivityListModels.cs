using NOOSE_Website.Models.Activities;
using NOOSE_Website.Services.Lists;

namespace NOOSE_Website.Models.Lists;

/// <summary>Filters and paging of the activity list; the dates are local calendar days.</summary>
public sealed record ActivityListQuery(ListRequest Request, DateTime? From, DateTime? To, string? OwnerId, string? Kind);

/// <summary>One activity list row.</summary>
public sealed record ActivityListRow(string Id, string Title, string? Kind, DateTime ActivityDate, string? OwnerId,
    string OwnerName, IReadOnlyList<AgentActivityOrgRef> Orgs);
