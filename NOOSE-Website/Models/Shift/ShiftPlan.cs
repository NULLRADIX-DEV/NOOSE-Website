using System.Globalization;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Models.Tests;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Shift;

/// <summary>What sort of thing is due.</summary>
public enum ShiftThingKind
{
    Task,
    Followup,
    Test,
    Notice,
    Paragraph,
}

/// <summary>How much a thing presses, the most pressing first.</summary>
public enum ShiftPressure
{
    /// <summary>A test whose clock runs.</summary>
    Running,
    Late,
    Today,
    /// <summary>Waits for an acknowledgment, no day has come yet.</summary>
    Waiting,
    Later,
    Undated,
}

/// <summary>One thing the agent has to do.</summary>
/// <param name="When">The day in words.</param>
/// <param name="Note">What the stage tells about it.</param>
/// <param name="MayFinish">A task this agent may mark as done.</param>
/// <param name="Clock">The time of day where the thing has one.</param>
public sealed record ShiftThing(ShiftThingKind Kind, string Id, string Title, string Href, ShiftPressure Pressure, DateOnly? Day,
    string When, string? Note = null, int Weight = 0, bool MayFinish = false, string? Clock = null)
{
    public bool Pressing => Pressure is ShiftPressure.Running or ShiftPressure.Late;

    public bool Acknowledgment => Kind is ShiftThingKind.Notice or ShiftThingKind.Paragraph;

    /// <summary>The kind in a word.</summary>
    public string Word => Kind switch
    {
        ShiftThingKind.Task => "Aufgabe",
        ShiftThingKind.Followup => "Reminder",
        ShiftThingKind.Test => "Test",
        ShiftThingKind.Paragraph => "Dienstverordnung",
        _ => "Aushang",
    };

    /// <summary>The short mark in front of its line.</summary>
    public string Mark => Pressure switch
    {
        ShiftPressure.Running => "Läuft",
        ShiftPressure.Late => "Überfällig",
        ShiftPressure.Today => Clock is null ? "Heute" : $"Heute, {Clock}",
        _ => Day is not { } day ? "Offen" : Clock is null ? ShiftPlan.Short(day) : $"{ShiftPlan.Short(day)}, {Clock}",
    };

    /// <summary>Its label on the path.</summary>
    public string Knot => Pressure switch
    {
        ShiftPressure.Running => "Jetzt",
        ShiftPressure.Today => "Heute",
        _ => Day is { } day ? ShiftPlan.Short(day) : "Offen",
    };
}

/// <summary>Everything due in one order; the first is the next thing.</summary>
public sealed class ShiftPlan
{
    /// <summary>Lines a topic shows.</summary>
    public const int LineLimit = 5;

    private ShiftPlan(IReadOnlyList<ShiftThing> things) => Things = things;

    public static ShiftPlan Empty { get; } = new([]);

    public IReadOnlyList<ShiftThing> Things { get; }

    public ShiftThing? Next => Things.Count > 0 ? Things[0] : null;

    /// <summary>Tasks, follow-ups and tests after the next thing.</summary>
    public IReadOnlyList<ShiftThing> Due => Things.Skip(1).Where(t => !t.Acknowledgment).ToList();

    /// <summary>Notices and paragraphs after the next thing.</summary>
    public IReadOnlyList<ShiftThing> ToConfirm => Things.Skip(1).Where(t => t.Acknowledgment).ToList();

    /// <summary>The path with this thing lit; without one the next glows.</summary>
    public Scene Path(ShiftThing? lit = null)
        => ShiftScenes.Path(Things.Select(t => t.Knot).ToList(), lit is null ? 0 : Math.Max(0, IndexOf(lit)));

    private int IndexOf(ShiftThing thing)
    {
        for (var i = 0; i < Things.Count; i++)
        {
            if (ReferenceEquals(Things[i], thing))
            {
                return i;
            }
        }
        return -1;
    }

    /// <summary>Puts everything into the order of urgency; equal ones keep the order of their source.</summary>
    /// <param name="notes">The notes of the follow-ups as this viewer reads them, in their order.</param>
    public static ShiftPlan Of(IReadOnlyList<JobRow> jobs, IReadOnlyList<AgentTestRow> tests,
        IReadOnlyList<FollowupDashboardItem> followups, IReadOnlyList<string?> notes,
        IReadOnlyList<ShiftAcknowledgment> acknowledgments, DateTime nowUtc)
    {
        var today = MeetingTime.Day(nowUtc);
        return new ShiftPlan(jobs.Select(j => FromJob(j, today))
            .Concat(tests.Select(t => FromTest(t, nowUtc, today)))
            .Concat(followups.Select((f, i) => FromFollowup(f, i < notes.Count ? notes[i] : null, nowUtc, today)))
            .Concat(acknowledgments.Select(a => FromEntry(a, nowUtc, today)))
            .OrderBy(t => t.Pressure)
            .ThenBy(t => t.Day ?? DateOnly.MaxValue)
            .ThenByDescending(t => t.Weight)
            .ToList());
    }

    private static ShiftThing FromJob(JobRow job, DateOnly today)
    {
        // a due date is a plain day
        DateOnly? day = job.DueDate is { } due ? DateOnly.FromDateTime(due) : null;
        var (pressure, when) = Press(day, today);
        return new ShiftThing(ShiftThingKind.Task, job.Id, job.Title, $"/aufgaben/{job.Id}", pressure, day, when,
            $"{JobStatusDisplay.Name(job.Status)}, Priorität {JobPriorityDisplay.Name(job.Priority)}, {job.CaseNumber}",
            (int)job.Priority, job.MayStatusChange);
    }

    private static ShiftThing FromFollowup(FollowupDashboardItem item, string? note, DateTime nowUtc, DateOnly today)
    {
        var day = MeetingTime.Day(item.DueAt);
        var (pressure, when) = Press(day, today);
        var clock = item.HasTime ? ReminderTimes.Clock(item.DueAt) : null;
        if (clock is not null)
        {
            when = pressure switch
            {
                ShiftPressure.Today => item.DueAt > nowUtc ? $"Heute um {clock}" : $"Heute seit {clock} fällig",
                ShiftPressure.Later => $"{when} um {clock}",
                _ => when,
            };
        }
        return new ShiftThing(ShiftThingKind.Followup, item.Id, RecordNames.Short(item.Display), item.Href ?? FollowupPlanRules.Route, pressure, day, when,
            note, 1, Clock: clock);
    }

    private static ShiftThing FromTest(AgentTestRow test, DateTime nowUtc, DateOnly today)
    {
        var href = $"/tests/{test.AssignmentId}";
        if (test.HasClock)
        {
            return new ShiftThing(ShiftThingKind.Test, test.AssignmentId, test.TestTitle, href, ShiftPressure.Running, null,
                $"Läuft, noch bis {MonthWords.Local(test.DeadlineAt!.Value).ToString("HH:mm", CultureInfo.InvariantCulture)}", "Schon begonnen.", 3);
        }
        DateOnly? day = test.DueAt is { } due ? MeetingTime.Day(due) : null;
        var (pressure, when) = test.IsOverdue(nowUtc) ? (ShiftPressure.Late, "Die Frist ist abgelaufen") : Press(day, today);
        return new ShiftThing(ShiftThingKind.Test, test.AssignmentId, test.TestTitle, href, pressure, day, when,
            test.StartedAt is null ? "Noch nicht begonnen." : "Schon begonnen.", 2);
    }

    private static ShiftThing FromEntry(ShiftAcknowledgment entry, DateTime nowUtc, DateOnly today)
    {
        DateOnly? day = entry.DueAt is { } due ? MeetingTime.Day(due) : null;
        var (pressure, when) = AcknowledgmentRules.IsOverdue(entry.DueAt, nowUtc)
            ? (ShiftPressure.Late, "Die Frist ist abgelaufen")
            : day == today ? (ShiftPressure.Today, $"Bis heute, {MonthWords.Local(entry.DueAt!.Value).ToString("HH:mm", CultureInfo.InvariantCulture)}")
            : (ShiftPressure.Waiting, day is { } later ? $"Frist {Until(later, today)}" : $"Offen {ListWording.Since(entry.Since, nowUtc)}");
        return new ShiftThing(entry.IsRegulation ? ShiftThingKind.Paragraph : ShiftThingKind.Notice, entry.Id,
            entry.IsRegulation ? entry.Title.Replace(" · ", ", ", StringComparison.Ordinal) : entry.Title, entry.Href,
            pressure, day, when,
            entry.IsRegulation ? "Ein Absatz der Dienstverordnung." : entry.Important ? "Ein wichtiger Aushang." : "Ein Aushang am Schwarzen Brett.",
            entry.IsRegulation || entry.Important ? 2 : 1);
    }

    private static (ShiftPressure Pressure, string When) Press(DateOnly? day, DateOnly today)
        => day is not { } due ? (ShiftPressure.Undated, "Ohne Frist")
            : due < today ? (ShiftPressure.Late, $"Überfällig {ListWording.Since(Noon(due), Noon(today))}")
            : due == today ? (ShiftPressure.Today, "Heute fällig")
            : (ShiftPressure.Later, $"Fällig {Until(due, today)}");

    private static string Until(DateOnly day, DateOnly today) => ListWording.Until(Noon(day), Noon(today));

    // noon is the same day in every zone
    private static DateTime Noon(DateOnly day) => day.ToDateTime(new TimeOnly(12, 0), DateTimeKind.Utc);

    /// <summary>Day and month.</summary>
    public static string Short(DateOnly day) => day.ToString("dd.MM.", CultureInfo.InvariantCulture);
}
