using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Cases;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Recruiting;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Services;

/// <summary>Closes the case of an application with its decision and opens it again when the decision is taken back.</summary>
/// <remarks>The outcome never stands in the case: more people read cases than applications.</remarks>
public static class ApplicationCaseClosing
{
    public const string ReasonField = "Grund";
    public const string Closed = "Vorgang geschlossen, weil über die zugehörige Bewerbung entschieden ist.";
    public const string Reopened = "Vorgang wieder geöffnet, weil die Entscheidung über die zugehörige Bewerbung zurückgenommen wurde.";

    /// <summary>Stages the closing on the caller's save; a case that is no longer open stays as it is.</summary>
    public static async Task CloseAsync(AppDbContext db, Bewerbung application, ClaimsPrincipal actor,
        CancellationToken cancellationToken)
    {
        if (application.LinkedCaseId is not { } caseId
            || await db.Cases.FirstOrDefaultAsync(c => c.Id == caseId && !c.IsArchived, cancellationToken) is not { } @case
            || !CaseStatusDisplay.IsOpen(@case.Status))
        {
            return;
        }
        var now = DateTime.UtcNow;
        application.CaseClosedAt = now;
        application.CaseStatusBefore = @case.Status;
        @case.Status = CaseStatus.Completed;
        @case.CompletedAt = now;
        db.AuditLogs.Add(CriticalChange.Row(nameof(Case), caseId, ReasonField, Closed, actor));
    }

    /// <summary>Stages the reopening on the caller's save, unless someone changed the case by hand since.</summary>
    public static async Task ReopenAsync(AppDbContext db, Bewerbung application, ClaimsPrincipal actor,
        CancellationToken cancellationToken)
    {
        if (application.CaseClosedAt is not { } closedAt)
        {
            return;
        }
        var before = application.CaseStatusBefore ?? CaseStatus.Open;
        application.CaseClosedAt = null;
        application.CaseStatusBefore = null;
        // a hand sets another time
        if (application.LinkedCaseId is not { } caseId
            || await db.Cases.FirstOrDefaultAsync(c => c.Id == caseId && !c.IsArchived, cancellationToken) is not { } @case
            || @case.Status != CaseStatus.Completed || @case.CompletedAt != closedAt)
        {
            return;
        }
        @case.Status = before;
        @case.CompletedAt = null;
        db.AuditLogs.Add(CriticalChange.Row(nameof(Case), caseId, ReasonField, Reopened, actor));
    }

    /// <summary>Closes once the open cases of applications decided earlier; returns how many.</summary>
    /// <remarks>Past the interceptors on purpose: no follower is told and no change stamp moves. The setting row
    /// keeps it from ever running again, so a case reopened by hand stays open.</remarks>
    public static async Task<int> CloseDecidedOnceAsync(AppDbContext db, CancellationToken cancellationToken = default)
    {
        if (await db.SystemSettings.AsNoTracking()
                .AnyAsync(s => s.Key == SystemSettingKeys.DecidedApplicationCasesClosed, cancellationToken))
        {
            return 0;
        }

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var rows = await DecidedWithOpenCase(db).ToListAsync(cancellationToken);
        var now = DateTime.UtcNow;
        foreach (var row in rows)
        {
            await db.Cases.Where(c => c.Id == row.CaseId)
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.Status, CaseStatus.Completed)
                    .SetProperty(c => c.CompletedAt, (DateTime?)now), cancellationToken);
            await db.Bewerbungen.Where(b => b.Id == row.ApplicationId)
                .ExecuteUpdateAsync(s => s.SetProperty(b => b.CaseClosedAt, (DateTime?)now)
                    .SetProperty(b => b.CaseStatusBefore, (CaseStatus?)row.Status), cancellationToken);
            db.AuditLogs.AddRange(
                ManualAudit.SystemRow(nameof(Case), row.CaseId, AuditAction.Modified,
                    ManualAudit.Change(nameof(Case.Status), row.Status, CaseStatus.Completed)),
                ManualAudit.SystemRow(nameof(Case), row.CaseId, AuditAction.Justified,
                    ManualAudit.Change(ReasonField, null, Closed)));
        }
        db.SystemSettings.Add(new SystemSetting
        {
            Key = SystemSettingKeys.DecidedApplicationCasesClosed,
            Value = now.ToString("O"),
        });
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return rows.Count;
    }

    /// <summary>An application that is decided while its case still runs.</summary>
    public sealed record DecidedCase(string ApplicationId, string CaseId, CaseStatus Status);

    /// <summary>Decided applications with an open case that no running application shares.</summary>
    public static IQueryable<DecidedCase> DecidedWithOpenCase(AppDbContext db)
        => from b in db.Bewerbungen
           join c in db.Cases on b.LinkedCaseId equals c.Id
           where (b.Status == BewerbungStatus.Angenommen || b.Status == BewerbungStatus.Abgelehnt || b.Status == BewerbungStatus.Geschlossen)
               && !c.IsArchived
               && (c.Status == CaseStatus.Open || c.Status == CaseStatus.InProcessing || c.Status == CaseStatus.Dormant)
               && !db.Bewerbungen.Any(o => o.LinkedCaseId == c.Id && o.Status != BewerbungStatus.Angenommen
                   && o.Status != BewerbungStatus.Abgelehnt && o.Status != BewerbungStatus.Geschlossen)
           orderby b.Id
           select new DecidedCase(b.Id, c.Id, c.Status);
}
