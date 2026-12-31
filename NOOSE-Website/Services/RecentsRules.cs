namespace NOOSE_Website.Services;

/// <summary>Which pages stay out of the recently visited list.</summary>
public static class RecentsRules
{
    /// <summary>True for search, edit, print, trash and admin pages.</summary>
    public static bool ShouldSkip(string path)
    {
        var p = path.Trim('/').ToLowerInvariant();
        if (p.Length == 0)
        {
            return true;
        }
        return p == "suche" || p.StartsWith("suche/", StringComparison.Ordinal)
            || p == "papierkorb" || p == "einstellungen" || p == "nachweis"
            || p.EndsWith("/neu", StringComparison.Ordinal) || p.EndsWith("/bearbeiten", StringComparison.Ordinal)
            || p.EndsWith("/druck", StringComparison.Ordinal) || p.EndsWith("/papierkorb", StringComparison.Ordinal)
            || p.EndsWith("/zusammenfuehren", StringComparison.Ordinal)
            || p.StartsWith("admin/", StringComparison.Ordinal) || p.StartsWith("account/", StringComparison.Ordinal);
    }
}
