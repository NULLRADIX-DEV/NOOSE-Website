using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Presentations;
using NOOSE_Website.Models.Taskforces;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Nr;

/// <summary>Stored texts as one viewer reads them, for places that take plain text only.</summary>
public static class MentionWords
{
    /// <summary>Plain texts in order, mentions as names; a target the viewer may not open stays unnamed.</summary>
    public static async Task<IReadOnlyList<string?>> ReadAsync(IMentionService mentions, IReadOnlyList<string?> texts,
        ViewerScope viewer, CancellationToken cancellationToken = default)
    {
        // skips the query
        if (!texts.Any(t => MentionParser.Parse(t).Count > 0))
        {
            return texts.Select(t => RecordEntries.Plain(t)).ToList();
        }
        var resolved = await mentions.ResolveManyAsync(texts, viewer, cancellationToken);
        return resolved.Select(s => RecordEntries.Plain(TaskforceChatRules.PlainText(s))).ToList();
    }

    /// <summary>Relations for reading: their notes plain and with names, never to be saved.</summary>
    public static async Task<IReadOnlyList<RelationDisplay>> RelationsAsync(IMentionService mentions, IReadOnlyList<RelationDisplay> relations,
        ViewerScope viewer, CancellationToken cancellationToken = default)
    {
        var notes = await ReadAsync(mentions, relations.Select(r => r.Note).ToList(), viewer, cancellationToken);
        return relations.Select((r, i) => r with { Note = notes[i] }).ToList();
    }

    /// <summary>The same with one line per paragraph, for the sheets of the stage.</summary>
    public static async Task<IReadOnlyList<string?>> LinesAsync(IMentionService mentions, IReadOnlyList<string?> texts,
        ViewerScope viewer, CancellationToken cancellationToken = default)
    {
        if (!texts.Any(t => MentionParser.Parse(t).Count > 0))
        {
            return texts.Select(Lines).ToList();
        }
        var resolved = await mentions.ResolveManyAsync(texts, viewer, cancellationToken);
        return resolved.Select(s => Lines(TaskforceChatRules.PlainText(s))).ToList();
    }

    // typed text too
    private static string? Lines(string? text)
        => PresentationRules.Lines(text is null || text.Contains('<', StringComparison.Ordinal) ? text : text.ReplaceLineEndings("<br>"));
}
