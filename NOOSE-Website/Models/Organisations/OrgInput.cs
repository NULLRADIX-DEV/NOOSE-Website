using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Models.Organisations;

/// <summary>What the forms of factions, person groups and parties share.</summary>
public interface IOrgInput
{
    string Name { get; set; }

    DocumentClassification? SecrecyLevel { get; set; }

    string? SecrecyReason { get; set; }

    IReadOnlyList<string>? SapAgentIds { get; set; }
}

/// <summary>What the member sheet of person groups and parties hands back.</summary>
public sealed record OrgMemberInput(string PersonId, string? NewPersonName, string? PersonName, string? Role, bool IsLead);
