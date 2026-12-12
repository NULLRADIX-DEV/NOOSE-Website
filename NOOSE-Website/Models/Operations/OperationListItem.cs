using NOOSE_Website.Data.Entities.Operations;

namespace NOOSE_Website.Models.Operations;

/// <summary>An operations-list row: the record and its involved agents, leads first.</summary>
public sealed record OperationListItem(Operation Operation, IReadOnlyList<OperationListAgent> Agents);

/// <summary>An involved agent as the list shows it.</summary>
public sealed record OperationListAgent(string AgentId, string Codename, bool IsInvestigationLead);
