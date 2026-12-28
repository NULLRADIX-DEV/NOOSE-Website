namespace NOOSE_Website.Components.Setup.Nr;

/// <summary>When a public text went out, or was last worked on.</summary>
public static class DraftWords
{
    // a draft has no publication date; without the fallback its only timestamp would be invisible
    public static string? When(DateTime? publishedUtc, string? by, DateTime? modifiedUtc)
        => publishedUtc is { } at ? $"veröffentlicht {at.ToLocalTime():dd.MM.yyyy HH:mm}{(string.IsNullOrWhiteSpace(by) ? string.Empty : $" von {by}")}"
            : modifiedUtc is { } edited ? $"bearbeitet {edited.ToLocalTime():dd.MM.yyyy HH:mm}"
            : null;
}
