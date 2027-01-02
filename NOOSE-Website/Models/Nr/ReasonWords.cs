using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Nr;

/// <summary>When a written reason stands whole and when its end unfolds.</summary>
public static class ReasonWords
{
    private const int Width = 62;

    /// <summary>True for a text that takes more lines than stand there folded.</summary>
    public static bool Long(string? text, int lines)
        => MentionParser.Strip(text).Trim().Split('\n').Sum(line => Math.Max(1, (int)Math.Ceiling(line.TrimEnd().Length / (double)Width))) > lines;
}
