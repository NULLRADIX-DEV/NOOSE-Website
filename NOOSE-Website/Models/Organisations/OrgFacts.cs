using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Organisations;

/// <summary>Sentences that change what one may do, and the facts of the head.</summary>
public sealed record OrgHeadFacts(IReadOnlyList<NoticeView> Notices, IReadOnlyList<FactView> Facts);

/// <summary>Freshness of a person group or a party: one stamp.</summary>
public sealed record OrgFreshness(RecencyLevel Level, DateTime Reference)
{
    /// <summary>Exempt and archived files always read as current.</summary>
    public static OrgFreshness For(OrgHead head, RecencySettings settings, DateTime nowUtc)
    {
        var forced = head.AgingDisabled || settings.AgingDisabled || head.Archived;
        var level = forced
            ? RecencyLevel.Fresh
            : RecencyAssessment.Level(settings.WarningDays, settings.StaleDays, head.Changed, nowUtc);
        return new OrgFreshness(level, head.Changed);
    }
}

/// <summary>What the head of a person group or a party knows; the caller leaves out what the viewer may not see.</summary>
public sealed record OrgFactInput
{
    public Classification Classification { get; init; } = Classification.Unknown;

    /// <summary>Listed members; null for partners or while loading.</summary>
    public int? Members { get; init; }

    public int? Estimated { get; init; }

    /// <summary>Codenames of the investigation leads.</summary>
    public IReadOnlyList<string> Leads { get; init; } = [];

    public DocumentClassification Secrecy { get; init; } = DocumentClassification.None;
    public bool IsPartner { get; init; }
    public OrgFreshness? Freshness { get; init; }
    public bool Archived { get; init; }
    public DateTime? ArchivedAt { get; init; }
    public string? ArchiveReason { get; init; }
}

/// <summary>What the heads of the three organisations share, and the facts of groups and parties.</summary>
public static class OrgFacts
{
    public const string ColourLabel = "Erkennungsfarbe";

    /// <summary>The head of a person group or a party; numbers and names come already gated.</summary>
    public static OrgHeadFacts For(OrgHead head, OrgPicture picture, RecencySettings? recency,
        IReadOnlyList<string> leads, bool partner, DateTime nowUtc)
        => Choose(new OrgFactInput
        {
            Classification = head.Classification,
            Members = picture.MemberCount,
            Estimated = picture.Estimated,
            Leads = leads,
            Secrecy = head.Secrecy,
            IsPartner = partner,
            Freshness = recency is null ? null : OrgFreshness.For(head, recency, nowUtc),
            Archived = head.Archived,
            ArchivedAt = head.ArchivedAt,
            ArchiveReason = head.ArchiveReason,
        }, nowUtc);

    public static OrgHeadFacts Choose(OrgFactInput input, DateTime nowUtc)
        => new(Notices(input.Archived, input.ArchivedAt, input.ArchiveReason), FactSelection.Take(Candidates(input, nowUtc)));

    public static List<NoticeView> Notices(bool archived, DateTime? archivedAt, string? archiveReason)
    {
        var notices = new List<NoticeView>();
        if (archived)
        {
            var when = archivedAt is { } at ? $" seit dem {at.ToLocalTime():dd.MM.yyyy}" : string.Empty;
            var reason = string.IsNullOrWhiteSpace(archiveReason) ? string.Empty : $" Grund: {archiveReason.Trim()}";
            notices.Add(new NoticeView($"Diese Akte ist{when} archiviert und steht in keiner Liste und Standardsuche.{reason}"));
        }
        return notices;
    }

    public static FactView Members(int listed, int? estimated)
        => new("Mitglieder", estimated is > 0 ? $"{listed} von {estimated} erfasst" : $"{listed}");

    public static FactView Secrecy(DocumentClassification secrecy, bool partner)
        => new("Freigabe", secrecy != DocumentClassification.None
            ? DocumentClassificationDisplay.ChipLabel(secrecy)
            : partner ? null : "Offen");

    // the order is the priority: what no longer fits drops from the end
    private static IEnumerable<FactView?> Candidates(OrgFactInput input, DateTime nowUtc)
    {
        if (input.Classification != Classification.Unknown)
        {
            yield return new FactView("Einstufung", ClassificationDisplay.Name(input.Classification));
        }
        if (input.Members is { } members)
        {
            yield return Members(members, input.Estimated);
        }
        yield return new FactView("Ermittlungsleitung", input.Leads.Count == 0 ? null : string.Join(", ", input.Leads));
        if (input.Freshness is { } fresh)
        {
            var value = fresh.Level == RecencyLevel.Fresh
                ? RecencyLevelDisplay.Name(fresh.Level)
                : $"{RecencyLevelDisplay.Name(fresh.Level)}, {ListWording.Since(fresh.Reference, nowUtc)}";
            yield return new FactView("Stand", value, Urgent: fresh.Level == RecencyLevel.Stale);
        }
        yield return Secrecy(input.Secrecy, input.IsPartner);
    }
}
