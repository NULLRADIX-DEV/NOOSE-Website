using System.Globalization;
using NOOSE_Website.Models.Analysis;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Timeline;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Shift;

/// <summary>The sentences of the shift.</summary>
public static class ShiftWording
{
    /// <summary>What is due, in one sentence.</summary>
    /// <param name="news">Mentions, chats and changed records nobody has to work off.</param>
    public static string Sentence(IReadOnlyList<ShiftThing> things, int news)
    {
        var running = things.Count(t => t.Pressure == ShiftPressure.Running);
        var late = things.Where(t => t.Pressure == ShiftPressure.Late).ToList();
        var others = things.Count - running - late.Count;
        if (running + late.Count == 0)
        {
            if (others == 0)
            {
                return news == 0 ? "Gerade hängt nichts an dir." : $"Nichts steht an, {News(news)}.";
            }
            var today = things.Count(t => t.Pressure == ShiftPressure.Today);
            return today > 0
                ? $"{Upper(Things(today))} heute fällig, überfällig ist nichts."
                : $"Nichts ist überfällig, {(others == 1 ? "eine Sache steht" : $"{NumberWords.Of(others)} Dinge stehen")} noch an.";
        }
        var clauses = new List<string>();
        if (running > 0)
        {
            clauses.Add(running == 1 ? "ein Test läuft" : $"{NumberWords.Of(running)} Tests laufen");
        }
        if (late.Count > 0)
        {
            clauses.Add($"{Nouns(late)} {(late.Count == 1 ? "ist" : "sind")} überfällig");
        }
        var after = others switch
        {
            0 => news == 0 ? "sonst ist alles ruhig" : News(news),
            1 => "eine weitere Sache wartet",
            _ => $"{NumberWords.Of(others)} weitere Dinge warten",
        };
        return $"{Upper(string.Join(" und ", clauses))}, {after}.";
    }

    /// <summary>What others did since the window began.</summary>
    public static string Since(ChronikDensity density, ShiftWindow window)
        => $"{density.Total.ToString("N0", DashboardWording.Culture)} {(density.Total == 1 ? "Änderung" : "Änderungen")} anderer an "
            + $"{density.DistinctRecords.ToString("N0", DashboardWording.Culture)} {(density.DistinctRecords == 1 ? "Akte" : "Akten")}, {Window(window)}.";

    /// <summary>The window of the news in words.</summary>
    public static string Window(ShiftWindow window) => window.Kind switch
    {
        ShiftWindowKind.FirstVisit => "in den letzten 24 Stunden",
        ShiftWindowKind.Capped => $"in den letzten {(int)ShiftRules.MaxLookBack.TotalDays} Tagen",
        _ => $"seit deinem Besuch am {MonthWords.Local(window.SinceUtc).ToString("dd.MM., HH:mm", CultureInfo.InvariantCulture)}",
    };

    /// <summary>How the kept records stand; null where the agent keeps none.</summary>
    public static string? Kept(IReadOnlyList<KeptRecord> kept)
    {
        var aging = ShiftNews.Aging(kept).Count;
        return (kept.Count, aging) switch
        {
            (0, _) => null,
            (1, 0) => "Die Akte, die du führst, ist aktuell.",
            (_, 0) => $"Alle {NumberWords.Of(kept.Count)} Akten, die du führst, sind aktuell.",
            (1, _) => "Die Akte, die du führst, braucht dich.",
            (_, 1) => $"Eine von {kept.Count} Akten, die du führst, braucht dich.",
            _ => $"{aging} von {kept.Count} Akten, die du führst, brauchen dich.",
        };
    }

    private static string News(int count)
        => count == 1 ? "eine Neuigkeit wartet auf dich" : $"{NumberWords.Of(count)} Neuigkeiten warten auf dich";

    private static string Things(int count) => count == 1 ? "eine Sache ist" : $"{NumberWords.Of(count)} Dinge sind";

    private static string Nouns(IReadOnlyList<ShiftThing> things)
    {
        // notices and paragraphs are both a confirmation
        var parts = things.GroupBy(t => t.Acknowledgment ? ShiftThingKind.Notice : t.Kind)
            .OrderBy(g => g.Key)
            .Select(g => Noun(g.Key, g.Count()))
            .ToList();
        return parts.Count == 1 ? parts[0] : $"{string.Join(", ", parts.Take(parts.Count - 1))} und {parts[^1]}";
    }

    private static string Noun(ShiftThingKind kind, int count)
    {
        var (one, many) = kind switch
        {
            ShiftThingKind.Task => ("eine Aufgabe", "Aufgaben"),
            ShiftThingKind.Followup => ("eine Wiedervorlage", "Wiedervorlagen"),
            ShiftThingKind.Test => ("ein Test", "Tests"),
            _ => ("eine Bestätigung", "Bestätigungen"),
        };
        return count == 1 ? one : $"{NumberWords.Of(count)} {many}";
    }

    private static string Upper(string text) => char.ToUpper(text[0], DashboardWording.Culture) + text[1..];
}
