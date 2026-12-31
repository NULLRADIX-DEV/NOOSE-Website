using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;

namespace NOOSE_Website.Components.Setup.Nr;

/// <summary>The automatic release of one kind of record while it is edited.</summary>
public sealed class PartnerRuleState
{
    /// <summary>Null releases nothing by itself.</summary>
    public PartnerRuleScope? Scope { get; set; }

    public bool IncludesChildren { get; set; }

    /// <summary>One state per kind of record, filled from the stored rules.</summary>
    public static Dictionary<string, PartnerRuleState> From(IReadOnlyCollection<PartnerRuleView> rules)
        => PartnerTabCatalog.All.ToDictionary(t => t.TypeKey, t => rules.FirstOrDefault(r => r.EntityType == t.TypeKey) is { } rule
            ? new PartnerRuleState { Scope = rule.Scope, IncludesChildren = rule.IncludesChildren }
            : new PartnerRuleState());

    public static List<PartnerRuleView> Views(IReadOnlyDictionary<string, PartnerRuleState> states)
        => states.Where(r => r.Value.Scope is not null)
            .Select(r => new PartnerRuleView(r.Key, r.Value.Scope!.Value, r.Value.IncludesChildren))
            .ToList();

    /// <summary>What can be released by itself for one kind of record.</summary>
    public static IEnumerable<PartnerRuleScope> ScopesFor(string typeKey) => typeKey switch
    {
        nameof(Faction) => [PartnerRuleScope.All, PartnerRuleScope.BadFactions],
        nameof(Person) => [PartnerRuleScope.All, PartnerRuleScope.BadFactionMembers],
        _ => [PartnerRuleScope.All],
    };
}
