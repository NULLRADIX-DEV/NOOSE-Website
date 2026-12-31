using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Recruiting;
using NOOSE_Website.Infrastructure.Chat;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Recruiting;

namespace NOOSE_Website.Services;

/// <inheritdoc cref="IApplicationRatingService" />
public class ApplicationRatingService(
    IDbContextFactory<AppDbContext> dbFactory,
    IRatingCategoryService categories,
    BewerbungBroadcaster broadcaster) : IApplicationRatingService
{
    public async Task<ApplicationRatingView> GetAsync(string bewerbungId, ClaimsPrincipal actor,
        CancellationToken cancellationToken = default)
    {
        Permission.RequireStaffing(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await OwnApplication.RefuseAsync(db, bewerbungId, actor, cancellationToken);
        var status = await db.Bewerbungen.AsNoTracking()
            .Where(b => b.Id == bewerbungId)
            .Select(b => (BewerbungStatus?)b.Status)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException("Bewerbung nicht gefunden.");
        var sheets = (await db.Bewertungsboegen.AsNoTracking()
                .Where(s => s.BewerbungId == bewerbungId)
                .OrderBy(s => s.CreatedAt)
                .ToListAsync(cancellationToken))
            .Select(ToView)
            .ToList();
        var list = await categories.GetAsync(cancellationToken);

        var me = actor.GetAgentId();
        var mine = sheets.FirstOrDefault(s => s.RaterId == me);
        var closed = BewerbungStatusDisplay.IsTerminal(status);
        // decided: no copying
        var revealed = mine is not null || actor.IsOnlyReader() || closed;
        var mayRate = actor.MayStaffingWrite() && !closed;
        return new ApplicationRatingView(list, sheets.Count, revealed, mayRate, mine,
            revealed ? RatingRules.Summarize(sheets.Select(s => s.Scores).ToList(), list) : null,
            revealed ? sheets : null);
    }

    public async Task SaveAsync(string bewerbungId, IReadOnlyDictionary<string, int> scores, ClaimsPrincipal actor,
        CancellationToken cancellationToken = default)
    {
        Permission.RequireStaffingWrite(actor);
        var me = actor.GetAgentId() ?? throw new InvalidOperationException("Kein Benutzerkontext.");
        var valid = RatingRules.RequireValid(scores, await categories.GetAsync(cancellationToken));

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await OwnApplication.RefuseAsync(db, bewerbungId, actor, cancellationToken);
        var status = await db.Bewerbungen
            .Where(b => b.Id == bewerbungId)
            .Select(b => (BewerbungStatus?)b.Status)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException("Bewerbung nicht gefunden.");
        if (BewerbungStatusDisplay.IsTerminal(status))
        {
            throw new InvalidOperationException("Diese Bewerbung ist abgeschlossen, Bewertungen sind gesperrt.");
        }

        var sheet = await db.Bewertungsboegen.FirstOrDefaultAsync(s => s.BewerbungId == bewerbungId && s.RaterId == me,
            cancellationToken);
        if (sheet is null)
        {
            sheet = new Bewertungsbogen { BewerbungId = bewerbungId, RaterId = me };
            db.Bewertungsboegen.Add(sheet);
        }
        sheet.RaterName = actor.GetCodename() ?? me;
        sheet.ScoresJson = JsonSerializer.Serialize(valid);
        await db.SaveChangesAsync(cancellationToken);
        broadcaster.Report(bewerbungId);
    }

    public async Task<IReadOnlyDictionary<string, ApplicationScoreCell>> ScoresAsync(ClaimsPrincipal actor,
        CancellationToken cancellationToken = default)
    {
        Permission.RequireStaffing(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var me = actor.GetAgentId();
        var rows = await db.Bewertungsboegen.AsNoTracking()
            .Where(s => s.Bewerbung!.ApplicantUserId != me)
            .Select(s => new { s.BewerbungId, s.RaterId, s.ScoresJson, Status = s.Bewerbung!.Status })
            .ToListAsync(cancellationToken);
        var list = await categories.GetAsync(cancellationToken);
        var reader = actor.IsOnlyReader();

        return rows.GroupBy(r => r.BewerbungId).ToDictionary(g => g.Key, g =>
        {
            var revealed = reader || g.Any(r => r.RaterId == me) || BewerbungStatusDisplay.IsTerminal(g.First().Status);
            var total = revealed ? RatingRules.Summarize(g.Select(r => Parse(r.ScoresJson)).ToList(), list).Total : null;
            return new ApplicationScoreCell(g.Count(), total);
        });
    }

    private static RatingSheetView ToView(Bewertungsbogen s)
        => new(s.RaterId, s.RaterName, Parse(s.ScoresJson), s.ModifiedAt ?? s.CreatedAt);

    private static IReadOnlyDictionary<string, int> Parse(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, int>>(json) ?? new Dictionary<string, int>();
        }
        catch (JsonException)
        {
            return new Dictionary<string, int>();
        }
    }
}
