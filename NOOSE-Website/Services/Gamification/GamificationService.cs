using System.Linq.Expressions;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities;
using NOOSE_Website.Data.Entities.Activities;
using NOOSE_Website.Data.Entities.Cases;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.DrugRoutes;
using NOOSE_Website.Data.Entities.Factions;
using NOOSE_Website.Data.Entities.Gamification;
using NOOSE_Website.Data.Entities.Groups;
using NOOSE_Website.Data.Entities.Informants;
using NOOSE_Website.Data.Entities.Investigations;
using NOOSE_Website.Data.Entities.Operations;
using NOOSE_Website.Data.Entities.Parties;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Data.Entities.Warrants;
using NOOSE_Website.Infrastructure.Audit;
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
public sealed class GamificationService(IDbContextFactory<AppDbContext> dbFactory, IMemoryCache cache) : IGamificationService
{
    // rank only
    private const Rank LeadershipFloor = RankRules.LeadershipFloor;

    private const string EmbeddedImage = "data:image";

    // audit is immutable
    private const string EditCacheKey = "gamification:edit:";
    private const int EditBatch = 20;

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
            acc[ScoreColumn.SolvedCases], acc[ScoreColumn.Photos]);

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
        // records outlive accounts
        var accounts = (await db.Users.Select(u => u.Id).ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var now = DateTime.UtcNow;
        var added = 0;
        foreach (var (agentId, acc) in all.Where(e => accounts.Contains(e.Key)))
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

    private Task<Dictionary<string, StatAcc>> ComputeAllAsync(AppDbContext db, DateTime? since, CancellationToken ct)
        => ComputeAsync(db, since, null, ct);

    private async Task<StatAcc> ComputeForAgentAsync(AppDbContext db, string agentId, CancellationToken ct)
        => (await ComputeAsync(db, null, agentId, ct)).GetValueOrDefault(agentId) ?? new StatAcc();

    /// <summary>Scores every contribution row, for one agent or for all.</summary>
    private async Task<Dictionary<string, StatAcc>> ComputeAsync(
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

        void CreditText(string id, int text)
        {
            if (!acc.TryGetValue(id, out var s))
            {
                s = new StatAcc();
                acc[id] = s;
            }
            s.AddText(text);
        }

        bool InWindow(DateTime at) => since == null || at >= since;
        bool Counts(string id) => agentId is null || string.Equals(id, agentId, StringComparison.OrdinalIgnoreCase);

        // credit the writer
        async Task Written<T>(IQueryable<T> set, ScoreKind kind, Expression<Func<T, int>> chars, string[] fields,
            Expression<Func<T, bool>>? editable = null, TextParts? parts = null) where T : class, IAuditable
        {
            var type = typeof(T).Name;
            var edits = db.AuditLogs.Where(a => a.EntityType == type && a.Action == AuditAction.Modified
                && a.AgentId != null && a.ChangesJson != null).Where(TouchesAny(fields));
            if (editable is not null)
            {
                var editableIds = set.Where(editable).Select(RecordId<T>());
                edits = edits.Where(a => editableIds.Contains(a.EntityId));
            }
            var ownEdits = edits.Where(a => since == null || a.Timestamp >= since);
            if (agentId is not null)
            {
                ownEdits = ownEdits.Where(a => a.AgentId == agentId);
            }
            var edited = ownEdits.Select(a => a.EntityId).Distinct();

            var created = set.Where(x => x.CreatedById != null && (since == null || x.CreatedAt >= since));
            if (agentId is not null)
            {
                created = created.Where(x => x.CreatedById == agentId);
            }
            var createdIds = created.Select(RecordId<T>());
            if (parts is not null)
            {
                edited = edited.Concat(parts.Scope);
            }
            var scope = set.Where(x => x.CreatedById != null).Where(InSet<T>(createdIds, edited));

            var rows = await scope.Select(RecordRowOf(chars)).ToListAsync(ct);
            if (rows.Count == 0)
            {
                return;
            }
            var scopeIds = scope.Select(RecordId<T>());
            var own = await edits.Where(a => scopeIds.Contains(a.EntityId))
                .Select(a => new EditRow { Id = a.Id, RecordId = a.EntityId, AgentId = a.AgentId!, Timestamp = a.Timestamp })
                .ToListAsync(ct);
            var growth = await EditGrowthAsync(db, own.Select(e => e.Id), fields, ct);
            var all = own.Select(e => new TextEvent(e.RecordId, e.AgentId, e.Timestamp, e.Id, growth.GetValueOrDefault(e.Id)))
                .ToList();
            if (parts is not null)
            {
                all.AddRange(await parts.Load(rows.Select(r => r.Id).ToList()));
            }
            var history = all.GroupBy(e => e.RecordId, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.OrderBy(e => e.At).ThenBy(e => e.Order).ToList(), StringComparer.OrdinalIgnoreCase);

            foreach (var r in rows)
            {
                var events = history.GetValueOrDefault(r.Id) ?? [];
                var after = new int[events.Count];
                var length = r.Chars;
                for (var i = events.Count - 1; i >= 0; i--)
                {
                    after[i] = Math.Max(length, 0);
                    length -= events[i].Growth;
                }
                var initial = Math.Max(length, 0);
                if (InWindow(r.CreatedAt) && Counts(r.AgentId))
                {
                    Credit(r.AgentId, kind, initial);
                }

                // high-water mark
                var high = initial;
                for (var i = 0; i < events.Count; i++)
                {
                    if (after[i] <= high)
                    {
                        continue;
                    }
                    var gain = ScoringRules.Text(kind, after[i]) - ScoringRules.Text(kind, high);
                    high = after[i];
                    if (gain > 0 && InWindow(events[i].At) && Counts(events[i].AgentId))
                    {
                        CreditText(events[i].AgentId, gain);
                    }
                }
            }
        }

        await Written(db.People, ScoreKind.Person, p => (p.Description ?? "").Length, [nameof(Person.Description)]);
        await Written(db.Factions, ScoreKind.Organisation, f => (f.Description ?? "").Length, [nameof(Faction.Description)]);
        await Written(db.PersonGroups, ScoreKind.Organisation, g => (g.Description ?? "").Length,
            [nameof(PersonGroup.Description)]);
        await Written(db.Parties, ScoreKind.Organisation, p => (p.Description ?? "").Length, [nameof(Party.Description)]);
        await Written(db.DrugRoutes, ScoreKind.DrugRoute, r => (r.Description ?? "").Length, [nameof(DrugRoute.Description)]);
        await Written(db.Cases, ScoreKind.Case,
            c => (c.Description ?? "").Length + (c.Summary ?? "").Length + (c.ClosingNote ?? "").Length,
            [nameof(Case.Description), nameof(Case.Summary), nameof(Case.ClosingNote)]);
        await Written(db.Operations, ScoreKind.Operation,
            o => (o.Expiry ?? "").Length + (o.Remarks ?? "").Length + (o.Result ?? "").Length + (o.Evidence ?? "").Length
                + (o.Legitimation ?? "").Length,
            [nameof(Operation.Expiry), nameof(Operation.Remarks), nameof(Operation.Result), nameof(Operation.Evidence),
                nameof(Operation.Legitimation)]);
        // images aren't text
        await Written(db.Investigations, ScoreKind.Investigation,
            i => (i.NarrativeHtml ?? "").Contains(EmbeddedImage) ? 0 : (i.NarrativeHtml ?? "").Length + (i.Indictment ?? "").Length,
            [nameof(Investigation.NarrativeHtml), nameof(Investigation.Indictment)]);
        await Written(db.OperationLogEntries, ScoreKind.LogEntry, e => e.Text.Length, [nameof(OperationLogEntry.Text)]);
        await Written(db.AgentActivities, ScoreKind.Activity,
            a => a.ContentHtml.Contains(EmbeddedImage) ? 0 : a.ContentHtml.Length, [nameof(AgentActivity.ContentHtml)]);
        // imports aren't writing
        await Written(db.Documents, ScoreKind.Document,
            d => d.ImportedHtml != null || d.ContentHtml.Contains(EmbeddedImage) ? 0 : d.ContentHtml.Length,
            [nameof(Document.ContentHtml)], d => d.ImportedHtml == null);
        await Written(db.InformantMeetings, ScoreKind.InformantMeeting, m => (m.Content ?? "").Length,
            [nameof(InformantMeeting.Content)]);
        await Written(db.Warrants, ScoreKind.Warrant, w => w.Justification.Length, [nameof(Warrant.Justification)]);
        await Written(db.PersonDocs, ScoreKind.PersonDoc,
            d => (d.Reason ?? "").Length + (d.ReceivedInformation ?? "").Length,
            [nameof(PersonDoc.Reason), nameof(PersonDoc.ReceivedInformation)]);
        // live investigations only
        var investigations = db.Investigations.Select(i => i.Id);
        string[] entryFields = [nameof(InvestigationInterrogationEntry.Question), nameof(InvestigationInterrogationEntry.Answer)];
        var entryType = nameof(InvestigationInterrogationEntry);
        var entryEdits = db.AuditLogs.Where(a => a.EntityType == entryType && a.Action == AuditAction.Modified
            && a.AgentId != null && a.ChangesJson != null).Where(TouchesAny(entryFields));
        var ownEntries = db.InvestigationInterrogationEntries
            .Where(e => e.CreatedById != null && (since == null || e.CreatedAt >= since));
        var ownEntryEdits = entryEdits.Where(a => since == null || a.Timestamp >= since);
        if (agentId is not null)
        {
            ownEntries = ownEntries.Where(e => e.CreatedById == agentId);
            ownEntryEdits = ownEntryEdits.Where(a => a.AgentId == agentId);
        }
        var editedEntryIds = ownEntryEdits.Select(a => a.EntityId);
        var entryScope = ownEntries.Select(e => e.InterrogationId)
            .Concat(db.InvestigationInterrogationEntries.Where(e => editedEntryIds.Contains(e.Id)).Select(e => e.InterrogationId));

        // credited per writer
        async Task<List<TextEvent>> EntryEvents(List<string> interrogations)
        {
            var entries = await db.InvestigationInterrogationEntries.Where(e => interrogations.Contains(e.InterrogationId))
                .Select(e => new { e.Id, e.InterrogationId, e.CreatedById, e.CreatedAt, Chars = e.Question.Length + e.Answer.Length })
                .ToListAsync(ct);
            var ids = entries.Select(e => e.Id).ToList();
            var edits = await entryEdits.Where(a => ids.Contains(a.EntityId))
                .Select(a => new EditRow { Id = a.Id, RecordId = a.EntityId, AgentId = a.AgentId!, Timestamp = a.Timestamp })
                .ToListAsync(ct);
            var growth = await EditGrowthAsync(db, edits.Select(e => e.Id), entryFields, ct);
            var byEntry = edits.ToLookup(e => e.RecordId, StringComparer.OrdinalIgnoreCase);
            var events = new List<TextEvent>();
            foreach (var entry in entries)
            {
                var later = byEntry[entry.Id].ToList();
                var initial = Math.Max(entry.Chars - later.Sum(e => growth.GetValueOrDefault(e.Id)), 0);
                if (entry.CreatedById is not null)
                {
                    events.Add(new TextEvent(entry.InterrogationId, entry.CreatedById, entry.CreatedAt, 0, initial));
                }
                events.AddRange(later.Select(e =>
                    new TextEvent(entry.InterrogationId, e.AgentId, e.Timestamp, e.Id, growth.GetValueOrDefault(e.Id))));
            }
            return events;
        }

        await Written(db.InvestigationInterrogations.Where(v => investigations.Contains(v.InvestigationId)),
            ScoreKind.Interrogation,
            v => (v.Summary ?? "").Length + db.InvestigationInterrogationEntries.Where(e => e.InterrogationId == v.Id)
                .Sum(e => e.Question.Length + e.Answer.Length),
            [nameof(InvestigationInterrogation.Summary)], parts: new TextParts(entryScope, EntryEvents));
        await Written(db.InvestigationEvidence.Where(e => investigations.Contains(e.InvestigationId)), ScoreKind.Evidence,
            e => (e.Description ?? "").Length, [nameof(InvestigationEvidence.Description)]);
        await Written(db.InvestigationNotes.Where(n => investigations.Contains(n.InvestigationId)),
            ScoreKind.InvestigationNote, n => n.Text.Length, [nameof(InvestigationNote.Text)]);
        await Written(db.InvestigationPeople.Where(p => investigations.Contains(p.InvestigationId)),
            ScoreKind.InvestigationPerson, p => (p.Note ?? "").Length, [nameof(InvestigationPerson.Note)]);
        await Created(db.InvestigationCharges.Where(c => investigations.Contains(c.InvestigationId)), ScoreKind.Charge, _ => 0);

        async Task Photos<T>(IQueryable<T> set, Expression<Func<T, string>> record) where T : class, IAuditable
        {
            var q = set.Where(x => x.CreatedById != null && (since == null || x.CreatedAt >= since));
            if (agentId is not null)
            {
                q = q.Where(x => x.CreatedById == agentId);
            }
            // capped per record
            foreach (var g in (await q.Select(PhotoRowOf(record)).ToListAsync(ct))
                .GroupBy(r => (Agent: r.AgentId.ToLowerInvariant(), Record: r.RecordId.ToLowerInvariant())))
            {
                var agent = g.First().AgentId;
                for (var i = 0; i < Math.Min(g.Count(), ScoringRules.PhotosPerRecord); i++)
                {
                    Credit(agent, ScoreKind.Photo, 0);
                }
            }
        }

        await Photos(db.PersonPhotos.Where(p => db.People.Any(x => x.Id == p.PersonId)), p => p.PersonId);
        await Photos(db.FactionPhotos.Where(p => db.Factions.Any(x => x.Id == p.FactionId)), p => p.FactionId);
        await Photos(db.PersonGroupPhotos.Where(p => db.PersonGroups.Any(x => x.Id == p.PersonGroupId)), p => p.PersonGroupId);
        await Photos(db.PartyPhotos.Where(p => db.Parties.Any(x => x.Id == p.PartyId)), p => p.PartyId);
        await Photos(db.DrugRoutePhotos.Where(p => db.DrugRoutes.Any(x => x.Id == p.DrugRouteId)), p => p.DrugRouteId);
        await Photos(db.InvestigationEvidencePhotos.Where(p => db.InvestigationEvidence
            .Any(x => x.Id == p.EvidenceId && investigations.Contains(x.InvestigationId))), p => p.EvidenceId);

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

    /// <summary>Characters each edit added, read once per audit row.</summary>
    private async Task<Dictionary<long, int>> EditGrowthAsync(
        AppDbContext db, IEnumerable<long> auditIds, string[] fields, CancellationToken ct)
    {
        var growth = new Dictionary<long, int>();
        var missing = new List<long>();
        foreach (var id in auditIds.Distinct())
        {
            if (cache.TryGetValue(EditCacheKey + id, out int known))
            {
                growth[id] = known;
            }
            else
            {
                missing.Add(id);
            }
        }
        foreach (var chunk in missing.Chunk(EditBatch))
        {
            foreach (var row in await db.AuditLogs.Where(a => chunk.Contains(a.Id))
                .Select(a => new { a.Id, a.ChangesJson }).ToListAsync(ct))
            {
                var value = Growth(row.ChangesJson, fields);
                cache.Set(EditCacheKey + row.Id, value);
                growth[row.Id] = value;
            }
        }
        return growth;
    }

    // ChangesJson is {"Field":[old,new]}
    private static int Growth(string? changesJson, string[] fields)
    {
        if (string.IsNullOrEmpty(changesJson))
        {
            return 0;
        }
        try
        {
            using var doc = JsonDocument.Parse(changesJson);
            var total = 0;
            foreach (var field in fields)
            {
                if (doc.RootElement.TryGetProperty(field, out var el) && el.ValueKind == JsonValueKind.Array
                    && el.GetArrayLength() >= 2)
                {
                    total += TextLength(el[1]) - TextLength(el[0]);
                }
            }
            return total;
        }
        catch (JsonException)
        {
            return 0; /* malformed change payload */
        }
    }

    private static int TextLength(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.String)
        {
            return 0;
        }
        var text = value.GetString() ?? "";
        return text.Contains(EmbeddedImage, StringComparison.Ordinal) ? 0 : text.Length;
    }

    private static Expression<Func<AuditLog, bool>> TouchesAny(string[] fields)
    {
        var a = Expression.Parameter(typeof(AuditLog), "a");
        var json = Expression.Property(a, nameof(AuditLog.ChangesJson));
        var contains = typeof(string).GetMethod(nameof(string.Contains), [typeof(string)])!;
        var body = fields
            .Select(f => (Expression)Expression.Call(json, contains, Expression.Constant($"\"{f}\"")))
            .Aggregate(Expression.OrElse);
        return Expression.Lambda<Func<AuditLog, bool>>(body, a);
    }

    private static Expression<Func<T, string>> RecordId<T>()
    {
        var x = Expression.Parameter(typeof(T), "x");
        return Expression.Lambda<Func<T, string>>(Expression.Property(x, "Id"), x);
    }

    private static Expression<Func<T, bool>> InSet<T>(IQueryable<string> first, IQueryable<string> second)
    {
        var x = Expression.Parameter(typeof(T), "x");
        var id = Expression.Property(x, "Id");
        var contains = typeof(Queryable).GetMethods()
            .Single(m => m.Name == nameof(Queryable.Contains) && m.GetParameters().Length == 2)
            .MakeGenericMethod(typeof(string));
        var body = Expression.OrElse(
            Expression.Call(contains, first.Expression, id),
            Expression.Call(contains, second.Expression, id));
        return Expression.Lambda<Func<T, bool>>(body, x);
    }

    private static Expression<Func<T, RecordRow>> RecordRowOf<T>(Expression<Func<T, int>> chars) where T : class, IAuditable
    {
        var item = chars.Parameters[0];
        var body = Expression.MemberInit(Expression.New(typeof(RecordRow)),
            Expression.Bind(typeof(RecordRow).GetProperty(nameof(RecordRow.Id))!, Expression.Property(item, "Id")),
            Expression.Bind(typeof(RecordRow).GetProperty(nameof(RecordRow.AgentId))!,
                Expression.Property(item, nameof(IAuditable.CreatedById))),
            Expression.Bind(typeof(RecordRow).GetProperty(nameof(RecordRow.CreatedAt))!,
                Expression.Property(item, nameof(IAuditable.CreatedAt))),
            Expression.Bind(typeof(RecordRow).GetProperty(nameof(RecordRow.Chars))!, chars.Body));
        return Expression.Lambda<Func<T, RecordRow>>(body, item);
    }

    private sealed class RecordRow
    {
        public string Id { get; set; } = string.Empty;
        public string AgentId { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public int Chars { get; set; }
    }

    private static Expression<Func<T, PhotoRow>> PhotoRowOf<T>(Expression<Func<T, string>> record) where T : class, IAuditable
    {
        var item = record.Parameters[0];
        var body = Expression.MemberInit(Expression.New(typeof(PhotoRow)),
            Expression.Bind(typeof(PhotoRow).GetProperty(nameof(PhotoRow.AgentId))!,
                Expression.Property(item, nameof(IAuditable.CreatedById))),
            Expression.Bind(typeof(PhotoRow).GetProperty(nameof(PhotoRow.RecordId))!, record.Body));
        return Expression.Lambda<Func<T, PhotoRow>>(body, item);
    }

    private sealed class PhotoRow
    {
        public string AgentId { get; set; } = string.Empty;
        public string RecordId { get; set; } = string.Empty;
    }

    private sealed record TextEvent(string RecordId, string AgentId, DateTime At, long Order, int Growth);

    private sealed record TextParts(IQueryable<string> Scope, Func<List<string>, Task<List<TextEvent>>> Load);

    private sealed class EditRow
    {
        public long Id { get; set; }
        public string RecordId { get; set; } = string.Empty;
        public string AgentId { get; set; } = string.Empty;
        public DateTime Timestamp { get; set; }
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

        public void AddText(int text)
        {
            Points += text;
            TextPoints += text;
        }

        public AgentStats ToStats(int badges) => new(
            this[ScoreColumn.Records], this[ScoreColumn.Reports], this[ScoreColumn.Operations], this[ScoreColumn.Docs],
            this[ScoreColumn.Links], this[ScoreColumn.Classifications], this[ScoreColumn.Observations],
            this[ScoreColumn.SolvedCases], this[ScoreColumn.Photos], Points, TextPoints, badges);
    }
}
