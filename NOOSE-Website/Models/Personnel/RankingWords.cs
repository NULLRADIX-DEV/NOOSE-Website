using NOOSE_Website.Models.Analysis;
using NOOSE_Website.Models.Decorations;
using NOOSE_Website.Models.Gamification;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Scenes;

namespace NOOSE_Website.Models.Personnel;

/// <summary>The ranking as the service returned it, with the leadership listed separately without places.</summary>
public static class RankingWords
{
    public const string Ranked = "wertung";
    public const string Beside = "ausser-wertung";

    /// <summary>What can stand behind the name beside the points.</summary>
    public static IReadOnlyList<(string Key, string Label, Func<LeaderboardEntry, int> Of)> Figures { get; } =
    [
        ("texte", "Punkte für Texte", e => e.TextPoints),
        ("akten", "Akten", e => e.Records),
        ("berichte", "Berichte", e => e.Reports),
        ("einsaetze", "Einsätze", e => e.Operations),
        ("doks", "Dokumente", e => e.Docs),
        ("verknuepfungen", "Verknüpfungen", e => e.Links),
        ("einstufungen", "Einstufungen", e => e.Classifications),
        ("beobachtungen", "Beobachtungen", e => e.Observations),
        ("geloest", "Gelöste Fälle", e => e.SolvedCases),
        ("fotos", "Fotos", e => e.Photos),
    ];

    /// <summary>The figure of a <c>?zahl=</c> value, else the first.</summary>
    public static string Known(string? key) => Figures.Any(f => f.Key == key) ? key! : Figures[0].Key;

    public static InsightView View(LeaderboardView board, string period, string figure, IReadOnlyDictionary<string, IReadOnlyList<DecorationPlaqueView>> plaques)
    {
        var chosen = Figures.First(f => f.Key == Known(figure));
        var best = Math.Max(1, board.Ranked.Count == 0 ? 0 : board.Ranked.Max(e => e.Points));
        InsightRow Line(LeaderboardEntry entry, string? place)
        {
            var count = chosen.Of(entry);
            var work = Figures.Skip(1).Where(f => f.Of(entry) > 0).Select(f => Counted(f.Key, f.Label, f.Of(entry))).ToList();
            var preview = new PreviewView($"{(place is null ? "Außer Wertung" : $"Platz {place}")} mit {NumberWords.Digits(entry.Points)} {(entry.Points == 1 ? "Punkt" : "Punkten")}, davon {NumberWords.Digits(entry.TextPoints)} für Texte.",
                null, StaffWords.Honours(plaques.GetValueOrDefault(entry.AgentId)) is { } honours ? [("Ehrenzeichen", honours)] : [],
                work.Count == 0 ? null : $"{NumberWords.Join(work)}.");
            return new InsightRow(NumberWords.Digits(entry.Points), place is null ? StaffWords.Name(entry.Codename) : $"{place}. {StaffWords.Name(entry.Codename)}",
                Counted(chosen.Key, chosen.Label, count), StaffPages.File(entry.AgentId), preview);
        }

        var places = board.Ranked.ToDictionary(e => e.AgentId, e => e.Position.ToString(NumberWords.German), StringComparer.Ordinal);
        var race = Insight.Paged(Ranked, "Wertung", Sentence(board, period), board.Ranked, e => Line(e, places[e.AgentId]),
            (page, current, from) => current < 0 && from == 0 ? StaffScenes.Podium(Runners(page)) : StaffScenes.Race(Runners(page), best, current));
        race = race with { Note = "Jeder Beitrag bringt Punkte, ausführliche Texte bringen mehr." };
        if (board.OutOfCompetition.Count == 0)
        {
            return new InsightView("Wer liegt vorn?", [race]);
        }
        var most = Math.Max(1, board.OutOfCompetition.Max(e => e.Points));
        var beside = Insight.Paged(Beside, "Außer Wertung", "Ab Deputy Section Chief zählt die Arbeit weiter mit, belegt aber keinen Platz.",
            board.OutOfCompetition, e => Line(e, null), (page, current, _) => StaffScenes.Race(Runners(page), most, current));
        return new InsightView("Wer liegt vorn?", [race, beside]);
    }

    /// <summary>A number with its noun, singular for one.</summary>
    public static string Counted(string key, string label, int count) => count != 1 ? $"{NumberWords.Digits(count)} {label}" : key switch
    {
        "texte" => "1 Punkt für Texte",
        "akten" => "1 Akte",
        "berichte" => "1 Bericht",
        "einsaetze" => "1 Einsatz",
        "doks" => "1 Dokument",
        "verknuepfungen" => "1 Verknüpfung",
        "einstufungen" => "1 Einstufung",
        "beobachtungen" => "1 Beobachtung",
        "geloest" => "1 gelöster Fall",
        "fotos" => "1 Foto",
        _ => $"1 {label}",
    };

    private static IReadOnlyList<(string Name, int Points)> Runners(IReadOnlyList<LeaderboardEntry> entries)
        => entries.Select(e => (StaffWords.Name(e.Codename), e.Points)).ToList();

    /// <summary>Who leads and by how much.</summary>
    public static string Sentence(LeaderboardView board, string period)
    {
        if (board.Ranked.Count == 0)
        {
            return board.OutOfCompetition.Count == 0 ? $"{period}: Noch wurde keine zählbare Ermittlungsarbeit erfasst."
                : $"{period}: Nur die Führungsebene hat Punkte gesammelt, und die steht außer Wertung.";
        }
        var first = board.Ranked[0];
        var name = StaffWords.Name(first.Codename);
        if (board.Ranked.Count == 1)
        {
            return $"{period}: {name} läuft allein.";
        }
        var ahead = first.Points - board.Ranked[1].Points;
        return ahead == 0 ? $"{period}: {name} und {StaffWords.Name(board.Ranked[1].Codename)} liegen gleichauf."
            : $"{period}: {name} führt mit {NumberWords.Digits(ahead)} {(ahead == 1 ? "Punkt" : "Punkten")} Vorsprung.";
    }
}
