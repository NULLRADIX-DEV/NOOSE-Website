using System.Linq.Expressions;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities;
using NOOSE_Website.Data.Entities.Cases;
using NOOSE_Website.Data.Entities.Gamification;
using NOOSE_Website.Models.Abstractions;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Gamification;

namespace NOOSE_Website.Services;

/// <summary>Read-only performance stats, points and milestone badges; weights live in <see cref="ScoringRules"/>.</summary>
public interface IGamificationService
{
    Task<AgentStats> GetStatsAsync(string agentId, CancellationToken cancellationToken = default);
    /// <summary>Leaderboard for <paramref name="period"/>; topN caps each slice on its own.</summary>
    Task<LeaderboardView> GetLeaderboardAsync(GamificationPeriod period, int topN = 25, CancellationToken cancellationToken = default);
    /// <summary>Leaderboard over the last <paramref name="windowDays"/> days (0 or less = all time); topN caps each slice on its own.</summary>
    Task<LeaderboardView> GetLeaderboardAsync(int windowDays, int topN = 25, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<BadgeView>> GetBadgesAsync(string agentId, CancellationToken cancellationToken = default);
    /// <summary>Points per agent over the last <paramref name="windowDays"/> days, scored as the leaderboard scores
    /// them; every account that earned any, departed ones included.</summary>
    Task<IReadOnlyDictionary<string, int>> GetPointsAsync(int windowDays, CancellationToken cancellationToken = default);
    /// <summary>Award any newly-earned badges across all agents; returns how many were granted. Idempotent.</summary>
    Task<int> SweepAsync(CancellationToken cancellationToken = default);
}

/// <inheritdoc cref="IGamificationService" />
public sealed class GamificationService(IDbContextFactory<AppDbContext> dbFactory) : IGamificationService
{
    // rank only
    private const Rank LeadershipFloor = RankRules.LeadershipFloor;

    private const string EmbeddedImage = "data:image";

    // one predicate, negated for the other slice: Rank is nullable and a >=/< pair is false on BOTH sides for null
    private static bool OutOfCompetition(Rank? rank) => rank >= LeadershipFloor;

    public async Task<AgentStats> GetStatsAsync(string agentId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(agentId))
        {
            return AgentStats.Empty;
        }
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var acc = await ComputeForAgentAsync(db, agentId, cancellationToken);
        var badges = await db.AgentBadges.CountAsync(b => b.AgentId == agentId, cancellationToken);
        return acc.ToStats(badges);
    }

    public Task<LeaderboardView> GetLeaderboardAsync(
        GamificationPeriod period, int topN = 25, CancellationToken cancellationToken = default)
        => BuildLeaderboardAsync(Cutoff(period), topN, cancellationToken);

    public Task<LeaderboardView> GetLeaderboardAsync(
        int windowDays, int topN = 25, CancellationToken cancellationToken = default)
        => BuildLeaderboardAsync(windowDays > 0 ? DateTime.UtcNow.AddDays(-windowDays) : null, topN, cancellationToken);

    public async Task<IReadOnlyDictionary<string, int>> GetPointsAsync(
        int windowDays, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var all = await ComputeAllAsync(db, DateTime.UtcNow.AddDays(-windowDays), cancellationToken);
        return all.ToDictionary(e => e.Key, e => e.Value.Points, StringComparer.Ordinal);
    }

    private async Task<LeaderboardView> BuildLeaderboardAsync(
        DateTime? since, int topN, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var all = await ComputeAllAsync(db, since, cancellationToken);

        // ranking is over internal, active agents only; team leads are RP-invisible and never listed
        var agents = await db.Users.OnlySelectable()
            .Select(u => new { u.Id, u.Codename, u.Rank })
            .ToListAsync(cancellationToken);

        // score and order once, then split; topN caps each slice so leadership never displaces a placed agent
        var scored = agents
            .Select(a => new { a.Id, a.Codename, a.Rank, Acc = all.GetValueOrDefault(a.Id) ?? new StatAcc() })
            .Select(x => new { x.Id, x.Codename, x.Rank, x.Acc, x.Acc.Points })
            .Where(x => x.Points > 0)
            .OrderByDescending(x => x.Points).ThenBy(x => x.Codename, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new LeaderboardView(
            scored.Where(x => !OutOfCompetition(x.Rank)).Take(topN)
                .Select((x, i) => Row(x.Id, x.Codename, x.Acc, x.Points, i + 1)).ToList(),
            scored.Where(x => OutOfCompetition(x.Rank)).Take(topN)
                .Select(x => Row(x.Id, x.Codename, x.Acc, x.Points, 0)).ToList());
    }

    private static LeaderboardEntry Row(string id, string codename, StatAcc acc, int points, int position)
        => new(position, id, string.IsNullOrWhiteSpace(codename) ? "(unbenannt)" : codename, points, acc.TextPoints,
            acc[ScoreColumn.Records], acc[ScoreColumn.Reports], acc[ScoreColumn.Operations], acc[ScoreColumn.Docs],
            acc[ScoreColumn.Links], acc[ScoreColumn.Classifications], acc[ScoreColumn.Observations],
            acc[ScoreColumn.SolvedCases]);

    public async Task<IReadOnlyList<BadgeView>> GetBadgesAsync(string agentId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(agentId))
        {
            return Array.Empty<BadgeView>();
        }
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var awarded = await db.AgentBadges.Where(b => b.AgentId == agentId)
            .Select(b => new { b.BadgeKey, b.AwardedAt })
            .ToListAsync(cancellationToken);
        return awarded
            .Select(a => (Def: BadgeCatalog.Find(a.BadgeKey), a.AwardedAt))
            .Where(x => x.Def is not null)
            .OrderByDescending(x => x.AwardedAt)
            .Select(x => new BadgeView(x.Def!.Key, x.Def.Label, x.Def.Icon, x.Def.Description, x.AwardedAt))
            .ToList();
    }

    public async Task<int> SweepAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var all = await ComputeAllAsync(db, null, cancellationToken);
        var existing = (await db.AgentBadges.Select(b => new { b.AgentId, b.BadgeKey }).ToListAsync(cancellationToken))
            .Select(x => (x.AgentId, x.BadgeKey)).ToHashSet();

        var now = DateTime.UtcNow;
        var added = 0;
        foreach (var (agentId, acc) in all)
        {
            var stats = acc.ToStats(0);
            foreach (var def in BadgeCatalog.All)
            {
                // unique (AgentId, BadgeKey) index is the hard guard; the set avoids redundant inserts on overlapping sweeps
                if (def.Earned(stats) && existing.Add((agentId, def.Key)))
                {
                    db.AgentBadges.Add(new AgentBadge { AgentId = agentId, BadgeKey = def.Key, AwardedAt = now });
                    added++;
                }
            }
        }
        if (added > 0)
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        return added;
    }

    private static DateTime? Cutoff(GamificationPeriod period) => period switch
    {
        GamificationPeriod.Week => DateTime.UtcNow.AddDays(-7),
        GamificationPeriod.Month => DateTime.UtcNow.AddDays(-30),
        _ => null,
    };

    private static Task<Dictionary<string, StatAcc>> ComputeAllAsync(AppDbContext db, DateTime? since, CancellationToken ct)
        => ComputeAsync(db, since, null, ct);

    private static async Task<StatAcc> ComputeForAgentAsync(AppDbContext db, string agentId, CancellationToken ct)
        => (await ComputeAsync(db, null, agentId, ct)).GetValueOrDefault(agentId) ?? new StatAcc();

    /// <summary>Scores every contribution row, for one agent or for all.</summary>
    private static async Task<Dictionary<string, StatAcc>> ComputeAsync(
        AppDbContext db, DateTime? since, string? agentId, CancellationToken ct)
    {
        var acc = new Dictionary<string, StatAcc>(StringComparer.OrdinalIgnoreCase);
        void Credit(string id, ScoreKind kind, int chars)
        {
            var (points, text) = ScoringRules.Score(kind, chars);
            if (points == 0)
            {
                return;
            }
            if (!acc.TryGetValue(id, out var s))
            {
                s = new StatAcc();
                acc[id] = s;
            }
            s.Add(kind, points, text);
        }

        async Task Created<T>(IQueryable<T> set, ScoreKind kind, Expression<Func<T, int>> chars) where T : class, IAuditable
        {
            var q = set.Where(x => x.CreatedById != null && (since == null || x.CreatedAt >= since));
            if (agentId is not null)
            {
                q = q.Where(x => x.CreatedById == agentId);
            }
            foreach (var r in await q.Select(CreatorRow(chars)).ToListAsync(ct))
            {
                Credit(r.AgentId, kind, r.Chars);
            }
        }

        await Created(db.People, ScoreKind.Person, p => (p.Description ?? "").Length);
        await Created(db.Factions, ScoreKind.Organisation, f => (f.Description ?? "").Length);
        await Created(db.PersonGroups, ScoreKind.Organisation, g => (g.Description ?? "").Length);
        await Created(db.Parties, ScoreKind.Organisation, p => (p.Description ?? "").Length);
        await Created(db.DrugRoutes, ScoreKind.DrugRoute, r => (r.Description ?? "").Length);
        await Created(db.Cases, ScoreKind.Case,
            c => (c.Description ?? "").Length + (c.Summary ?? "").Length + (c.ClosingNote ?? "").Length);
        await Created(db.Operations, ScoreKind.Operation,
            o => (o.Expiry ?? "").Length + (o.Remarks ?? "").Length + (o.Result ?? "").Length + (o.Evidence ?? "").Length
                + (o.Legitimation ?? "").Length);
        // images aren't text
        await Created(db.Investigations, ScoreKind.Investigation,
            i => (i.NarrativeHtml ?? "").Contains(EmbeddedImage) ? 0 : (i.NarrativeHtml ?? "").Length + (i.Indictment ?? "").Length);
        await Created(db.OperationLogEntries, ScoreKind.LogEntry, e => e.Text.Length);
        await Created(db.AgentActivities, ScoreKind.Activity,
            a => a.ContentHtml.Contains(EmbeddedImage) ? 0 : a.ContentHtml.Length);
        // imports aren't writing
        await Created(db.Documents, ScoreKind.Document,
            d => d.ImportedHtml != null || d.ContentHtml.Contains(EmbeddedImage) ? 0 : d.ContentHtml.Length);
        await Created(db.InformantMeetings, ScoreKind.InformantMeeting, m => (m.Content ?? "").Length);
        await Created(db.Warrants, ScoreKind.Warrant, w => w.Justification.Length);
        await Created(db.PersonDocs, ScoreKind.PersonDoc,
            d => (d.Reason ?? "").Length + (d.ReceivedInformation ?? "").Length);
        // skip colleague links
        await Created(db.Links.Where(l => !l.Automatic), ScoreKind.Link, _ => 0);
        await Created(db.FactionMembers, ScoreKind.Membership, _ => 0);
        await Created(db.PersonGroupMembers, ScoreKind.Membership, _ => 0);
        await Created(db.PartyMembers, ScoreKind.Membership, _ => 0);

        var classifications = db.ClassificationHistory
            .Where(h => h.AgentId != null && (since == null || h.Timestamp >= since));
        if (agentId is not null)
        {
            classifications = classifications.Where(h => h.AgentId == agentId);
        }
        foreach (var id in await classifications.Select(h => h.AgentId!).ToListAsync(ct))
        {
            Credit(id, ScoreKind.Classification, 0);
        }

        // observer gets credit
        var observations = db.Observations
            .Where(o => o.ObservingAgentId != null && o.ObservingAgentId != "" && (since == null || o.CreatedAt >= since));
        if (agentId is not null)
        {
            observations = observations.Where(o => o.ObservingAgentId == agentId);
        }
        foreach (var r in await observations
            .Select(o => new { Id = o.ObservingAgentId!, Chars = (o.Sighting ?? "").Length + (o.Result ?? "").Length })
            .ToListAsync(ct))
        {
            Credit(r.Id, ScoreKind.Observation, r.Chars);
        }

        // started operations only
        var duties = db.OperationAgents.Where(a => db.Operations.Any(o => o.Id == a.OperationId
            && o.Status != OperationStatus.Planned && (since == null || (o.Start ?? o.CreatedAt) >= since)));
        if (agentId is not null)
        {
            duties = duties.Where(a => a.AgentId == agentId);
        }
        foreach (var d in await duties.Select(a => new { a.AgentId, a.IsInvestigationLead }).ToListAsync(ct))
        {
            Credit(d.AgentId, d.IsInvestigationLead ? ScoreKind.OperationLead : ScoreKind.OperationDuty, 0);
        }

        // solved cases: DISTINCT cases an agent ever transitioned to Completed (a case re-completed after reopening
        // counts once), and only cases that still exist — soft-deleted cases drop out just like the Records count
        var transitions = db.AuditLogs
            .Where(x => x.AgentId != null && x.EntityType == nameof(Case) && x.Action == AuditAction.Modified
                && x.ChangesJson != null && x.ChangesJson.Contains("Status") && (since == null || x.Timestamp >= since));
        if (agentId is not null)
        {
            transitions = transitions.Where(x => x.AgentId == agentId);
        }
        var solved = new HashSet<(string Agent, string Case)>();
        foreach (var a in await transitions.Select(x => new { x.AgentId, x.EntityId, x.ChangesJson }).ToListAsync(ct))
        {
            if (IsCompletedTransition(a.ChangesJson))
            {
                solved.Add((a.AgentId!, a.EntityId));
            }
        }
        foreach (var (agent, _) in await LiveSolvedAsync(db, solved, ct))
        {
            Credit(agent, ScoreKind.SolvedCase, 0);
        }

        return acc;
    }

    private static Expression<Func<T, ScoreRow>> CreatorRow<T>(Expression<Func<T, int>> chars) where T : class, IAuditable
    {
        var item = chars.Parameters[0];
        var body = Expression.MemberInit(Expression.New(typeof(ScoreRow)),
            Expression.Bind(typeof(ScoreRow).GetProperty(nameof(ScoreRow.AgentId))!,
                Expression.Property(item, nameof(IAuditable.CreatedById))),
            Expression.Bind(typeof(ScoreRow).GetProperty(nameof(ScoreRow.Chars))!, chars.Body));
        return Expression.Lambda<Func<T, ScoreRow>>(body, item);
    }

    private sealed class ScoreRow
    {
        public string AgentId { get; set; } = string.Empty;
        public int Chars { get; set; }
    }

    // keep only (agent, case) pairs whose case still exists (the global soft-delete filter drops deleted ones)
    private static async Task<List<(string Agent, string Case)>> LiveSolvedAsync(
        AppDbContext db, HashSet<(string Agent, string Case)> solved, CancellationToken ct)
    {
        if (solved.Count == 0)
        {
            return new List<(string, string)>();
        }
        var caseIds = solved.Select(s => s.Case).Distinct().ToList();
        var live = (await db.Cases.Where(c => caseIds.Contains(c.Id)).Select(c => c.Id).ToListAsync(ct))
            .ToHashSet(StringComparer.Ordinal);
        return solved.Where(s => live.Contains(s.Case)).ToList();
    }

    // ChangesJson is {"Status":[old,new]}; new is the enum value (number or name)
    private static bool IsCompletedTransition(string? changesJson)
    {
        if (string.IsNullOrEmpty(changesJson))
        {
            return false;
        }
        try
        {
            using var doc = JsonDocument.Parse(changesJson);
            if (!doc.RootElement.TryGetProperty("Status", out var el)
                || el.ValueKind != JsonValueKind.Array || el.GetArrayLength() < 2)
            {
                return false;
            }
            var next = el[1];
            return next.ValueKind switch
            {
                JsonValueKind.Number => next.TryGetInt32(out var v) && v == (int)CaseStatus.Completed,
                JsonValueKind.String => string.Equals(next.GetString(), nameof(CaseStatus.Completed), StringComparison.OrdinalIgnoreCase),
                _ => false,
            };
        }
        catch (JsonException)
        {
            return false; /* malformed change payload */
        }
    }

    private sealed class StatAcc
    {
        private readonly int[] _counts = new int[Enum.GetValues<ScoreColumn>().Length];
        public int Points;
        public int TextPoints;

        public int this[ScoreColumn column] => _counts[(int)column];

        public void Add(ScoreKind kind, int points, int text)
        {
            _counts[(int)ScoringRules.Weights[kind].Column]++;
            Points += points + text;
            TextPoints += text;
        }

        public AgentStats ToStats(int badges) => new(
            this[ScoreColumn.Records], this[ScoreColumn.Reports], this[ScoreColumn.Operations], this[ScoreColumn.Docs],
            this[ScoreColumn.Links], this[ScoreColumn.Classifications], this[ScoreColumn.Observations],
            this[ScoreColumn.SolvedCases], Points, TextPoints, badges);
    }
}
