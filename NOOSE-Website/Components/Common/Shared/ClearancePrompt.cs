using MudBlazor;
using NOOSE_Website.Components.Pages.People.Shared;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;

namespace NOOSE_Website.Components.Common.Shared;

/// <summary>What every editor asks before it saves a clearance level.</summary>
public static class ClearancePrompt
{
    /// <summary>Checks the list, warns before the own access goes, asks for the reason; null stops the save.</summary>
    public static async Task<string?> BeforeSaveAsync(IDialogService dialog, ISnackbar snackbar, ClearanceDraft draft,
        DocumentClassification? level)
    {
        if (draft.Problem(level) is { } problem)
        {
            snackbar.Add(problem, Severity.Warning);
            return null;
        }
        if (draft.LosesAccess(level) && !await ConfirmDialog.ShowAsync(dialog, "Eigenen Zugriff aufgeben?",
                "Du stehst dann nicht mehr auf der SAP-Liste und kannst hier nichts mehr lesen.", confirmText: "Speichern", colour: Color.Warning))
        {
            return null;
        }
        return draft.IsNew ? string.Empty : await CriticalReasonPrompt.SecrecyAsync(dialog, draft.Stored, level ?? draft.Stored);
    }
}
