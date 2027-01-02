using System.Security.Claims;
using MudBlazor;
using NOOSE_Website.Authorization;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;

namespace NOOSE_Website.Components.Common.Shared;

/// <summary>What every record page with in-place editing shares.</summary>
public static class InlineRecord
{
    /// <summary>Whether the viewer edits this record in place; partners never do.</summary>
    public static async Task<bool> MayAsync(InlineEditingMode mode, ClaimsPrincipal user, ISapGrantService grants, string entityType,
        string entityId, DocumentClassification level)
    {
        if (user.IsPartner())
        {
            return false;
        }
        var onSapList = level == DocumentClassification.Sap
            && (await grants.GetAsync(entityType, entityId, user)).Any(m => m.AgentId == user.GetAgentId());
        return InlineEditingRules.MayInline(mode, user, level, onSapList);
    }

    /// <summary>Saves a state picked from its menu and says how it went.</summary>
    public static async Task PickAsync(ISnackbar snackbar, Func<Task<InlineSaveOutcome>> save)
    {
        try
        {
            var outcome = await save();
            if (outcome.Cancelled)
            {
                return;
            }
            snackbar.Add(outcome.Saved ? "Gespeichert." : "Jemand anderes hat den Wert gerade geändert. Jetzt steht der neue Stand da.",
                outcome.Saved ? Severity.Success : Severity.Warning);
        }
        catch (Exception ex)
        {
            snackbar.Add(ex.Message, Severity.Error);
        }
    }

    /// <summary>Asks for a new level and saves it; false when the agent backed out.</summary>
    public static async Task<bool> EditClearanceAsync<TField>(IDialogService dialog, ISnackbar snackbar, ISapGrantService grants,
        string entityType, string entityId, DocumentClassification level, TField field, ClaimsPrincipal user,
        Func<FieldPatch<TField>, string, IReadOnlyList<string>?, Task<FieldPatchResult<TField>>> save) where TField : struct, Enum
    {
        var draft = await ClearanceDraft.ForRecordAsync(grants, entityType, entityId, level, user);
        if (await ClearanceDialog.ShowAsync(dialog, draft) is not { } choice)
        {
            return false;
        }
        try
        {
            var result = await save(new FieldPatch<TField>(field, draft.Stored.ToString(), choice.Level.ToString()), choice.Reason, choice.SapAgentIds);
            snackbar.Add(result.Saved ? "Freigabestufe gespeichert." : "Die Stufe wurde inzwischen von jemand anderem geändert.",
                result.Saved ? Severity.Success : Severity.Warning);
        }
        catch (Exception ex)
        {
            snackbar.Add(ex.Message, Severity.Error);
        }
        return true;
    }

    /// <summary>Outcome for the field component.</summary>
    public static InlineSaveOutcome Outcome<TField>(FieldPatchResult<TField> result) where TField : struct, Enum
        => result.Saved ? InlineSaveOutcome.Ok : new InlineSaveOutcome(false, result.Conflicts[0].Current);
}
