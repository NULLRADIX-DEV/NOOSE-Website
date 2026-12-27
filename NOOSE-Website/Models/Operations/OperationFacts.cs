using System.Globalization;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;

namespace NOOSE_Website.Models.Operations;

/// <summary>What the head of an operation page knows; the caller leaves out what the viewer may not see.</summary>
public sealed record OperationFactInput
{
    public OperationStatus Status { get; init; } = OperationStatus.Planned;
    public DateTime? Start { get; init; }
    public DateTime? End { get; init; }
    public string? Place { get; init; }

    /// <summary>Codenames of the investigation leads.</summary>
    public IReadOnlyList<string> Leads { get; init; } = [];

    public DocumentClassification Secrecy { get; init; } = DocumentClassification.None;
    public Classification Classification { get; init; } = Classification.Unknown;
    public bool IsPartner { get; init; }
    public DateTime ChangedAt { get; init; }
    public bool Stale { get; init; }
    public bool Archived { get; init; }
    public DateTime? ArchivedAt { get; init; }
    public string? ArchiveReason { get; init; }
}

/// <summary>Sentences that change what one may do, and the facts of the head.</summary>
public sealed record OperationHeadFacts(IReadOnlyList<NoticeView> Notices, IReadOnlyList<FactView> Facts);

/// <summary>Which states of an operation stand above the facts, and the facts in their order.</summary>
public static class OperationFacts
{
    private const string Open = "Offen";

    public static OperationHeadFacts Choose(OperationFactInput input, DateTime nowUtc)
        => new(Notices(input, nowUtc), FactSelection.Take(Candidates(input, nowUtc)));

    /// <summary>"28.12., 04:00 Uhr", with the year when it differs.</summary>
    public static string? Moment(DateTime? utc)
    {
        if (utc is not { } value)
        {
            return null;
        }
        var local = DateTime.SpecifyKind(value, DateTimeKind.Utc).ToLocalTime();
        var day = local.ToString(local.Year == DateTime.Now.Year ? "dd.MM." : "dd.MM.yyyy", CultureInfo.InvariantCulture);
        return $"{day}, {local.ToString("HH:mm", CultureInfo.InvariantCulture)} Uhr";
    }

    private static List<NoticeView> Notices(OperationFactInput input, DateTime nowUtc)
    {
        var notices = new List<NoticeView>();
        if (input.Archived)
        {
            var when = input.ArchivedAt is { } at ? $" seit dem {at.ToLocalTime():dd.MM.yyyy}" : string.Empty;
            var reason = string.IsNullOrWhiteSpace(input.ArchiveReason) ? string.Empty : $" Grund: {input.ArchiveReason.Trim()}";
            notices.Add(new NoticeView($"Diese Akte ist{when} archiviert und steht in keiner Liste und Standardsuche.{reason}"));
        }
        if (input.Stale)
        {
            notices.Add(new NoticeView($"Diese Akte ist {ListWording.Since(input.ChangedAt, nowUtc)} unverändert und gilt als veraltet."));
        }
        return notices;
    }

    // the order is the priority: what no longer fits drops from the end
    private static IEnumerable<FactView?> Candidates(OperationFactInput input, DateTime nowUtc)
    {
        yield return new FactView("Status", OperationStatusDisplay.Name(input.Status));
        yield return new FactView("Beginn", Moment(input.Start) ?? Open);
        yield return new FactView("Ende", Moment(input.End) ?? Open);
        yield return new FactView("Ort", input.Place);
        yield return new FactView("Leitung", input.Leads.Count == 0 ? null : string.Join(", ", input.Leads));
        yield return new FactView("Freigabe", input.Secrecy != DocumentClassification.None
            ? DocumentClassificationDisplay.ChipLabel(input.Secrecy)
            : input.IsPartner ? null : Open);
        if (input.Classification != Classification.Unknown)
        {
            yield return new FactView("Einstufung", ClassificationDisplay.Name(input.Classification));
        }
        // the stale sentence already says it
        if (!input.Stale)
        {
            yield return new FactView("Geändert", ListWording.Day(input.ChangedAt, nowUtc));
        }
    }
}
