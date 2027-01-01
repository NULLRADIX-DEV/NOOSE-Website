using System.Security.Claims;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data.Entities;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Administration;

namespace NOOSE_Website.Models.Personnel;

/// <summary>Which parts of one personnel file a viewer may read; the rules stay where the services have them.</summary>
/// <remarks>A section nobody may read is neither offered nor loaded.</remarks>
/// <param name="Own">The viewer's own file.</param>
/// <param name="Personnel">Leadership parts: supervision sheet, notes among colleagues, reason of a dismissal.</param>
/// <param name="Administration">Proceedings and references.</param>
/// <param name="Transfers">Transfers, also for who may only file them.</param>
/// <param name="Supply">Budget, food and quota.</param>
public sealed record StaffAccess(bool Internal, bool Own, bool Personnel, bool Clearances, bool Administration, bool Transfers,
    bool Staffing, bool Evaluations, bool FirearmUse, bool Supply)
{
    public static StaffAccess None { get; } = new(false, false, false, false, false, false, false, false, false, false);

    public static StaffAccess Of(ClaimsPrincipal user, string agentId)
    {
        if (!user.IsInternalAgent())
        {
            return None;
        }
        var own = string.Equals(user.GetAgentId(), agentId, StringComparison.OrdinalIgnoreCase);
        var administration = own || user.MayAdministrationRead();
        return new StaffAccess(true, own, user.MayPersonnelRead(), ClearanceGrantAudience.Of(user).MayOpen(agentId), administration,
            administration || TransferRules.MayRequest(user, agentId), user.MayStaffing(), EvaluationRules.MayRead(user, agentId),
            FirearmUseRules.MayRead(user, agentId), own || user.MayClassifiedRead());
    }
}

/// <summary>What a viewer may do in one personnel file; each mirrors the guard of its service.</summary>
public sealed record StaffRights(bool Personnel, bool HandOver, bool Dismiss, bool EndPartner, bool Reinstate, bool Evaluate,
    bool Promote, bool CloseProbation, bool Award, bool Propose, bool ServiceId, bool RemovePicture, bool Look)
{
    public static StaffRights Of(ClaimsPrincipal user, Agent agent)
    {
        var self = string.Equals(user.GetAgentId(), agent.Id, StringComparison.Ordinal);
        var personnel = user.MayPersonnelWrite();
        var selectable = AgentSelection.IsSelectable(agent);
        var dismiss = personnel && !self && agent.Status is not (AgentStatus.Applicant or AgentStatus.Terminated);
        return new StaffRights(personnel, personnel && !self && agent.Status != AgentStatus.Applicant, dismiss,
            dismiss && agent is { Status: AgentStatus.Active, PartnerAgency: not null }, personnel && agent.Status == AgentStatus.Terminated,
            EvaluationRules.MayWrite(user), personnel && selectable, user.MayWrite() && user.IsLeadership(), personnel && !self && selectable,
            selectable && DecorationProposalRules.MayPropose(user, agent.Id), ServiceIdRules.IsHolder(agent) && ServiceIdRules.MayPrint(user, agent.Id),
            user.IsLeadership() && user.MayWrite() && AgentAvatar.Url(agent.AvatarFileName) is not null,
            MaySetLook(user, agent.Id));
    }

    /// <summary>Own look, or any for who keeps the personnel files.</summary>
    public static bool MaySetLook(ClaimsPrincipal user, string agentId)
        => user.MayPersonnelWrite()
           || (user.MayWrite() && !user.IsPartner() && string.Equals(user.GetAgentId(), agentId, StringComparison.Ordinal));
}
