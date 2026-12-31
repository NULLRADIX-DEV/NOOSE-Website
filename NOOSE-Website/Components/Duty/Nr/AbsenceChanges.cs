using System.Globalization;
using System.Security.Claims;
using MudBlazor;
using NOOSE_Website.Authorization;
using NOOSE_Website.Components.Pages.Absences.Shared;
using NOOSE_Website.Components.Pages.People.Shared;
using NOOSE_Website.Models.Absences;
using NOOSE_Website.Services;

namespace NOOSE_Website.Components.Duty.Nr;

/// <summary>Changing and withdrawing an absence, the same on every page that lists them.</summary>
public static class AbsenceChanges
{
    /// <param name="showReason">False where the editor may not read the note of a colleague.</param>
    /// <returns>True once it was changed.</returns>
    public static async Task<bool> EditAsync(IDialogService dialogs, IAbsenceService absences, ISnackbar snackbar, ClaimsPrincipal user, AbsenceRow row, bool showReason)
    {
        var own = row.AgentId == user.GetAgentId();
        var input = await AbsenceDialog.ShowAsync(dialogs, own ? "Wann bist du weg?" : $"Wann ist {row.Codename} weg?",
            row.FromDate.ToDateTime(TimeOnly.MinValue), row.ToDate.ToDateTime(TimeOnly.MinValue), row.Category, row.Reason, showReason);
        return input is not null && await RunAsync(snackbar, () => absences.RefreshAsync(row.Id, input, user), "Abmeldung geändert.");
    }

    /// <returns>True once it is gone.</returns>
    public static async Task<bool> DeleteAsync(IDialogService dialogs, IAbsenceService absences, ISnackbar snackbar, ClaimsPrincipal user, AbsenceRow row)
    {
        string Day(DateOnly day) => day.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
        var whose = row.AgentId == user.GetAgentId() ? "Deine Abmeldung" : $"Die Abmeldung von {row.Codename}";
        return await ConfirmDialog.ShowAsync(dialogs, "Abmeldung löschen?", $"{whose} vom {Day(row.FromDate)} bis {Day(row.ToDate)} wird in den Papierkorb verschoben.")
            && await RunAsync(snackbar, () => absences.DeleteAsync(row.Id, user), "Abmeldung gelöscht.");
    }

    /// <summary>Runs a write and shows the service's own words when it refuses.</summary>
    public static async Task<bool> RunAsync(ISnackbar snackbar, Func<Task> action, string done)
    {
        try
        {
            await action();
            snackbar.Add(done, Severity.Success);
            return true;
        }
        catch (UnauthorizedAccessException ex)
        {
            snackbar.Add(ex.Message, Severity.Error);
        }
        catch (InvalidOperationException ex)
        {
            snackbar.Add(ex.Message, Severity.Warning);
        }
        return false;
    }
}
