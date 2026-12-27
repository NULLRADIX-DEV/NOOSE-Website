using NOOSE_Website.Models.Common;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Nr;

/// <summary>A note as its entry shows it: no word stands twice. An empty title means the text stands below alone.</summary>
public sealed record NoteParts(IReadOnlyList<MentionSegment> Title, IReadOnlyList<MentionSegment> Rest);

/// <summary>Splits a note or a reminder into title and rest.</summary>
public static class NoteText
{
    /// <summary>A short text is the title; a long one gives its first sentence away, when that cuts cleanly.</summary>
    public static NoteParts Split(IReadOnlyList<MentionSegment> segments)
    {
        var all = Trimmed(segments);
        if (all.Sum(s => s.Text.Length) <= ListWording.SummaryLimit
            && !all.Any(s => !s.IsReference && s.Text.Contains('\n')))
        {
            return new NoteParts(all, []);
        }

        var whole = new NoteParts([], all);
        var first = all[0];
        if (first.IsReference)
        {
            return whole;
        }
        var cut = ListWording.SentenceLength(first.Text);
        // an end right against a mention is no clean cut
        if (cut == 0 || cut > ListWording.SummaryLimit || (cut == first.Text.Length && all.Count > 1))
        {
            return whole;
        }

        var after = first.Text[cut..].TrimStart();
        List<MentionSegment> rest = after.Length == 0 ? [] : [first with { Text = after }];
        rest.AddRange(all.Skip(1));
        return new NoteParts([first with { Text = first.Text[..cut] }], rest);
    }

    /// <summary>The same split in plain text, for the search; mentions are left out.</summary>
    public static (string Title, string? More) Plain(string? raw)
    {
        var parts = Split(Segments(raw ?? string.Empty));
        var rest = Flat(parts.Rest);
        return (Flat(parts.Title), rest.Length == 0 ? null : rest);
    }

    // unresolved: a mention carries no words
    private static List<MentionSegment> Segments(string text)
    {
        var segments = new List<MentionSegment>();
        var at = 0;
        foreach (var token in MentionParser.Parse(text))
        {
            segments.Add(new MentionSegment(false, text[at..token.Start]));
            segments.Add(new MentionSegment(true, string.Empty, token.Type));
            at = token.Start + token.Length;
        }
        segments.Add(new MentionSegment(false, text[at..]));
        return segments.Where(s => s.IsReference || s.Text.Length > 0).ToList();
    }

    private static List<MentionSegment> Trimmed(IReadOnlyList<MentionSegment> segments)
    {
        var all = segments.ToList();
        if (all.Count > 0 && !all[0].IsReference)
        {
            all[0] = all[0] with { Text = all[0].Text.TrimStart() };
        }
        if (all.Count > 0 && !all[^1].IsReference)
        {
            all[^1] = all[^1] with { Text = all[^1].Text.TrimEnd() };
        }
        all.RemoveAll(s => !s.IsReference && s.Text.Length == 0);
        return all;
    }

    private static string Flat(IReadOnlyList<MentionSegment> segments)
        => string.Join(' ', string.Concat(segments.Select(s => s.Text)).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
