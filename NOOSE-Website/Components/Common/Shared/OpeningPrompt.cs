using MudBlazor;
using NOOSE_Website.Components.Pages.People.Shared;
using NOOSE_Website.Services;

namespace NOOSE_Website.Components.Common.Shared;

/// <summary>Asks before a FAP record goes outside.</summary>
public static class OpeningPrompt
{
    /// <summary>Runs the step; when it would open FAP records, asks first and runs it again. False when declined.</summary>
    public static async Task<bool> RunAsync(IDialogService dialog, Func<bool, Task> step)
    {
        try
        {
            await step(false);
            return true;
        }
        catch (ReleaseOpeningRequiredException ex)
        {
            if (!await ConfirmDialog.ShowAsync(dialog, "Auf „Offen“ stufen?", ex.Message, "Auf „Offen“ stufen", Color.Warning))
            {
                return false;
            }
        }
        await step(true);
        return true;
    }
}
