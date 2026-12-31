using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Taskforces;

namespace NOOSE_Website.Models.Lists;

/// <summary>The detailed filter of the taskforce list as chip keys; empty means "Alle".</summary>
public sealed class TaskforceFilterDraft
{
    public string Status { get; set; } = string.Empty;

    public string Archive { get; set; } = nameof(ArchiveFilter.Active);

    public static TaskforceFilterDraft From(TaskforceListFilter filter) => new()
    {
        Status = filter.Status?.ToString() ?? string.Empty,
        Archive = filter.Archive.ToString(),
    };

    public TaskforceListFilter ToFilter()
        => new(Enum.TryParse<TaskforceStatus>(Status, out var status) ? status : null,
            Enum.TryParse<ArchiveFilter>(Archive, out var archive) ? archive : ArchiveFilter.Active);
}
