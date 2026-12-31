namespace NOOSE_Website.Models.Nr;

/// <summary>One section of a record page type: who sees it and which question heads it.</summary>
public sealed record SectionDefinition<TContext>(string Slug, string Name, string Group,
    Func<TContext, bool> Visible, Func<TContext, string> Question);

/// <summary>A section as one viewer of one record gets it.</summary>
public sealed record SectionLink(string Slug, string Name, string Group, string Question, string Href);
