namespace NOOSE_Website.Models.Nr;

/// <summary>One section of a record page type: who sees it and which question heads it.</summary>
public sealed record SectionDefinition<TContext>(string Slug, string Name, string Group,
    Func<TContext, bool> Visible, Func<TContext, string> Question)
{
    /// <summary>Name of the page this section shares with others; null where it has its own.</summary>
    public string? Page { get; init; }
}

/// <summary>A section as one viewer of one record gets it.</summary>
public sealed record SectionLink(string Slug, string Name, string Group, string Question, string Href)
{
    /// <summary>Name of the page this section shares with others; null where it has its own.</summary>
    public string? Page { get; init; }
}

/// <summary>Where a section stands among those sharing its page.</summary>
/// <param name="Open">The address names this one.</param>
/// <param name="Blank">It holds no entry.</param>
public sealed record SectionPlace(int Number, bool Open, bool Blank);

/// <summary>Sections that share one page; each keeps its own address.</summary>
public static class SectionPages
{
    public const string Master = "Stammdaten";

    public const string Notes = "Notizen und Reminder";

    /// <summary>What tells the pages of one record apart.</summary>
    public static string Key(SectionLink link) => link.Page ?? link.Slug;

    /// <summary>The sections on the page of the open one, in the order of the side list.</summary>
    public static IReadOnlyList<SectionLink> Together(IReadOnlyList<SectionLink> links, SectionLink open)
        => links.Where(l => Key(l) == Key(open)).DefaultIfEmpty(open).ToList();
}
