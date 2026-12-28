namespace NOOSE_Website.Models.Calendar;

/// <summary>Where an entry of the calendar comes from.</summary>
public enum CalendarSource
{
    Appointment = 0,
    Operation = 1,
    Observation = 2,
    Job = 3,
    Followup = 4,
    FactionActivity = 5,
    PersonDoc = 6,
    Meeting = 7,
    Absence = 8,
    TeamAbsence = 9,
}

/// <summary>Requested calendar view.</summary>
public enum CalendarMode
{
    /// <summary>Personal agenda.</summary>
    My = 0,
    /// <summary>Agency-wide view.</summary>
    Authority = 1,
}

/// <summary>One entry of the calendar, its times local.</summary>
/// <param name="EntityType">Record this entry belongs to, as its CLR type name; null when there is none to name.
/// Only set where the producer already decided the viewer may know the record — a followup on a classified parent
/// carries no reference, exactly as it carries no title and no link.</param>
public record CalendarEntry(
    string Id,
    string Title,
    DateTime StartLocal,
    DateTime? EndLocal,
    bool WholeDay,
    CalendarSource Source,
    string? Href,
    bool Obsolete = false,
    string? EntityType = null,
    string? EntityId = null);

/// <summary>Display labels.</summary>
public static class CalendarDisplay
{
    public static string Name(CalendarSource source) => source switch
    {
        CalendarSource.Appointment => "Termine",
        CalendarSource.Operation => "Operationen",
        CalendarSource.Observation => "Observationen",
        CalendarSource.Job => "Aufgaben (fällig)",
        CalendarSource.Followup => "Wiedervorlagen",
        CalendarSource.FactionActivity => "Fraktions-Aktivitäten",
        CalendarSource.PersonDoc => "Personen-Doks",
        CalendarSource.Meeting => "Besprechungen",
        CalendarSource.Absence => "Meine Abmeldungen",
        CalendarSource.TeamAbsence => "Team-Abmeldungen",
        _ => "—",
    };

    public static readonly IReadOnlyList<CalendarSource> All = new[]
    {
        CalendarSource.Appointment,
        CalendarSource.Operation,
        CalendarSource.Observation,
        CalendarSource.Job,
        CalendarSource.Followup,
        CalendarSource.FactionActivity,
        CalendarSource.PersonDoc,
        CalendarSource.Meeting,
        CalendarSource.Absence,
        CalendarSource.TeamAbsence,
    };
}
