using NOOSE_Website.Models.Common;

namespace NOOSE_Website.Models.Organisations;

/// <summary>What the forms of factions, person groups and parties share.</summary>
public interface IOrgInput : IClearanceInput
{
    string Name { get; set; }
}

/// <summary>What the member sheet of person groups and parties hands back.</summary>
public sealed record OrgMemberInput(string PersonId, string? NewPersonName, string? PersonName, string? Role, bool IsLead);
