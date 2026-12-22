using MudBlazor;
using NOOSE_Website.Services;

namespace NOOSE_Website.Components.Common.Shared;

/// <summary>Runs a promotion; Board and admins may lift the evaluation block with a reason.</summary>
public static class EvaluationOverridePrompt
{
    /// <summary>False when declined; without the right to lift it the block reaches the caller.</summary>
    public static async Task<bool> RunAsync(IDialogService dialog, PromotionStanding standing, Func<string?, Task<bool>> write)
    {
        string? reason;
        try
        {
            return await write(null);
        }
        catch (EvaluationBlockException ex) when (standing.SeesAll)
        {
            reason = await ReasonDialog.ShowAsync(dialog, "Trotz Sperre befördern?",
                ex.Reason + " Du kannst trotzdem befördern. Deine Begründung steht danach im Protokoll.",
                "Trotzdem befördern", mandatoryReason: true, colour: Color.Warning, maxLength: EvaluationRules.MaxOverrideLength);
        }
        return reason is not null && await write(reason);
    }
}
