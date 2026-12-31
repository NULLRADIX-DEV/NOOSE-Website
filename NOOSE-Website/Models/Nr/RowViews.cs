using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Scenes;

namespace NOOSE_Website.Models.Nr;

/// <summary>One list row as the design shows it; <paramref name="Href"/> is a local address.</summary>
public sealed record RowView(string Id, string Href, string Name, string? Side, string Place, LevelView? Level, string? Status,
    bool StatusUrgent, string? Group, Scene Scene, PreviewView Preview)
{
    /// <summary>The line under a phone row where it differs from the summary; empty leaves it out.</summary>
    public string? Short { get; init; }

    /// <summary>The phone line; null where the name or the line above says it already.</summary>
    public string? Under
    {
        get
        {
            var detail = Short ?? Preview.Summary;
            var said = detail?.Trim().TrimEnd('.') ?? string.Empty;
            var line = Place.Trim().TrimEnd('.');
            return said.Length > 0 && (said.Equals(Name.Trim().TrimEnd('.'), StringComparison.CurrentCultureIgnoreCase)
                || line.Equals(said, StringComparison.CurrentCultureIgnoreCase)
                || line.StartsWith($"{said}, ", StringComparison.CurrentCultureIgnoreCase))
                ? null : detail;
        }
    }

    /// <summary>Address of a picture a click opens in full screen, in place of <see cref="Href"/>.</summary>
    public string? Picture { get; init; }
}

/// <summary>A level as bars and a word; no bars when <paramref name="Of"/> is 0, an urgent word is marked.</summary>
public sealed record LevelView(string Word, int Filled, int Of = 4, bool Urgent = false)
{
    /// <summary>Bars of a hazard level.</summary>
    public static LevelView From(HazardLevel level)
        => new(level == HazardLevel.No ? "Keine Gefahr" : HazardLevelLogic.Name(level), (int)level);

    /// <summary>Bars of a score from 0 to 100; no score is still open.</summary>
    public static LevelView FromScore(int? score)
        => score is null ? new("Noch offen", 0) : From(HazardLevelLogic.From(score));
}

/// <summary>What the chosen row shows below the picture; plain text only.</summary>
/// <param name="More">Text under the summary.</param>
public sealed record PreviewView(string? Summary, string? Hint, IReadOnlyList<(string Label, string Value)> Facts, string? More = null)
{
    /// <summary>Facts the preview has room for.</summary>
    public const int FactLimit = 3;

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>Agents named in the preview; their names lead to the personnel files.</summary>
    public IReadOnlyList<NamedAgent> Agents { get; init; } = [];

    /// <summary>The data-vorschau value; null when there is nothing to say.</summary>
    /// <param name="viewer">Gets the names of agents as links where the files are open to them.</param>
    public string? ToAttribute(ClaimsPrincipal? viewer = null)
    {
        var facts = Facts.Where(f => !string.IsNullOrWhiteSpace(f.Value))
            .Take(FactLimit)
            .Select(f => new[] { f.Label, f.Value })
            .ToList();
        var summary = string.IsNullOrWhiteSpace(Summary) ? null : Summary;
        var hint = string.IsNullOrWhiteSpace(Hint) ? null : Hint;
        var more = string.IsNullOrWhiteSpace(More) ? null : More;
        return summary is null && more is null && hint is null && facts.Count == 0
            ? null
            : JsonSerializer.Serialize(new { summary, more, hint, facts, agents = Linked(viewer) }, Json);
    }

    // no leaked ids
    private List<string[]>? Linked(ClaimsPrincipal? viewer)
        => Agents.Where(a => !string.IsNullOrWhiteSpace(a.Name)).Select(a => (a.Name, Href: AgentLinks.Href(a.Id, viewer)))
            .Where(a => a.Href is not null).Select(a => new[] { a.Name!, a.Href! }).ToList() is { Count: > 0 } linked ? linked : null;
}

/// <summary>One choice in the side list; the count stands behind it.</summary>
public sealed record ListPreset(string Key, string Label, int? Count = null);
