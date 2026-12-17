using Microsoft.AspNetCore.Components;

namespace NOOSE_Website.Infrastructure;

/// <summary>Whether a component is in the static prerender pass rather than its circuit.</summary>
public sealed class PrerenderGate(RendererInfo renderer, IComponentRenderMode? assignedRenderMode)
{
    /// <summary>True while prerendering; false in the circuit and on static-only pages.</summary>
    public bool IsPrerendering { get; } = !renderer.IsInteractive && assignedRenderMode is not null;
}
