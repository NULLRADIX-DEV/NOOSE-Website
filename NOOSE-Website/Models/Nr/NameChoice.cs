namespace NOOSE_Website.Models.Nr;

/// <summary>A name to pick by typing, with a remark and further words to find it by.</summary>
public sealed record NameChoice(string Key, string Name, string? Note = null, string? Also = null)
{
    /// <summary>True when any part holds the typed text; an empty text finds everybody.</summary>
    public bool Fits(string? text)
        => string.IsNullOrWhiteSpace(text)
            || new[] { Name, Note, Also }.Any(part => part?.Contains(text.Trim(), StringComparison.OrdinalIgnoreCase) == true);
}
