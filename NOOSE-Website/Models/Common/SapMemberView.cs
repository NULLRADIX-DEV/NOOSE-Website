namespace NOOSE_Website.Models.Common;

/// <summary>One agent on the SAP list of a record.</summary>
public sealed record SapMemberView(string AgentId, string Codename, DateTime GrantedAt);
