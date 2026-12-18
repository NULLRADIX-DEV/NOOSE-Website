using MudBlazor;

namespace NOOSE_Website.Models.Enums;

/// <summary>Which upstream NOOSEI talks to. Not the same axis as OpenRouter's own provider list
/// (<c>LlmOptions.Providers</c>): that one picks who serves a model *behind* OpenRouter, this one picks whether
/// OpenRouter is in the path at all.</summary>
public enum LlmProvider
{
    /// <summary>OpenRouter's aggregating gateway; reports real cost per call.</summary>
    OpenRouter = 0,

    /// <summary>DeepSeek's own OpenAI-compatible endpoint; cheaper, but reports no cost.</summary>
    DeepSeek = 1,

    /// <summary>Anthropic's own API, used only while the monthly gift budget lasts. Never a switch choice.</summary>
    Claude = 2,
}

/// <summary>German label and icon of an upstream.</summary>
public static class LlmProviderDisplay
{
    /// <summary>Upstreams the AI owner can switch between; never Claude, the gift budget picks that.</summary>
    public static readonly LlmProvider[] All = [LlmProvider.OpenRouter, LlmProvider.DeepSeek];

    public static string Name(LlmProvider provider) => provider switch
    {
        LlmProvider.OpenRouter => "OpenRouter",
        LlmProvider.DeepSeek => "DeepSeek",
        LlmProvider.Claude => "Claude",
        _ => provider.ToString(),
    };

    public static string Icon(LlmProvider provider) => provider switch
    {
        LlmProvider.DeepSeek => Icons.Material.Filled.Route,
        LlmProvider.Claude => Icons.Material.Filled.Redeem,
        _ => Icons.Material.Filled.AltRoute,
    };
}
