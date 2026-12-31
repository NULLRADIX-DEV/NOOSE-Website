using NOOSE_Website.Models.CounterIntel;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Analysis;

/// <summary>What each part of a rule does, in the words of its sheet.</summary>
public static class RuleWords
{
    /// <summary>Monday first.</summary>
    public static readonly IReadOnlyList<DayOfWeek> Weekdays =
        [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday];

    public static string Actions(CounterIntelRuleDefinition rule)
        => rule.Actions.Count == 0 ? "alles" : string.Join(", ", rule.Actions.Select(CounterIntelActionKindDisplay.Name));

    public static string Target(CounterIntelRuleDefinition rule)
    {
        var parts = new List<string>();
        Add(parts, rule.EntityTypes.Count, "ein Aktentyp", "Aktentypen");
        Add(parts, rule.EntityIds.Count, "eine bestimmte Akte", "bestimmte Akten");
        if (rule.ClassifiedOnly is { } classified)
        {
            parts.Add(classified ? "nur eingestufte" : "keine eingestuften");
        }
        Add(parts, rule.Classifications.Count, "eine Einstufung", "Einstufungen");
        Add(parts, rule.TagIds.Count, "ein Tag", "Tags");
        return parts.Count == 0 ? "alle Akten" : string.Join(", ", parts);
    }

    public static string Actor(CounterIntelRuleDefinition rule)
    {
        var parts = new List<string>();
        Add(parts, rule.ActorRanks.Count, "ein Dienstgrad", "Dienstgrade");
        Add(parts, rule.ActorIds.Count, "ein bestimmter Agent", "bestimmte Agenten");
        if (rule.ExcludedActorIds.Count > 0)
        {
            parts.Add($"{NumberWords.Count(rule.ExcludedActorIds.Count, "ein Agent", "Agenten")} ausgenommen");
        }
        Flag(parts, rule.RequireTru, "HRT");
        Flag(parts, rule.RequireHrb, "Administration");
        Flag(parts, rule.RequireAdmin, "Admin");
        if (rule.ActorSharesOrgWithTarget is { } shares)
        {
            parts.Add(shares ? "teilt eine Organisation" : "teilt keine Organisation");
        }
        if (rule.PartnerScope != CounterIntelPartnerScope.Any)
        {
            parts.Add(CounterIntelPartnerScopeDisplay.Name(rule.PartnerScope));
        }
        return parts.Count == 0 ? "alle Agenten" : string.Join(", ", parts);
    }

    public static string Time(CounterIntelRuleDefinition rule)
    {
        var hours = rule.IsAllDay ? "den ganzen Tag" : $"{rule.FromHour} bis {rule.ToHour} Uhr";
        return rule.Weekdays.Count is > 0 and < 7
            ? $"{hours}, {string.Join(", ", Weekdays.Where(rule.Weekdays.Contains).Select(d => DayName(d)[..2]))}"
            : hours;
    }

    /// <summary>"ab 10 verschiedenen Akten pro Tag" and the like.</summary>
    public static string Trigger(CounterIntelRuleDefinition rule)
        => CounterIntelRuleDisplay.Trigger(rule).Replace("≥", "ab", StringComparison.Ordinal);

    public static string DayName(DayOfWeek day) => NumberWords.German.DateTimeFormat.GetDayName(day);

    private static void Add(List<string> parts, int count, string one, string many)
    {
        if (count > 0)
        {
            parts.Add(NumberWords.Count(count, one, many));
        }
    }

    private static void Flag(List<string> parts, bool? value, string label)
    {
        if (value is { } only)
        {
            parts.Add(only ? $"nur {label}" : $"ohne {label}");
        }
    }
}
