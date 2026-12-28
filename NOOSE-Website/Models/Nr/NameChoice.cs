namespace NOOSE_Website.Models.Nr;

/// <summary>Somebody to pick by typing: the name, a remark at the end of the line and further words to be found by.</summary>
public sealed record NameChoice(string Key, string Name, string? Note = null, string? Also = null)
{
    /// <summary>True when any part holds the typed text; an empty text finds everybody.</summary>
    public bool Fits(string? text)
        => string.IsNullOrWhiteSpace(text)
            || new[] { Name, Note, Also }.Any(part => part?.Contains(text.Trim(), StringComparison.OrdinalIgnoreCase) == true);
}
