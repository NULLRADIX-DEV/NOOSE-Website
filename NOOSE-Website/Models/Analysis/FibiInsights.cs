using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Llm;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Analysis;

/// <summary>An agent's own quota in sentences and drawings; tokens only, never money.</summary>
public static class FibiInsights
{
    public static InsightView Of(LlmQuotaStatus status, IReadOnlyList<LlmWeekPoint> weeks, IReadOnlyList<LlmRequestRow> requests)
        => new("Wie viel darfst du noch fragen?", [Week(status), Weeks(weeks), Requests(requests)]);

    private static InsightTopic Week(LlmQuotaStatus status)
    {
        var glasses = new List<(string Name, double Used, double Limit)> { (status.PeriodLabel, status.Consumed, status.Available) };
        // the glasses come first, so pointing at one meets its line
        var rows = new List<InsightRow> { new(NumberWords.Digits(status.Consumed), "Diese Woche verbraucht", $"von {NumberWords.Digits(status.Available)}") };
        if (status.DailyLimit > 0)
        {
            glasses.Add(("Heute", status.ConsumedToday, status.DailyLimit));
            rows.Add(new InsightRow(NumberWords.Digits(status.ConsumedToday), "Heute verbraucht", $"höchstens {NumberWords.Digits(status.DailyLimit)}"));
        }
        var drawn = rows.Count;
        rows.Add(new InsightRow(NumberWords.Digits(status.BaseWeekly), "Grundkontingent", status.IsOverride ? "für dich gesetzt" : status.Rank is null ? "nach Behörde" : "nach Dienstgrad"));
        rows.Add(new InsightRow(NumberWords.Digits(status.CarryIn), "Übertrag der Vorwoche", $"höchstens {NumberWords.Digits(status.CarryCap)}",
            Preview: new PreviewView($"Vom Rest einer Woche gehen {status.CarryPercent}\u00a0% in die nächste.", null, [])));
        return new InsightTopic("woche", "Diese Woche", Left(status),
            rows.Select((row, i) => row with { Scene = AnalysisScenes.Left(glasses, i < drawn ? i : -1) }).ToList(), [AnalysisScenes.Left(glasses)])
        {
            Wide = true,
            Note = "Lange Antworten mit vielen Akten kosten mehr als eine kurze Rückfrage. Reicht es für einen Einsatz nicht, frag bei Atze nach.",
        };
    }

    private static string Left(LlmQuotaStatus status)
    {
        var next = status.NextResetLocal is { } reset ? $" Neues gibt es ab {FibiWords.Day(reset)}." : string.Empty;
        return status.IsBlocked ? $"Dein Kontingent ist aufgebraucht.{next}"
            : status.IsDayBlocked ? $"Für heute ist dein Anteil verbraucht, morgen früh geht es weiter. Diese Woche bleiben {NumberWords.Digits(status.Remaining)} Token."
            : $"Von {NumberWords.Digits(status.Available)} Token dieser Woche sind noch {NumberWords.Digits(status.Remaining)} übrig.{next}";
    }

    private static InsightTopic Weeks(IReadOnlyList<LlmWeekPoint> weeks)
    {
        const string key = "wochen";
        const string name = "Wochen";
        if (weeks.Count < 2)
        {
            return Insight.Nothing(key, name, "Für einen Vergleich braucht es zwei Wochen.");
        }
        var spans = weeks.Select(w => $"KW {w.Week}").ToList();
        SceneSeries[] series = [new("Verbraucht", weeks.Select(w => (double)w.Consumed).ToList()), new("Verfügbar", weeks.Select(w => (double)w.Available).ToList())];
        var most = weeks.MaxBy(w => w.Consumed)!;
        var rows = series.Select(s => new InsightRow(NumberWords.Digits(Math.Round(s.Values.Average())), s.Name, "im Schnitt je Woche")).ToList();
        return Insight.Whole(key, name, most.Consumed == 0 ? "Bisher hast du nichts verbraucht."
                : $"Am meisten hast du in KW {most.Week} gefragt: {NumberWords.Digits(most.Consumed)} Token.",
            rows, current => AnalysisScenes.River(spans, series, current)) with { Wide = true };
    }

    private static InsightTopic Requests(IReadOnlyList<LlmRequestRow> requests)
    {
        const string key = "anfragen";
        const string name = "Anfragen";
        if (requests.Count == 0)
        {
            return Insight.Nothing(key, name, "Du hast FIBI noch nicht gefragt.");
        }
        var failed = requests.Count(r => !r.Success);
        var cost = NumberWords.Digits(requests.Sum(r => r.QuotaTokens));
        var sentence = requests.Count == 1 ? $"Deine letzte Anfrage hat {cost} Token gekostet." : $"Deine letzten {NumberWords.Of(requests.Count)} Anfragen haben {cost} Token gekostet.";
        return Insight.Paged(key, name, failed == 0 ? sentence : $"{sentence} {NumberWords.Start(failed == 1 ? "eine" : NumberWords.Of(failed))} davon ging{(failed == 1 ? null : "en")} schief.",
            requests,
            r => new InsightRow(NumberWords.Digits(r.QuotaTokens), LlmFeatureDisplay.Name(r.Feature), r.Success ? MonthWords.Moment(r.TimestampUtc) : $"Fehler, {MonthWords.Moment(r.TimestampUtc)}"),
            (page, current, from) => AnalysisScenes.Heaps(page.Select(r => new ScenePart(LlmFeatureDisplay.Name(r.Feature), (int)Math.Min(int.MaxValue, r.QuotaTokens))).ToList(), current, from));
    }
}
