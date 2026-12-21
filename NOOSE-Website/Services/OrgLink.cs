using System.Security.Claims;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.Groups;
using NOOSE_Website.Data.Entities.Parties;

namespace NOOSE_Website.Services;

/// <summary>The organisation a person's file entry or observation is filed under.</summary>
internal static class OrgLink
{
    /// <summary>The trimmed link, its organisation visible to the actor; the stored one stays unchecked.</summary>
    /// <remarks>Without the exception a hidden organisation would block every other edit of the entry.</remarks>
    public static async Task<(string? Type, string? Id)> RequireVisibleAsync(AppDbContext db, string? orgType,
        string? orgId, (string? Type, string? Id) stored, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        // no orphan type without id
        if (orgId.TrimToNull() is not { } id)
        {
            return (null, null);
        }
        var type = orgType.TrimToNull();
        if ((type, id) == stored)
        {
            return stored;
        }
        // hidden equals missing
        if (type is not (nameof(Faction) or nameof(PersonGroup) or nameof(Party))
            || !await Visibility.IsRecordVisibleAsync(db, type, id, ViewerScope.From(actor), cancellationToken))
        {
            throw new InvalidOperationException("Die gewählte Organisation wurde nicht gefunden.");
        }
        return (type, id);
    }
}
