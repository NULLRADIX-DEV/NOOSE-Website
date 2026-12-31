using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;

namespace NOOSE_Website.Services;

/// <summary>Whoever applies never works on the own application, whatever their rights.</summary>
/// <remarks>An agent in service may apply too; without this a member of the Administration Division would read the
/// internal notes about themself and decide.</remarks>
public static class OwnApplication
{
    public static bool Is(string applicantUserId, ClaimsPrincipal actor)
        => actor.GetAgentId() is { } me && string.Equals(applicantUserId, me, StringComparison.Ordinal);

    public static void Refuse(string applicantUserId, ClaimsPrincipal actor)
    {
        if (Is(applicantUserId, actor))
        {
            throw new UnauthorizedAccessException("Deine eigene Bewerbung bearbeitet jemand anderes.");
        }
    }

    public static async Task<bool> IsAsync(AppDbContext db, string applicationId, ClaimsPrincipal actor, CancellationToken cancellationToken)
    {
        var me = actor.GetAgentId();
        return me is not null && await db.Bewerbungen.AnyAsync(b => b.Id == applicationId && b.ApplicantUserId == me, cancellationToken);
    }

    public static async Task RefuseAsync(AppDbContext db, string applicationId, ClaimsPrincipal actor, CancellationToken cancellationToken)
    {
        if (await IsAsync(db, applicationId, actor, cancellationToken))
        {
            Refuse(actor.GetAgentId()!, actor);
        }
    }
}
