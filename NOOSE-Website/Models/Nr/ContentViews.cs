using NOOSE_Website.Models.Scenes;

namespace NOOSE_Website.Models.Nr;

/// <summary>One entry of a record list; <paramref name="Href"/> is a local address.</summary>
/// <param name="Large">A click opens the entry's photo in full screen.</param>
public sealed record EntryView(string Title, string? Meta = null, string? Sub = null, string? More = null, string? Href = null,
    bool Urgent = false, Scene? Scene = null, bool Large = false)
{
    /// <summary>Agents named in the words of the entry; their names lead to the personnel files.</summary>
    public IReadOnlyList<NamedAgent> Agents { get; init; } = [];

    /// <summary>What the long text is, in front of it.</summary>
    public string? MoreLabel { get; init; }

    /// <summary>A small picture before the words.</summary>
    public ThumbView? Thumb { get; init; }

    /// <summary>The agent the entry is about as a whole; the line itself leads to the file then.</summary>
    public NamedAgent? Self => Agents.Count == 1 && Agents[0].Name == Title ? Agents[0] : null;
}

/// <summary>A whole photo, small, with its marks.</summary>
public sealed record ThumbView(string Url, PhotoMarkSet? Marks = null);

/// <summary>One line of "Jetzt wichtig"; <paramref name="Href"/> is a local address, without one the line is text.</summary>
/// <param name="Chapter">Position of the chapter the line scrolls to.</param>
public sealed record UrgentView(string Title, string Sub, string? Href, bool Pressing, int? Chapter = null);

/// <summary>One labelled value; blank values are left out.</summary>
/// <param name="Level">Bars in front of the value; the value is their word.</param>
/// <param name="Scene">Picture while the fact is pointed at.</param>
public sealed record FactView(string Label, string? Value, bool Urgent = false, string? Href = null, LevelView? Level = null,
    Scene? Scene = null)
{
    /// <summary>Agents named in the value; their names lead to the personnel files.</summary>
    public IReadOnlyList<NamedAgent> Agents { get; init; } = [];

    /// <summary>A fact whose value is one agent.</summary>
    /// <param name="none">Said when there is nobody.</param>
    public static FactView Agent(string label, string? id, string? name, string? none = null)
        => new(label, string.IsNullOrWhiteSpace(name) ? none : name) { Agents = NamedAgent.Of(id, name) };

    /// <summary>A fact that lists agents.</summary>
    public static FactView Of(string label, IReadOnlyList<NamedAgent> agents)
        => new(label, agents.Count == 0 ? null : string.Join(", ", agents.Select(a => a.Name))) { Agents = agents };
}

/// <summary>One chapter of a record page; without a heading the content writes its own h1.</summary>
public sealed record ChapterView(string Key, string Name, string? Heading = null, Scene? Scene = null);
