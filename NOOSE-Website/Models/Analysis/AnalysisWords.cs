using NOOSE_Website.Services.Usage;

namespace NOOSE_Website.Models.Analysis;

/// <summary>How the anonymous counters come about, in plain words.</summary>
public static class AnalysisWords
{
    public static IReadOnlyList<string> Usage { get; } =
    [
        "Gezählt wird nur, welche Funktion an welchem Tag wie oft benutzt wurde und von wie vielen verschiedenen Agenten.",
        "Nie gespeichert wird, wer es war, welche Akte offen war, wonach gesucht oder was FIBI gefragt wurde, und auch keine Uhrzeit.",
        $"Hatte eine Funktion an keinem Tag mindestens {UsageRules.MinShownAgents} verschiedene Agenten, steht statt der Zahl „wenig“.",
        "Agenten-Tage sind je Tag die verschiedenen Agenten, über den Zeitraum addiert. Dieselbe Person an zwei Tagen zählt zweimal.",
        $"Wer nicht mitgezählt werden will, schaltet das im Profil ab. Aufbewahrt werden die Zahlen {UsageRules.RetentionDays} Tage. "
            + "Sie zeigen, welche Funktionen niemand findet, und überwachen niemanden. Nur Admins sehen sie, weder die Führung noch die Aufsicht.",
    ];

    public static IReadOnlyList<string> LoadTimes { get; } =
    [
        "Gemessen wird, wie lange es vom Klick bis zum fertigen Inhalt dauert, nach dem kein Ladebalken mehr läuft. Die erste Reaktion ist die erste sichtbare Änderung.",
        "Dazu kommen die Abfragen an die Datenbank, die der Klick ausgelöst hat. Meist heißt: die Hälfte war schneller, die andere langsamer.",
        $"Unter {OfficeInsights.FewSamples} Messungen schwanken die Werte noch stark. Sie sind aus Zeitstufen geschätzt und auf wenige Millisekunden genau.",
        "Gespeichert werden nur Seite, Tag und Build, nie die Akte, der Agent oder die Uhrzeit. "
            + $"Wer im Profil die Nutzungsstatistik abschaltet, wird auch hier nicht gemessen. Aufbewahrt werden die Zahlen {LoadTimeRules.RetentionDays} Tage. Nur Admins sehen sie.",
    ];

    /// <summary>A page the service refused, in its own words.</summary>
    public static InsightView Refused(string reason) => new("Das darfst du nicht sehen", [Insight.Nothing("zu", "Gesperrt", reason)]);
}
