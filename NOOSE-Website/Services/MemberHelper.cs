using System.Security.Claims;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Models.People;

namespace NOOSE_Website.Services;

/// <summary>Shared helpers for faction and person-group member maintenance.</summary>
internal static class MemberHelper
{
    /// <summary>Returns the existing person id, visible to the actor, or creates a fresh person record from a new name.</summary>
    public static async Task<string> PersonIdDetermineAsync(AppDbContext db, IPersonService personService,
        string? personId, string? newName, ClaimsPrincipal actor, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(personId) && !string.IsNullOrWhiteSpace(newName))
        {
            var person = await personService.CreateAsync(new PersonInput { Name = newName.Trim() }, actor, cancellationToken);
            return person.Id;
        }
        // hidden equals missing
        if (string.IsNullOrWhiteSpace(personId) || !await RecordVisibility.IsVisibleAsync(db, nameof(Person), personId,
                ClearanceScope.From(actor), cancellationToken))
        {
            throw new InvalidOperationException("Die gewählte Person wurde nicht gefunden.");
        }
        return personId;
    }
}
