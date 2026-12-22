using System.Security.Claims;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Authorization;

/// <summary>What a viewer may read and assign on clearance levels; the one rule behind every record read.</summary>
/// <param name="SeesAll">Board, admin or read-only supervision: sees every level.</param>
/// <param name="IsInternal">An in-house account with a rank, the audience of FAP.</param>
/// <param name="HasRap">Holds the Rescue Access Program.</param>
/// <param name="HasAap">Holds the Administrative Access Program.</param>
/// <param name="Department">Department of the viewer, null while none is assigned.</param>
/// <param name="MayAssignEap">May put a record on EAP.</param>
/// <param name="MaySetSap">May put a record on SAP.</param>
/// <param name="MeId">Agent id of the viewer.</param>
/// <param name="MayWrite">May write at all; trailing and false by default, so a bare scope offers only Open.</param>
/// <param name="ChannelOnly">Reads on behalf of a Discord channel: a SAP list the agent is on counts for nothing.</param>
public readonly record struct ClearanceScope(
    bool SeesAll, bool IsInternal, bool HasRap, bool HasAap, Department? Department,
    bool MayAssignEap, bool MaySetSap, string? MeId, bool MayWrite = false, bool ChannelOnly = false)
{
    // open levels first
    private static readonly DocumentClassification[] PickerOrder =
    [
        DocumentClassification.None,
        DocumentClassification.Fap,
        DocumentClassification.Leadership,
        DocumentClassification.Tru,
        DocumentClassification.Hrb,
        DocumentClassification.Sap,
        DocumentClassification.DepartmentDoa,
        DocumentClassification.DepartmentGiu,
        DocumentClassification.DepartmentCiu,
    ];

    /// <summary>Any agent of the FIB without a program, department or list: Open and FAP only.</summary>
    /// <remarks>For a figure without a viewer. One that reaches partners or the public takes the default scope, Open only.</remarks>
    public static ClearanceScope Everyone { get; } = new(false, IsInternal: true, false, false, null, false, false, null);

    /// <summary>Reads some level beyond FAP; a SAP list the viewer is on is not known here.</summary>
    public bool SeesRestricted => SeesAll || (IsInternal && (HasRap || HasAap || Department is not null));

    /// <summary>What decides the readable levels, for cache keys; the agent id stands for the SAP lists.</summary>
    public string CacheKey => SeesAll ? "all"
        : !IsInternal ? "open"
        : $"{(ChannelOnly ? "c" : "")}{(HasRap ? "r" : "-")}{(HasAap ? "a" : "-")}{(Department is { } d ? ((int)d).ToString() : "-")}:{MeId}";

    /// <summary>The same levels for a shared figure; the agent id stays only for someone on a SAP list.</summary>
    public ClearanceScope Shared(bool onSapList) => new(SeesAll, IsInternal, HasRap, HasAap, Department,
        MayAssignEap: false, MaySetSap: false, MeId: onSapList && IsInternal && !SeesAll ? MeId : null, ChannelOnly: ChannelOnly);

    /// <summary>Derives the scope from the signed-in agent's claims.</summary>
    public static ClearanceScope From(ClaimsPrincipal user, DateTime utcNow)
    {
        var meId = user.GetAgentId();
        if (user.IsPartner())
        {
            // fail closed
            return new ClearanceScope(false, false, false, false, null, false, false, meId);
        }
        if (user.ReadsForChannel())
        {
            return Everyone with
            {
                // whoever sees all keeps FAP, rank or not
                IsInternal = (user.IsInternalAgent() && user.GetRank() is not null) || user.IsAdmin() || user.IsOnlyReader(),
                MeId = meId,
                MayWrite = user.MayWrite(),
                ChannelOnly = true,
            };
        }
        return new ClearanceScope(
            SeesAll: user.IsBoard() || user.IsAdmin() || user.IsOnlyReader(),
            IsInternal: user.IsInternalAgent() && user.GetRank() is not null,
            HasRap: user.IsTRU() || user.HoldsProgram(ClearanceProgram.Rap, utcNow),
            HasAap: user.IsHRB() || user.HoldsProgram(ClearanceProgram.Aap, utcNow),
            Department: user.GetDepartment(),
            MayAssignEap: user.IsBoard() || user.IsAdmin(),
            MaySetSap: user.IsLeadership() || user.IsAdmin(),
            MeId: meId,
            MayWrite: user.MayWrite());
    }

    /// <summary>Derives the scope from the signed-in agent's claims at the current time.</summary>
    public static ClearanceScope From(ClaimsPrincipal user) => From(user, DateTime.UtcNow);

    /// <summary>True if the viewer may read this level; SAP also needs the viewer on the record's list.</summary>
    /// <remarks>Only SeesAll reaches past IsInternal, so no restricted level is wider than FAP.</remarks>
    public bool CanSee(DocumentClassification level, bool onSapList = false) => level switch
    {
        DocumentClassification.None => true,
        DocumentClassification.Fap => IsInternal || SeesAll,
        DocumentClassification.Leadership => SeesAll,
        DocumentClassification.Tru => SeesAll || (IsInternal && HasRap),
        DocumentClassification.Hrb => SeesAll || (IsInternal && HasAap),
        DocumentClassification.Sap => SeesAll || (IsInternal && onSapList && !ChannelOnly),
        DocumentClassification.DepartmentDoa or DocumentClassification.DepartmentGiu or DocumentClassification.DepartmentCiu
            => SeesAll || (IsInternal && Department is not null && Department == DocumentClassificationRules.DepartmentOf(level)),
        _ => false,
    };

    /// <summary>True if the viewer may put a record on this level; the write right itself is the caller's check.</summary>
    /// <remarks>An account that is neither internal nor sees all gets only Open; a rank-less admin keeps the full set.</remarks>
    public bool MayAssign(DocumentClassification level)
    {
        // fail closed
        if (!IsInternal && !SeesAll)
        {
            return level == DocumentClassification.None;
        }
        return level switch
        {
            DocumentClassification.None or DocumentClassification.Fap => true,
            DocumentClassification.Leadership => MayAssignEap,
            DocumentClassification.Sap => MaySetSap,
            _ => CanSee(level),
        };
    }

    /// <summary>Levels the viewer may pick in an editor, Open only while they may not write.</summary>
    public IReadOnlyList<DocumentClassification> AssignableOptions()
    {
        if (!MayWrite)
        {
            return [DocumentClassification.None];
        }
        var options = new List<DocumentClassification>();
        foreach (var level in PickerOrder)
        {
            if (MayAssign(level))
            {
                options.Add(level);
            }
        }
        return options;
    }

    /// <summary>Levels a list filter may offer; SAP for every internal agent, since only the records know the lists.</summary>
    public IReadOnlyList<DocumentClassification> ReadableOptions()
    {
        var scope = this;
        return PickerOrder.Where(level => scope.CanSee(level, onSapList: true)).ToList();
    }

    /// <summary>The options plus the stored level of a record, in picker order.</summary>
    public static IReadOnlyList<DocumentClassification> WithStored(IReadOnlyList<DocumentClassification> options,
        DocumentClassification stored)
        => PickerOrder.Where(level => level == stored || options.Contains(level)).ToList();
}
