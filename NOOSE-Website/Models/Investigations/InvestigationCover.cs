using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Models.Investigations;

/// <summary>The cover sheet as the editor holds it; the day is local.</summary>
public sealed record InvestigationCover(
    string Title, string? TaskforceId, string SidCaseNumber, string FiveNetCaseNumber, InvestigationStatus Status,
    DateTime Opened, string Indictment, InvestigationKind Kind)
{
    public static InvestigationCover Empty(InvestigationKind kind, string? taskforceId)
        => new(string.Empty, taskforceId, string.Empty, string.Empty, InvestigationStatus.Investigating, DateTime.Today, string.Empty, kind);

    public static InvestigationCover From(InvestigationDetail d)
        => new(d.Title, d.TaskforceId, d.SidCaseNumber ?? string.Empty, d.FiveNetCaseNumber ?? string.Empty, d.Status,
            DateTime.SpecifyKind(d.OpenedAt, DateTimeKind.Utc).ToLocalTime().Date, d.Indictment ?? string.Empty, d.Kind);

    public InvestigationInput ToInput()
        => new(Title, TaskforceId, SidCaseNumber, FiveNetCaseNumber, Status,
            DateTime.SpecifyKind(Opened, DateTimeKind.Local).ToUniversalTime(), Indictment, Kind);

    /// <summary>Untouched fields take the fresh value, own edits stay; names the fields both sides changed.</summary>
    public static (InvestigationCover Merged, IReadOnlyList<string> Conflicts) Rebase(InvestigationCover mine, InvestigationCover loaded,
        InvestigationCover fresh)
    {
        var conflicts = new List<string>();

        T Take<T>(string label, T own, T old, T now)
        {
            if (EqualityComparer<T>.Default.Equals(own, old))
            {
                return now;
            }
            if (!EqualityComparer<T>.Default.Equals(now, old) && !EqualityComparer<T>.Default.Equals(now, own))
            {
                conflicts.Add(label);
            }
            return own;
        }

        var merged = new InvestigationCover(
            Take("Titel", mine.Title, loaded.Title, fresh.Title),
            Take("Taskforce", mine.TaskforceId, loaded.TaskforceId, fresh.TaskforceId),
            Take("Az. SID", mine.SidCaseNumber, loaded.SidCaseNumber, fresh.SidCaseNumber),
            Take("Az. 5Net", mine.FiveNetCaseNumber, loaded.FiveNetCaseNumber, fresh.FiveNetCaseNumber),
            Take("Status", mine.Status, loaded.Status, fresh.Status),
            Take("Eröffnet am", mine.Opened, loaded.Opened, fresh.Opened),
            Take("Anklage", mine.Indictment, loaded.Indictment, fresh.Indictment),
            Take("Art", mine.Kind, loaded.Kind, fresh.Kind));
        return (merged, conflicts);
    }
}
