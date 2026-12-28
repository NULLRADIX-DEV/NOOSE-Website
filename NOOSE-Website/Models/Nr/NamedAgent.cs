using System.Security.Claims;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data.Entities;
using NOOSE_Website.Models.Personnel;

namespace NOOSE_Website.Models.Nr;

/// <summary>An agent whose name stands in a text; without an id the name stays text.</summary>
/// <remarks>Only for names the viewer reads as they are: a stand-in like "FIB" never gets an id.</remarks>
public sealed record NamedAgent(string? Id, string? Name)
{
    /// <summary>For names that come with their id, unnamed ones left out.</summary>
    public static IReadOnlyList<NamedAgent> Of(string? id, string? name)
        => string.IsNullOrEmpty(id) || string.IsNullOrWhiteSpace(name) || name is "?" or "\u2014" ? [] : [new(id, name)];

    /// <summary>An allocated account; a question mark for one that is gone.</summary>
    public static NamedAgent From(string? id, Agent? agent) => agent is null ? new(null, "?") : new(id, agent.Codename);
}

/// <summary>Turns names of agents into links to their personnel files, for who may open those.</summary>
public static class AgentLinks
{
    /// <summary>In-house accounts; never partners, citizens or a page without a viewer.</summary>
    public static bool May(ClaimsPrincipal? viewer) => viewer?.IsInternalAgent() == true;

    /// <summary>The file of an agent; null for who may not open it.</summary>
    public static string? Href(string? agentId, ClaimsPrincipal? viewer)
        => string.IsNullOrEmpty(agentId) || !May(viewer) ? null : StaffPages.File(agentId);

    /// <summary>A text in pieces, the first mention of each agent with an address.</summary>
    public static IReadOnlyList<(string Text, string? Href)> Parts(string? text, IReadOnlyList<NamedAgent> agents, ClaimsPrincipal? viewer)
    {
        if (string.IsNullOrEmpty(text))
        {
            return [];
        }
        var found = new List<(int At, int Length, string Href)>();
        // the longest name first, so "Bär Nord" is not cut to "Bär"
        foreach (var agent in agents.Where(a => !string.IsNullOrWhiteSpace(a.Name)).OrderByDescending(a => a.Name!.Length))
        {
            if (Href(agent.Id, viewer) is { } href && Find(text, agent.Name!, found) is var at and >= 0)
            {
                found.Add((at, agent.Name!.Length, href));
            }
        }
        var parts = new List<(string, string?)>();
        var from = 0;
        foreach (var (at, length, href) in found.OrderBy(f => f.At))
        {
            if (at > from)
            {
                parts.Add((text[from..at], null));
            }
            parts.Add((text.Substring(at, length), href));
            from = at + length;
        }
        if (from < text.Length)
        {
            parts.Add((text[from..], null));
        }
        return parts;
    }

    // whole words only, and never inside a name already found
    private static int Find(string text, string name, List<(int At, int Length, string Href)> taken)
    {
        for (var at = text.IndexOf(name, StringComparison.Ordinal); at >= 0; at = text.IndexOf(name, at + 1, StringComparison.Ordinal))
        {
            var end = at + name.Length;
            var whole = (at == 0 || !char.IsLetterOrDigit(text[at - 1])) && (end == text.Length || !char.IsLetterOrDigit(text[end]));
            if (whole && !taken.Any(t => at < t.At + t.Length && t.At < end))
            {
                return at;
            }
        }
        return -1;
    }
}
