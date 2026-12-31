using NOOSE_Website.Models.Groups;
using NOOSE_Website.Models.Parties;

namespace NOOSE_Website.Models.Organisations;

/// <summary>When an organisation editor holds something worth keeping, and what it needs to save.</summary>
public static class OrgEditorRules
{
    public const string NameMissing = "Ohne Namen geht es nicht.";

    public static string? NameProblem(IOrgInput input)
        => string.IsNullOrWhiteSpace(input.Name) ? NameMissing : null;

    public static bool IsDirty(PersonGroupInput input, PersonGroupInput loaded)
        => PersonGroupFieldFormat.All.Any(f => PersonGroupFieldFormat.Of(f, input) != PersonGroupFieldFormat.Of(f, loaded))
            || input.Classification != loaded.Classification
            || input.Members.Count != loaded.Members.Count;

    public static bool IsDirty(PartyInput input, PartyInput loaded)
        => PartyFieldFormat.All.Any(f => PartyFieldFormat.Of(f, input) != PartyFieldFormat.Of(f, loaded))
            || input.Classification != loaded.Classification
            || input.Members.Count != loaded.Members.Count;

    /// <summary>True when the same person or the same new name is already in the list.</summary>
    public static bool IsListed(IEnumerable<(string PersonId, string? NewName)> members, OrgMemberInput added)
        => members.Any(m => (!string.IsNullOrWhiteSpace(added.PersonId) && m.PersonId == added.PersonId)
            || (!string.IsNullOrWhiteSpace(added.NewPersonName)
                && string.Equals(m.NewName, added.NewPersonName, StringComparison.OrdinalIgnoreCase)));
}
