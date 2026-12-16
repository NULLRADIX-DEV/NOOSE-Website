using NOOSE_Website.Data.Entities.Taskforces;

namespace NOOSE_Website.Infrastructure.Chat;

public enum ChatAppendKind { Ignore, Append, Reload }

/// <summary>Decides how a chat panel takes in one added message.</summary>
public static class ChatAppendPlan
{
    /// <summary>Picks ignore, append or reload for one added message.</summary>
    public static (ChatAppendKind Kind, List<TaskforceMessage> Added) Decide(
        IReadOnlySet<string> shownIds, IReadOnlyList<TaskforceMessage> fresh, string changedId, int cap)
    {
        if (shownIds.Contains(changedId))
        {
            return (ChatAppendKind.Ignore, []);
        }
        if (fresh.Count >= cap || fresh.All(m => m.Id != changedId))
        {
            return (ChatAppendKind.Reload, []);
        }
        return (ChatAppendKind.Append, fresh.Where(m => !shownIds.Contains(m.Id)).ToList());
    }
}
