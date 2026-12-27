using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Organisations;

namespace NOOSE_Website.Models.Factions;

/// <summary>What the head of a faction page knows; the caller leaves out what the viewer may not see.</summary>
public sealed record FactionFactInput
{
    /// <summary>Set with the section "gefaehrdung".</summary>
    public bool ShowsHazard { get; init; }

    public int? Score { get; init; }
    public bool State { get; init; }
    public bool Bad { get; init; }

    /// <summary>Listed members; null without the section or while loading.</summary>
    public int? Members { get; init; }

    public int? Estimated { get; init; }

    /// <summary>Codenames of the investigation leads.</summary>
    public IReadOnlyList<string> Leads { get; init; } = [];

    public DocumentClassification Secrecy { get; init; } = DocumentClassification.None;
    public Classification Classification { get; init; } = Classification.Unknown;
    public bool IsPartner { get; init; }
    public FactionFreshness? Freshness { get; init; }
    public string? Colour { get; init; }
    public string? Radio { get; init; }
    public string? IssuingTimes { get; init; }
    public bool Archived { get; init; }
    public DateTime? ArchivedAt { get; init; }
    public string? ArchiveReason { get; init; }
}

/// <summary>Sentences that change what one may do, and the facts of the head.</summary>
public sealed record FactionHeadFacts(IReadOnlyList<NoticeView> Notices, IReadOnlyList<FactView> Facts);

/// <summary>Which states of a faction stand above the facts, and the facts in their order.</summary>
public static class FactionFacts
{
    public const string ColourLabel = "Erkennungsfarbe";

    public static FactionHeadFacts Choose(FactionFactInput input, DateTime nowUtc)
        => new(Notices(input), FactSelection.Take(Candidates(input, nowUtc)));

    private static List<NoticeView> Notices(FactionFactInput input)
    {
        var notices = new List<NoticeView>();
        if (input.Archived)
        {
            var when = input.ArchivedAt is { } at ? $" seit dem {at.ToLocalTime():dd.MM.yyyy}" : string.Empty;
            var reason = string.IsNullOrWhiteSpace(input.ArchiveReason) ? string.Empty : $" Grund: {input.ArchiveReason.Trim()}";
            notices.Add(new NoticeView($"Diese Akte ist{when} archiviert und steht in keiner Liste und Standardsuche.{reason}"));
        }
        return notices;
    }

    // the order is the priority: what no longer fits drops from the end
    private static IEnumerable<FactView?> Candidates(FactionFactInput input, DateTime nowUtc)
    {
        // state factions are not rated
        if (input.ShowsHazard && !input.State)
        {
            var level = LevelView.FromScore(input.Score);
            yield return new FactView("Gefährdung", input.Score is { } score ? $"{level.Word}, {score} von 100" : level.Word,
                Level: level);
        }
        if (input.Classification != Classification.Unknown)
        {
            yield return new FactView("Einstufung", ClassificationDisplay.Name(input.Classification));
        }
        if (input.Members is { } members)
        {
            yield return new FactView("Mitglieder",
                input.Estimated is > 0 ? $"{members} von {input.Estimated} erfasst" : $"{members}");
        }
        yield return new FactView("Ermittlungsleitung", input.Leads.Count == 0 ? null : string.Join(", ", input.Leads));
        yield return new FactView("Kennzeichen", input.State
            ? FactionFieldDisplay.Label(FactionStanding.State)
            : input.Bad ? FactionFieldDisplay.Label(FactionStanding.Bad) : null);
        if (input.Freshness is { } fresh)
        {
            var value = fresh.Level == RecencyLevel.Fresh
                ? RecencyLevelDisplay.Name(fresh.Level)
                : $"{RecencyLevelDisplay.Name(fresh.Level)}, {FactionRecencyFacetDisplay.Name(fresh.Oldest)} " +
                  ListWording.Since(fresh.Reference, nowUtc);
            yield return new FactView("Stand", value, Urgent: fresh.Level == RecencyLevel.Stale);
        }
        yield return new FactView("Freigabe", input.Secrecy != DocumentClassification.None
            ? DocumentClassificationDisplay.ChipLabel(input.Secrecy)
            : input.IsPartner ? null : "Offen");
        yield return new FactView(ColourLabel, input.Colour);
        yield return new FactView("Funk", input.Radio);
        yield return new FactView("Aufstellung", input.IssuingTimes);
    }
}
