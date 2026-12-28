using NOOSE_Website.Models.Public;
using NOOSE_Website.Services.Public;

namespace NOOSE_Website.Components.Setup.Nr;

/// <summary>One public module while it is edited.</summary>
/// <remarks>Display values come from the catalog, edit values from the stored row; mixing them would turn a default into a stored override on the first save.</remarks>
public sealed record PublicModuleRow(string DefaultLabel, string DefaultOfflineText, string Description, string? NavRoute, PublicModuleGroup Group, bool Available, PublicModuleInput Input)
{
    public string Label => string.IsNullOrWhiteSpace(Input.LabelOverride) ? DefaultLabel : Input.LabelOverride;

    public static PublicModuleRow Of(PublicModuleState state)
    {
        var definition = PublicModules.Find(state.Key);
        return new PublicModuleRow(definition?.Label ?? state.Label, definition?.DefaultOfflineText ?? state.OfflineText, state.Description, state.NavRoute, state.Group, state.Available,
            new PublicModuleInput
            {
                Key = state.Key,
                IsEnabled = state.IsEnabled,
                OfflineText = state.OfflineTextOverride,
                SortOrder = state.SortOrder,
                LabelOverride = state.LabelOverride,
                IconOverride = state.IconOverride,
            });
    }
}
