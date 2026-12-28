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
        // no token, no query
        if (!texts.Any(t => MentionParser.Parse(t).Count > 0))
        {
            return texts.Select(t => RecordEntries.Plain(t)).ToList();
        }
        var resolved = await mentions.ResolveManyAsync(texts, viewer, cancellationToken);
        return resolved.Select(s => RecordEntries.Plain(TaskforceChatRules.PlainText(s))).ToList();
    }
}
