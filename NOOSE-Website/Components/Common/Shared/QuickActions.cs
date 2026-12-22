using System.Security.Claims;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using MudBlazor;
using NOOSE_Website.Authorization;
using NOOSE_Website.Components.Pages.Absences.Shared;
using NOOSE_Website.Components.Pages.Firearm.Shared;
using NOOSE_Website.Components.Pages.Operations.Shared;
using NOOSE_Website.Services;

namespace NOOSE_Website.Components.Common.Shared;

/// <summary>Reports that open from a button and from the command palette alike, dialog and save included.</summary>
public sealed class QuickActions(IDialogService dialogs, ISnackbar snackbar, IJSRuntime js, NavigationManager nav,
    IFirearmUseService firearmUses, IAbsenceService absences)
{
    /// <summary>Asks for the reason and reports a firearm use.</summary>
    public async Task ReportFirearmUseAsync(ClaimsPrincipal user)
    {
        if (await FirearmUseDialog.ShowAsync(dialogs, user) is not { } input)
        {
            return;
        }
        try
        {
            await firearmUses.ReportAsync(input.Reason, user, input.CoAgentIds);
            // saved, drop draft
            await TextDraft.DiscardScopeAsync(js, user.GetAgentId(), FirearmUseDialog.DraftScope);
            snackbar.Add(input.CoAgentIds.Count switch
            {
                0 => "Schusswaffengebrauch gemeldet.",
                1 => "Schusswaffengebrauch für dich und einen weiteren Agenten gemeldet.",
                var others => $"Schusswaffengebrauch für dich und {others} weitere Agenten gemeldet.",
            }, Severity.Success);
        }
        catch (Exception ex)
        {
            snackbar.Add(ex.Message, Severity.Error);
        }
    }

    /// <summary>Asks for the period and files an absence; true when one was saved.</summary>
    public async Task<bool> FileAbsenceAsync(ClaimsPrincipal user)
    {
        if (await AbsenceDialog.ShowAsync(dialogs) is not { } input)
        {
            return false;
        }
        try
        {
            await absences.CreateAsync(input, user);
            snackbar.Add("Abmeldung eingetragen.", Severity.Success);
            return true;
        }
        catch (Exception ex)
        {
            snackbar.Add(ex.Message, ex is InvalidOperationException ? Severity.Warning : Severity.Error);
            return false;
        }
    }

    /// <summary>Asks for the details, triggers an alarm and opens it.</summary>
    public async Task TriggerAlarmAsync(ClaimsPrincipal user)
    {
        if (await EmergencyAlarmDialog.ShowAsync(dialogs, user) is { } id)
        {
            nav.NavigateTo($"/einsatzalarme/{id}");
        }
    }
}
