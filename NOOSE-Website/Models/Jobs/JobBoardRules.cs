using System.Globalization;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Jobs;

/// <summary>What the task board shows; only of the rows the service returned.</summary>
public static class JobBoardRules
{
    public const string Address = "/aufgaben";

    /// <summary>Past its day and not finished.</summary>
    public static bool Overdue(JobRow row, DateOnly today)
        => row.DueDate is { } due && DateOnly.FromDateTime(due) < today && JobStatusDisplay.IsOpen(row.Status);

    /// <summary>Search over title, file number and agents; "only mine" is the service's filter.</summary>
    public static bool Matches(JobRow row, string? search, JobPriority? priority)
    {
        if (priority is not null && row.Priority != priority)
        {
            return false;
        }
        if (string.IsNullOrWhiteSpace(search))
        {
            return true;
        }
        var text = search.Trim();
        return row.Title.Contains(text, StringComparison.OrdinalIgnoreCase)
            || row.CaseNumber.Contains(text, StringComparison.OrdinalIgnoreCase)
            || row.AssignedCodenames.Any(c => c.Contains(text, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>One column per status, the rows in the order of the service.</summary>
    public static IReadOnlyList<BoardColumn<JobRow>> Columns(IEnumerable<JobRow> rows)
    {
        var all = rows.ToList();
        return JobStatusDisplay.All
            .Select(s => new BoardColumn<JobRow>(s.ToString(), JobStatusDisplay.Name(s), all.Where(r => r.Status == s).ToList()))
            .ToList();
    }

    public static BoardCardView Card(JobRow row, DateOnly today)
    {
        var overdue = Overdue(row, today);
        var agents = row.AssignedCodenames.Count == 0 ? "Niemand zugeteilt" : string.Join(", ", row.AssignedCodenames);
        return new BoardCardView(row.Id, row.Title, [When(row, overdue), agents], $"{Address}/{row.Id}", row.MayStatusChange,
            overdue ? "Überfällig" : null);
    }

    private static string When(JobRow row, bool overdue)
    {
        var priority = JobPriorityDisplay.Name(row.Priority);
        if (JobStatusDisplay.IsCompleted(row.Status) && row.DoneAt is { } done)
        {
            return $"{priority}, seit {Day(MonthWords.Local(done))}";
        }
        return row.DueDate is not { } due ? priority
            : $"{priority}, {(overdue ? "war fällig am" : "bis")} {Day(due)}";
    }

    /// <summary>How many tasks stand on the board and how many are late.</summary>
    public static string Sentence(int total, int overdue)
        => total switch
        {
            0 => "Dazu gibt es keine Aufgabe.",
            1 => overdue == 1 ? "Eine Aufgabe, sie ist überfällig." : "Eine Aufgabe, nicht überfällig.",
            _ => $"{total} Aufgaben, {(overdue == 0 ? "keine ist überfällig" : overdue == 1 ? "eine ist überfällig" : $"{ListWording.Count(overdue)} sind überfällig")}.",
        };

    /// <summary>A due date is a plain day, stored as the picker wrote it.</summary>
    public static string Day(DateTime day) => day.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
}
