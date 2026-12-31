using MudBlazor;

namespace NOOSE_Website.Models.Enums;

/// <summary>Where a feedback report stands in the leadership workflow.</summary>
public enum FeedbackStatus
{
    /// <summary>Filed, nobody looked at it yet.</summary>
    New = 0,
    /// <summary>Leadership agrees and scheduled it.</summary>
    Accepted = 1,
    /// <summary>Currently being built.</summary>
    InProgress = 2,
    /// <summary>Shipped.</summary>
    Done = 3,
    /// <summary>Will not happen.</summary>
    Rejected = 4,
    /// <summary>Parked for later without a date.</summary>
    Deferred = 5,
}

/// <summary>Display labels and icons per feedback stage.</summary>
public static class FeedbackStatusDisplay
{
    /// <summary>Nothing happens to it any more.</summary>
    public static bool IsFinished(FeedbackStatus status) => status is FeedbackStatus.Done or FeedbackStatus.Rejected;

    public static string Name(FeedbackStatus status) => status switch
    {
        FeedbackStatus.New => "Neu",
        FeedbackStatus.Accepted => "Angenommen",
        FeedbackStatus.InProgress => "In Umsetzung",
        FeedbackStatus.Done => "Umgesetzt",
        FeedbackStatus.Rejected => "Abgelehnt",
        FeedbackStatus.Deferred => "Zurückgestellt",
        _ => "—",
    };

    public static string Icon(FeedbackStatus status) => status switch
    {
        FeedbackStatus.New => Icons.Material.Filled.HourglassEmpty,
        FeedbackStatus.Accepted => Icons.Material.Filled.ThumbUp,
        FeedbackStatus.InProgress => Icons.Material.Filled.Autorenew,
        FeedbackStatus.Done => Icons.Material.Filled.CheckCircle,
        FeedbackStatus.Rejected => Icons.Material.Filled.Cancel,
        FeedbackStatus.Deferred => Icons.Material.Filled.Schedule,
        _ => Icons.Material.Filled.Feedback,
    };

    public static readonly IReadOnlyList<FeedbackStatus> All = new[]
    {
        FeedbackStatus.New,
        FeedbackStatus.Accepted,
        FeedbackStatus.InProgress,
        FeedbackStatus.Done,
        FeedbackStatus.Rejected,
        FeedbackStatus.Deferred,
    };
}
