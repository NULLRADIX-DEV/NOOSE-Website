using System.Security.Claims;
using Microsoft.JSInterop;
using MudBlazor;
using NOOSE_Website.Authorization;
using NOOSE_Website.Components.Common.Shared;
using NOOSE_Website.Components.Pages.Personnel.Shared;
using NOOSE_Website.Data.Entities;
using NOOSE_Website.Data.Entities.Personnel;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;

namespace NOOSE_Website.Components.Staff.Nr;

/// <summary>Asking for a rank and deciding it, with every check on the way; the services check again.</summary>
public sealed class PromotionDesk(IDialogService dialog, ISnackbar snackbar, IPersonnelFileService files, IAgentManagementService agents,
    IJSRuntime js, ClaimsPrincipal user)
{
    private readonly PromotionStanding _standing = PromotionStanding.Of(user);

    public bool MayDecide(Agent agent, Rank target) => user.MayWrite() && PromotionRules.MayDecide(_standing, agent, target);

    /// <summary>Asks for a rank, or gives it at once where the actor may; true when something changed.</summary>
    /// <param name="blocked">The latest evaluation blocks a promotion.</param>
    public async Task<bool> RequestAsync(Agent agent, bool blocked)
    {
        var choice = await PromotionSheet.ShowAsync(dialog, agent.Id, agent.Codename, agent.Rank ?? Rank.Trainee, r => MayDecide(agent, r), blocked);
        if (choice is null)
        {
            return false;
        }
        var direct = MayDecide(agent, choice.TargetRank);
        Department? department = null;
        if (direct)
        {
            var (proceed, picked) = await DepartmentPickDialog.AskIfNeededAsync(dialog, agent, choice.TargetRank, user);
            if (!proceed)
            {
                return false;
            }
            department = picked;
        }
        AgentPromotionRequest request;
        try
        {
            request = await files.PromotionRequestAsync(agent.Id, choice.TargetRank, choice.Justification, user);
            // the sheet closed before this write, so its draft is dropped here, by key and only on success
            await RichTextEditor.DiscardDraftAsync(js, user.GetAgentId(), $"beforderung:{agent.Id}");
        }
        catch (Exception ex)
        {
            snackbar.Add(ex.Message, Severity.Error);
            return false;
        }
        if (choice.RequestEvaluation)
        {
            await AskEvaluationAsync(agent);
        }
        if (!direct)
        {
            snackbar.Add("Beförderungsantrag eingereicht.", Severity.Success);
            return true;
        }
        try
        {
            var reason = DirectReason(choice.Justification);
            if (await WriteAsync(request.Id, true, reason, department))
            {
                snackbar.Add($"{agent.Codename} ist jetzt {RankDisplay.Name(choice.TargetRank)}.", Severity.Success);
            }
            else
            {
                snackbar.Add("Beförderungsantrag eingereicht, die Beförderung steht noch aus.", Severity.Info);
            }
        }
        catch (Exception ex)
        {
            // request stays open
            snackbar.Add($"Antrag eingereicht, aber nicht genehmigt: {ex.Message}", Severity.Warning);
        }
        return true;
    }

    /// <summary>Decides an open request; true once it is decided.</summary>
    public async Task<bool> DecideAsync(Agent agent, AgentPromotionRequest request, bool approved)
    {
        Department? department = null;
        if (approved)
        {
            var (proceed, picked) = await DepartmentPickDialog.AskIfNeededAsync(dialog, agent, request.TargetRank, user);
            if (!proceed)
            {
                return false;
            }
            department = picked;
        }
        var reason = await PromotionReason.AskAsync(dialog, agent.Codename, request.TargetRank, approved);
        if (reason is null)
        {
            return false;
        }
        try
        {
            if (!await WriteAsync(request.Id, approved, reason, department))
            {
                return false;
            }
            snackbar.Add(approved ? $"{PromotionRules.HistoryLabel(agent.Rank, request.TargetRank)} genehmigt." : "Antrag abgelehnt.", Severity.Success);
            return true;
        }
        catch (Exception ex)
        {
            snackbar.Add(ex.Message, Severity.Error);
            return false;
        }
    }

    /// <summary>Asks for the evaluation a promotion waits for.</summary>
    public async Task AskEvaluationAsync(Agent agent)
    {
        try
        {
            await files.RequestEvaluationAsync(agent.Id, user);
            snackbar.Add("Beurteilung angefordert.", Severity.Success);
        }
        catch (Exception ex)
        {
            snackbar.Add($"Beurteilung nicht angefordert: {ex.Message}", Severity.Warning);
        }
    }

    private Task<bool> WriteAsync(string requestId, bool approved, string? reason, Department? department)
        => EvaluationOverridePrompt.RunAsync(dialog, _standing, lift => DivisionLimitConfirm.RunAsync(dialog,
            confirm => agents.PromotionDecideAsync(requestId, approved, reason, confirm, user, department, lift)));

    private static string? DirectReason(string? justification)
    {
        var text = HtmlCleanup.PlainText(justification);
        return text.Length <= PromotionRules.MaxDecisionNoteLength ? text.TrimToNull() : text[..PromotionRules.MaxDecisionNoteLength];
    }
}
