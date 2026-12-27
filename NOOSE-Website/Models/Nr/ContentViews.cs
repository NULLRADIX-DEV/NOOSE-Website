using NOOSE_Website.Models.Scenes;

namespace NOOSE_Website.Models.Nr;

/// <summary>One entry of a record list; <paramref name="Href"/> is a local address.</summary>
public sealed record EntryView(string Title, string? Meta = null, string? Sub = null, string? More = null, string? Href = null,
    bool Urgent = false, Scene? Scene = null);

/// <summary>One line of "Jetzt wichtig"; <paramref name="Href"/> is a local address.</summary>
public sealed record UrgentView(string Title, string Sub, string Href, bool Pressing);

/// <summary>One labelled value; blank values are left out.</summary>
public sealed record FactView(string Label, string? Value, bool Urgent = false, string? Href = null);

/// <summary>One chapter of a record page; without a heading the content writes its own h1.</summary>
public sealed record ChapterView(string Key, string Name, string? Heading = null, Scene? Scene = null);
