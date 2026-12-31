using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Taskforces;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Taskforces;

/// <summary>What the chat section decides without the browser.</summary>
public static class TaskforceChatRules
{
    /// <summary>Longest stored text of one message.</summary>
    public const int MaxLength = 4000;

    /// <summary>First unread message by someone else at opening; null when nothing was unread then.</summary>
    public static string? FirstNewId(IEnumerable<TaskforceMessage> messages, TaskforceReadState state, string? meId)
        => state is { Unread: > 0, SinceUtc: { } since }
            ? messages.FirstOrDefault(m => m.CreatedAt > since && m.CreatedById != meId)?.Id
            : null;

    /// <summary>A message as plain text, as the viewer's resolved segments read.</summary>
    public static string PlainText(IReadOnlyList<MentionSegment> segments)
        => string.Concat(segments.Select(s => !s.IsReference ? s.Text
            : s.Hidden ? MentionService.ClassifiedLabel
            : s.Type == nameof(TextImage) ? "[Bild]"
            : s.Text)).Trim();
}
