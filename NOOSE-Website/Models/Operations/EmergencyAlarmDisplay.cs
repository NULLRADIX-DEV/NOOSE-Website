using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Models.Operations;

/// <summary>Display names of an emergency alarm's target and answers.</summary>
public static class EmergencyAlarmDisplay
{
    /// <summary>Short name of the target; null = all agents.</summary>
    public static string Target(Division? target) => target is { } d ? DivisionDisplay.Short(d) : "Alle Agenten";

    /// <summary>Name of the call-out's kind.</summary>
    public static string Kind(EmergencyAlarmKind kind) => kind == EmergencyAlarmKind.Ping ? "Ping" : "Einsatzalarm";

    /// <summary>Target as shown; a classified call-out reaches HRT and leadership.</summary>
    public static string Target(Division? target, bool isClassified)
        => isClassified ? "HRT und Führung (VS)" : Target(target);

    public static string Answer(EmergencyAlarmAnswer? answer) => answer switch
    {
        EmergencyAlarmAnswer.Coming => "Komme",
        EmergencyAlarmAnswer.NotComing => "Komme nicht",
        _ => "Offen",
    };
}
