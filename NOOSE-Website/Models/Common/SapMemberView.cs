namespace NOOSE_Website.Models.Common;

/// <summary>One agent on the SAP list of a record.</summary>
/// <param name="Selectable">False for a member who left or was blocked; stays listed until someone removes it.</param>
public sealed record SapMemberView(string AgentId, string Codename, DateTime GrantedAt, bool Selectable = true);
