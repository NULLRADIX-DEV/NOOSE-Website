using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.LeadDesk;

/// <summary>What a new account becomes: an agent with rank and unit, or a partner.</summary>
public sealed class ReleaseDraft(Division home, Rank rank)
{
    private Rank _rank = rank;

    /// <summary>A rank below a threshold drops what it may not hold, so the release cannot fail on save.</summary>
    public Rank Rank
    {
        get => _rank;
        set
        {
            _rank = value;
            if (!AdministrationOpen)
            {
                Administration = false;
            }
            if (!DepartmentOpen)
            {
                Department = null;
            }
            if (!DivisionRules.MayHold(Home, _rank))
            {
                Home = Division.Id;
            }
        }
    }

    public Division Home { get; set; } = home;

    public Department? Department { get; set; }

    public bool Administration { get; set; }

    /// <summary>Set for a release as partner.</summary>
    public PartnerAgency? Partner { get; set; }

    public string? UnitId { get; set; }

    public bool UnitLead { get; set; }

    public string? MentorId { get; set; }

    public bool AdministrationOpen => AdministrationMembershipRules.MayHold(_rank);

    public bool DepartmentOpen => DepartmentRules.MayHold(_rank);

    /// <summary>What the form starts with; without a division picker it is the actor's own.</summary>
    public static ReleaseDraft Start(PromotionStanding standing, bool mayPickDivision)
    {
        var home = mayPickDivision ? Division.Id : PromotionRules.ReleaseDivision(standing);
        var first = PromotionRules.AssignableRanks(standing, home, null)
            .Cast<Rank?>().FirstOrDefault(r => DivisionRules.MayHold(home, r)) ?? Rank.Trainee;
        return new ReleaseDraft(home, first);
    }

    /// <summary>Ranks the actor may release this account as.</summary>
    public IReadOnlyList<Rank> Ranks(PromotionStanding standing, bool mayPickDivision)
        => PromotionRules.AssignableRanks(standing, Home, null)
            .Where(r => mayPickDivision || DivisionRules.MayHold(Home, r)).ToList();

    /// <summary>What is still missing, in words.</summary>
    public string? Missing(bool mayAssignDepartment, bool anyRank)
        => Partner is not null ? (UnitId is null ? "Wähle zuerst die Einheit." : null)
            : !anyRank ? "Mit deinem Dienstgrad kannst du hier keinen Dienstgrad vergeben."
            : mayAssignDepartment && DepartmentRules.IsRequired(_rank) && Department is null ? "Zu diesem Dienstgrad gehört ein Department." : null;

    /// <summary>What happens on saving.</summary>
    public string Sentence(string name, PartnerUnitView? unit)
    {
        if (Partner is not null)
        {
            return unit is null ? $"{name} wird Partner und liest nur, was freigegeben ist."
                : $"{name} wird Partner ({PartnerAgencyDisplay.Name(unit.Agency)}, {unit.Name}{(UnitLead ? ", Leitung" : string.Empty)}) und liest nur, was freigegeben ist.";
        }
        var extras = new[] { DivisionDisplay.Short(Home), Department is { } department ? DepartmentDisplay.Short(department) : null,
            Administration ? AdministrationMembershipRules.ColumnLabel : null }.OfType<string>();
        return $"{name} wird {RankDisplay.Name(_rank, Home)} ({string.Join(", ", extras)}).";
    }
}
