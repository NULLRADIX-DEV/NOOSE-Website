using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Investigations;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Timeline;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Records;

/// <summary>What a file page (case, drug route) has loaded beside the record; null is still loading or never asked.</summary>
public class FileRecordData
{
    public IReadOnlyList<UrgentView>? Urgent { get; set; }

    /// <summary>Records linked by hand.</summary>
    public IReadOnlyList<LinkDisplay>? Links { get; set; }

    public IReadOnlyList<InvestigationLinkView>? Investigations { get; set; }
    public IReadOnlyList<TimelineEntry>? Timeline { get; set; }

    /// <summary>False while <see cref="Timeline"/> holds only the newest entries.</summary>
    public bool TimelineComplete { get; set; }

    public IReadOnlyList<Comment>? Comments { get; set; }
    public IReadOnlyList<FollowupItem>? Followups { get; set; }
    public IReadOnlyList<Source>? Sources { get; set; }
    public RecencySettings? Recency { get; set; }

    /// <summary>Loads that did not work out, by their key.</summary>
    public HashSet<string> Failed { get; } = new(StringComparer.Ordinal);
}
