using NOOSE_Website.Data.Entities;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Services;

/// <summary>What the agent picker of a SAP list offers.</summary>
public static class SapAgentOptions
{
    /// <summary>Codename of a listed agent, marked when they left or were blocked.</summary>
    public static string NameOf(SapMemberView member)
        => member.Selectable ? member.Codename : $"{member.Codename} (nicht mehr aktiv)";

    /// <summary>Selectable agents plus members who are not selectable any more, marked as such.</summary>
    /// <param name="hiddenId">Agent who joins the list anyway and is named elsewhere.</param>
    public static IReadOnlyList<SapAgentOption> Build(IEnumerable<Agent> agents, IEnumerable<SapMemberView> members,
        string? hiddenId = null)
    {
        var options = agents.Where(AgentSelection.IsSelectable)
            .Where(a => a.Id != hiddenId)
            .Select(a => new SapAgentOption(a.Id, a.Codename, $"{a.Codename} ({DivisionRules.RankName(a)})"))
            .ToList();
        var known = options.Select(o => o.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var member in members.Where(m => m.AgentId != hiddenId && !known.Contains(m.AgentId)))
        {
            var name = NameOf(member);
            options.Add(new SapAgentOption(member.AgentId, name, name));
        }
        return options;
    }

    /// <summary>The picked agents by name, in the order of the options.</summary>
    public static string Names(IReadOnlyList<SapAgentOption> options, IEnumerable<string> ids)
    {
        var picked = ids.ToHashSet(StringComparer.Ordinal);
        return string.Join(", ", options.Where(o => picked.Contains(o.Id)).Select(o => o.Name));
    }
}

/// <summary>One agent in the picker of a SAP list.</summary>
/// <param name="Name">Short name for the closed field.</param>
/// <param name="Label">Name with rank for the open list.</param>
public sealed record SapAgentOption(string Id, string Name, string Label);
