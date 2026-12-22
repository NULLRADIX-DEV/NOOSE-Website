using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Cases;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.DrugRoutes;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.Groups;
using NOOSE_Website.Data.Entities.Operations;
using NOOSE_Website.Data.Entities.Parties;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Services;

/// <summary>The classified record behind an in-app link, for notices that outlive the right to it or leave the site.</summary>
public static class LinkedRecords
{
    /// <summary>What a stored line reads once its record is closed to the reader or gone for good.</summary>
    /// <remarks>One wording for both: telling them apart would say that a restricted record still exists.</remarks>
    public const string Withdrawn = "Diese Akte ist für dich nicht mehr verfügbar.";

    private static readonly string[] Types =
    [
        nameof(Person), nameof(Faction), nameof(PersonGroup), nameof(Party), nameof(DrugRoute), nameof(Operation),
        nameof(Case), nameof(Document),
    ];

    /// <summary>The record a link points at; null for any other target.</summary>
    public static (string Type, string Id)? Of(string? href)
    {
        var path = (href ?? string.Empty).Split('?', '#')[0];
        var id = path[(path.LastIndexOf('/') + 1)..];
        if (id.Length == 0)
        {
            return null;
        }
        foreach (var type in Types)
        {
            if (string.Equals(SearchNavigation.For(type, id), path, StringComparison.Ordinal))
            {
                return (type, id);
            }
        }
        return null;
    }

    /// <summary>The link as a Discord channel may carry it: null when its record is above FAP.</summary>
    public static async Task<string?> ForChannelAsync(AppDbContext db, string? href, CancellationToken cancellationToken = default)
    {
        if (Of(href) is not { } record)
        {
            return href;
        }
        return await RecordVisibility.StoredLevelAsync(db, record.Type, record.Id, cancellationToken) is { } level
            && !DocumentClassificationRules.IsChannelSafe(level)
                ? null
                : href;
    }

    /// <summary>Of these accounts, who may be told about the record behind the link, in the bell or outside the site.</summary>
    /// <remarks>An open record and any other target keep everyone; from FAP on the recipient's own clearance decides.</remarks>
    public static async Task<IReadOnlyCollection<string>> MayBeToldAsync(AppDbContext db, string? href,
        IReadOnlyCollection<string> recipientIds, DateTime utcNow, CancellationToken cancellationToken = default)
    {
        if (recipientIds.Count == 0 || Of(href) is not { } record)
        {
            return recipientIds;
        }
        var level = await RecordVisibility.StoredLevelAsync(db, record.Type, record.Id, cancellationToken);
        if (level is null or DocumentClassification.None)
        {
            return recipientIds;
        }
        var ids = recipientIds.ToList();
        var cleared = (await db.Users.AsNoTracking().Where(u => ids.Contains(u.Id))
                .WhoMaySee(db, record.Type, record.Id, level.Value, utcNow)
                .Select(u => u.Id)
                .ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.Ordinal);
        return ids.Where(cleared.Contains).ToList();
    }
}
