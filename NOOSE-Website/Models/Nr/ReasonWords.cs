using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Nr;

/// <summary>When a written reason stands whole and when its end unfolds.</summary>
public static class ReasonWords
{
    /// <summary>Lines that show at once.</summary>
    public const int Lines = 4;

    // letters of one line in the text column
    private const int Width = 62;

    /// <summary>True for a text that takes more than <see cref="Lines"/> lines.</summary>
    public static bool Long(string? text)
        => MentionParser.Strip(text).Trim().Split('\n').Sum(line => Math.Max(1, (int)Math.Ceiling(line.TrimEnd().Length / (double)Width))) > Lines;
}
