using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;

namespace NOOSE_Website.Models.People;

/// <summary>What the head of a person page knows; the caller leaves out what the viewer may not see.</summary>
public sealed record PersonFactInput
{
    public string CaseNumber { get; init; } = string.Empty;
    public LifeStatus Life { get; init; } = LifeStatus.Alive;
    public DateTime? DeadUntil { get; init; }

    /// <summary>Internal wanted flag.</summary>
    public bool Wanted { get; init; }

    /// <summary>Case number of a published notice.</summary>
    public string? PublicCaseNumber { get; init; }

    public int? Score { get; init; }
    public Classification Classification { get; init; } = Classification.Unknown;
    public DocumentClassification Secrecy { get; init; } = DocumentClassification.None;
    public string? Group { get; init; }
    public bool GroupSuspected { get; init; }
    public string? GroupHref { get; init; }
    public DateTime? SeenAt { get; init; }
    public string? SeenPlace { get; init; }
    public string? Keeper { get; init; }

    /// <summary>Keeper and deputy, named in <see cref="Keeper"/>.</summary>
    public IReadOnlyList<NamedAgent> Keepers { get; init; } = [];
    public DateTime ChangedAt { get; init; }
    public bool Stale { get; init; }
    public bool Archived { get; init; }
    public DateTime? ArchivedAt { get; init; }
    public string? ArchiveReason { get; init; }

    /// <summary>Address of the informant file, when the viewer may know of it.</summary>
    public string? InformantHref { get; init; }
}

/// <summary>Sentences that change what one may do, and the facts of the head.</summary>
public sealed record PersonHeadFacts(IReadOnlyList<NoticeView> Notices, IReadOnlyList<FactView> Facts);

/// <summary>Which states of a person stand above the name's facts, and in which order.</summary>
public static class PersonFacts
{
    /// <summary>Label of the fact that says alive, dead or wanted.</summary>
    public const string Standing = "Lage";

    public static PersonHeadFacts Choose(PersonFactInput input, DateTime nowUtc)
        => new(Notices(input), FactSelection.Take(Candidates(input, nowUtc)));

    private static List<NoticeView> Notices(PersonFactInput input)
    {
        var notices = new List<NoticeView>();
        if (input.Archived)
        {
            var when = input.ArchivedAt is { } at ? $" seit dem {at.ToLocalTime():dd.MM.yyyy}" : string.Empty;
            var reason = string.IsNullOrWhiteSpace(input.ArchiveReason) ? string.Empty : $" Grund: {input.ArchiveReason.Trim()}";
            notices.Add(new NoticeView($"Diese Akte ist{when} archiviert und steht in keiner Liste und Standardsuche.{reason}"));
        }
        if (input.PublicCaseNumber is { } number)
        {
            notices.Add(new NoticeView($"Diese Akte ist öffentlich ausgeschrieben ({number})."));
        }
        if (input.InformantHref is { } informant)
        {
            notices.Add(new NoticeView("Diese Person wird als Informant geführt.", "Informantenakte öffnen", informant));
        }
        return notices;
    }

    private static IEnumerable<FactView?> Candidates(PersonFactInput input, DateTime nowUtc)
    {
        yield return Situation(input, nowUtc);
        if (input.Score is { } score)
        {
            var level = LevelView.FromScore(score);
            yield return new FactView("Gefährdung", level.Word, Level: level);
        }
        if (input.Classification != Classification.Unknown)
        {
            yield return new FactView("Einstufung", ClassificationDisplay.Name(input.Classification));
        }
        if (input.Secrecy != DocumentClassification.None)
        {
            yield return new FactView("Freigabe", DocumentClassificationDisplay.ChipLabel(input.Secrecy));
        }
        if (!string.IsNullOrWhiteSpace(input.Group))
        {
            yield return new FactView("Gruppe", input.GroupSuspected ? $"{input.Group} (Verdacht)" : input.Group,
                Href: input.GroupHref);
        }
        if (input.SeenAt is { } seen)
        {
            var where = ListWording.Where(input.SeenPlace);
            var day = ListWording.Day(seen, nowUtc);
            yield return new FactView("Zuletzt", where is null ? day : $"{day} {where}");
        }
        yield return new FactView("Aktenführung", input.Keeper) { Agents = input.Keepers };
        if (input.Stale)
        {
            yield return new FactView("Stand", $"Veraltet, {ListWording.Since(input.ChangedAt, nowUtc)} unverändert");
        }
        yield return new FactView("Aktenzeichen", input.CaseNumber);
        if (!input.Stale)
        {
            yield return new FactView("Geändert", ListWording.Day(input.ChangedAt, nowUtc));
        }
    }

    private static FactView Situation(PersonFactInput input, DateTime nowUtc)
    {
        var life = LifeStatusLogic.Effective(input.Life, input.DeadUntil, nowUtc);
        if (input.Wanted)
        {
            var also = life == LifeStatus.Alive ? string.Empty : $", {LifeStatusDisplay.Name(life).ToLowerInvariant()}";
            return new FactView(Standing, "Zur Fahndung" + also, Urgent: true);
        }
        if (LifeStatusLogic.IsDeadWindow(input.Life, input.DeadUntil, nowUtc))
        {
            return new FactView(Standing, $"Tot bis {input.DeadUntil!.Value.ToLocalTime():HH:mm} Uhr");
        }
        return new FactView(Standing, life == LifeStatus.Alive ? "Auf freiem Fuß" : LifeStatusDisplay.Name(life));
    }
}
