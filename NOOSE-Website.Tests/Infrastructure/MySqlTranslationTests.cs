using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Data.Entities.Public;
using NOOSE_Website.Data.Entities.Recruiting;
using NOOSE_Website.Data.Entities.Requests;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Public;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Public;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>Proves the public-area queries translate against the production provider, not just against SQLite.</summary>
/// <remarks>
/// Every other integration test runs on SQLite, which is a different translator: a LINQ shape SQLite accepts can
/// still throw "could not be translated" on Pomelo, and it would do so at runtime, on a page an anonymous visitor
/// opened. <c>ToQueryString()</c> compiles the query without touching a database, so this needs no MySQL server —
/// only the provider. Deliberately not a general model test: it holds the shapes phase 5 introduced.
/// </remarks>
public sealed class MySqlTranslationTests : IDisposable
{
    private readonly AppDbContext _db = new(new DbContextOptionsBuilder<AppDbContext>()
        .UseMySql("server=localhost;database=none", ServerVersion.Parse("8.0.0-mysql"))
        .Options);

    public void Dispose() => _db.Dispose();

    /// <summary>Mirrors the status set PublicWantedService uses for the retraction hook.</summary>
    private static readonly PublicWantedStatus[] PubliclyVisible =
    [
        PublicWantedStatus.Veroeffentlicht,
        PublicWantedStatus.Beantragt,
        PublicWantedStatus.Gefasst,
    ];

    [Fact]
    public void Recency_level_case_translates()
    {
        var now = new DateTime(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc);
        var level = NOOSE_Website.Services.Lists.ComputedColumns.RecencyLevelOf<NOOSE_Website.Data.Entities.People.Person>(
            NOOSE_Website.Services.Lists.RecencyCutoffs.From(new RecencySettings(14, 30, false), false, now),
            p => p.ModifiedAt ?? p.CreatedAt, p => p.AgingDisabled, p => p.IsArchived);
        var sql = _db.People.OrderBy(level).ToQueryString();

        Assert.Contains("CASE", sql, StringComparison.Ordinal);
        Assert.Contains("@__", sql, StringComparison.Ordinal);
        Assert.DoesNotContain("2026-", sql[sql.IndexOf("SELECT", StringComparison.Ordinal)..], StringComparison.Ordinal);
    }

    [Fact]
    public void Recency_level_type_exempt_translates()
    {
        var level = NOOSE_Website.Services.Lists.ComputedColumns.RecencyLevelOf<NOOSE_Website.Data.Entities.People.Person>(
            NOOSE_Website.Services.Lists.RecencyCutoffs.From(new RecencySettings(14, 30, true), false, new DateTime(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc)),
            p => p.ModifiedAt ?? p.CreatedAt, p => p.AgingDisabled, p => p.IsArchived);

        Assert.NotEmpty(_db.People.OrderBy(level).ToQueryString());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Members_of_bad_factions_translate(bool includeFap)
    {
        var sql = ReleaseOpening.BadFactionPeople(_db, includeFap).Where(p => p.SecrecyLevel == DocumentClassification.Fap).ToQueryString();

        Assert.Contains("EXISTS", sql, StringComparison.Ordinal);
        Assert.Contains("`Freigabe` = 4", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void The_last_correction_of_a_report_translates()
    {
        var sql = _db.Feedbacks.OrderByDescending(f => f.CreatedAt)
            .Select(f => new { f.Id, EditedAt = _db.MessageVersions.Where(v => v.FeedbackId == f.Id).Max(v => (DateTime?)v.ReplacedAt) })
            .ToQueryString();

        Assert.Contains("MAX(", sql, StringComparison.Ordinal);
        Assert.Contains("ErsetztAm", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void Life_status_rank_translates()
    {
        var rank = NOOSE_Website.Services.Lists.ComputedColumns.LifeStatusRank<NOOSE_Website.Data.Entities.People.Person>(
            p => p.LifeStatus, p => p.DeadUntil, new DateTime(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc));
        var sql = _db.People.OrderBy(rank).ToQueryString();

        Assert.Contains("CASE", sql, StringComparison.Ordinal);
        Assert.Contains("@__", sql, StringComparison.Ordinal);
        Assert.DoesNotContain("2026-", sql[sql.IndexOf("SELECT", StringComparison.Ordinal)..], StringComparison.Ordinal);
    }

    [Fact]
    public void Search_index_ids_by_source_translates()
    {
        var sources = new HashSet<string> { "p1", "a1" };
        var sql = _db.Set<NOOSE_Website.Data.Entities.Search.SearchPhoneticKey>()
            .Where(r => sources.Contains(r.SourceId)).Select(r => r.Id).ToQueryString();

        Assert.Contains("IN (", sql, StringComparison.Ordinal);
        Assert.DoesNotContain("EntitaetId", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void ListSearch_like_with_escape_translates()
    {
        var pattern = NOOSE_Website.Services.Lists.ListSearch.Pattern("A%B");
        var sql = _db.People.Where(p => EF.Functions.Like(p.Name, pattern!, "\\")).ToQueryString();

        Assert.Contains("LIKE", sql, StringComparison.Ordinal);
        Assert.Contains("ESCAPE", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void TheRetractionHooksStatusSet_TranslatesToAnInClause()
    {
        // a static array in a Where is the one shape the retraction hook depends on, and it is the hook that keeps a
        // classified record off /gefasst — an untranslatable query here would throw exactly when it matters
        var sql = _db.OeffentlicheFahndungen
            .Where(f => f.PersonId == "p1" && PubliclyVisible.Contains(f.Status))
            .ToQueryString();

        Assert.Contains("IN (", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void TheArchiveQuery_Translates()
    {
        var sql = _db.OeffentlicheFahndungen
            .AsNoTracking()
            .Where(f => f.Status == PublicWantedStatus.Gefasst && f.CaseNumber != null && f.CapturedAt != null)
            .OrderByDescending(f => f.CapturedAt)
            .Take(100)
            .Select(f => new { f.PersonId, f.CaseNumber, f.Kind, f.DisplayName, HasPhoto = f.PhotoFileName != null, f.CapturedAt })
            .ToQueryString();

        Assert.Contains("LIMIT", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void TheHintLookup_TranslatesIncludingItsOrderingOverTheNavigation()
    {
        // ordering by a navigation property is the part most likely to fall over; it decides the chip order outside
        List<string> ids = ["f1", "f2"];
        var sql = _db.FahndungWarnhinweise
            .AsNoTracking()
            .Where(z => ids.Contains(z.FahndungId) && z.Warnhinweis!.IsActive)
            .OrderBy(z => z.Warnhinweis!.SortOrder).ThenBy(z => z.Warnhinweis!.Name)
            .Select(z => new { z.FahndungId, Label = z.Warnhinweis!.Name, z.Warnhinweis.Colour })
            .ToQueryString();

        Assert.Contains("JOIN", sql, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Chronik_nth_newest_time_translates_for_each_source()
    {
        var from = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var to = from.AddYears(1);
        string[] types = ["Person", "Faction"];
        var skip = 20 * GlobalChronikService.RecentWindowFactor - 1;
        var sql = new[]
        {
            _db.AuditLogs.Where(a => types.Contains(a.EntityType) && a.Timestamp >= from && a.Timestamp < to)
                .OrderByDescending(a => a.Timestamp).Skip(skip).Select(a => a.Timestamp).Take(1).ToQueryString(),
            _db.ClassificationHistory.Where(e => types.Contains(e.EntityType) && e.Timestamp >= from && e.Timestamp < to)
                .OrderByDescending(e => e.Timestamp).Skip(skip).Select(e => e.Timestamp).Take(1).ToQueryString(),
            _db.ThreatScoreHistory.Where(h => types.Contains(h.EntityType) && h.Timestamp >= from && h.Timestamp < to)
                .OrderByDescending(h => h.Timestamp).Skip(skip).Select(h => h.Timestamp).Take(1).ToQueryString(),
        };

        Assert.All(sql, q => Assert.Contains($"OFFSET {skip}", q, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Sparkline_top_n_per_group_translates()
    {
        List<string> ids = ["f1"];
        var scores = _db.ThreatScoreHistory.Where(h => h.EntityType == "Faction" && ids.Contains(h.EntityId) && h.Score != null);
        var sql = scores.Select(h => h.EntityId).Distinct()
            .SelectMany(id => scores.Where(h => h.EntityId == id)
                .OrderByDescending(h => h.Timestamp).ThenByDescending(h => h.Id).Take(8))
            .Select(h => new { h.EntityId, h.Timestamp, Score = h.Score!.Value })
            .ToQueryString();

        Assert.Contains("ROW_NUMBER", sql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("COUNT(*)", sql, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TheAssignmentNarrowing_TranslatesWithTwoContains()
    {
        List<string> requested = ["w1"];
        HashSet<string> existing = ["w2"];
        var sql = _db.Warnhinweise
            .Where(w => requested.Contains(w.Id) && (w.IsActive || existing.Contains(w.Id)))
            .Select(w => w.Id)
            .ToQueryString();

        Assert.Contains("SELECT", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void TheUsageCount_Translates()
    {
        var sql = _db.FahndungWarnhinweise
            .GroupBy(z => z.WarnhinweisId)
            .Select(g => new { WarnhinweisId = g.Key, Count = g.Count() })
            .ToQueryString();

        Assert.Contains("GROUP BY", sql, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TheSuppressionBelt_TranslatesWithIgnoreQueryFilters()
    {
        List<string> ids = ["p1"];
        var sql = _db.People
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(p => ids.Contains(p.Id) && !p.IsDeleted
                && p.SecrecyLevel == DocumentClassification.None)
            .Select(p => p.Id)
            .ToQueryString();

        Assert.Contains("SELECT", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void Compiled_session_row_translates()
    {
        var sql = CompiledQueries.SessionRowSource.Compile()(_db, "a1").ToQueryString();

        Assert.Contains("SecurityStamp", sql, StringComparison.Ordinal);
        Assert.DoesNotContain("Codename", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void Compiled_record_name_translates()
    {
        Assert.Equal(10, CompiledQueries.RecordNameSource.Count);
        foreach (var (typeKey, source) in CompiledQueries.RecordNameSource)
        {
            var sql = source.Compile()(_db, "x1").ToQueryString();
            var select = sql[sql.IndexOf("SELECT", StringComparison.Ordinal)..sql.IndexOf("FROM", StringComparison.Ordinal)];

            Assert.DoesNotContain(",", select, StringComparison.Ordinal);
            Assert.True(sql.Contains("IstGeloescht", StringComparison.Ordinal), typeKey);
            Assert.Contains("`Id` = ", sql, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Compiled_unread_count_translates()
    {
        var sql = CompiledQueries.UnreadSource.Compile()(_db, "a1").ToQueryString();

        Assert.Contains("`GelesenAm` IS NULL", sql, StringComparison.Ordinal);
        Assert.Contains("`EmpfaengerId` = ", sql, StringComparison.Ordinal);
        Assert.Contains("IstGeloescht", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void TheExpirySweep_Translates()
    {
        var now = new DateTime(2026, 8, 14, 12, 0, 0, DateTimeKind.Utc);
        var sql = _db.OeffentlicheFahndungen
            .Where(f => f.Status == PublicWantedStatus.Veroeffentlicht && f.ExpiresAt != null && f.ExpiresAt <= now)
            .OrderBy(f => f.ExpiresAt)
            .Take(200)
            .ToQueryString();

        Assert.Contains("LIMIT", sql, StringComparison.Ordinal);
    }

    /// <summary>Mirrors the states BewerbungTestExpiryService skips.</summary>
    private static readonly BewerbungStatus[] Decided =
        [BewerbungStatus.Angenommen, BewerbungStatus.Abgelehnt, BewerbungStatus.Geschlossen];

    [Fact]
    public void TheTestAttemptExpirySweep_Translates()
    {
        // the sweep hands in an abandoned attempt; untranslatable it would throw in a background worker, where
        // nobody watches, and every timed-out applicant would sit unclosed until someone opened the page
        var now = new DateTime(2026, 9, 3, 12, 0, 0, DateTimeKind.Utc);
        var sql = _db.BewerbungTestAssignments
            .Where(a => a.CompletedAt == null && a.DeadlineAt != null && a.DeadlineAt <= now)
            .OrderBy(a => a.DeadlineAt)
            .Take(100)
            .ToQueryString();

        Assert.Contains("LIMIT", sql, StringComparison.Ordinal);
        Assert.Contains("FristBis", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void TheSweepsDecidedFilterInThePredicate_TranslatesToAnExists()
    {
        // the filter has to live in the predicate, not in the loop, or attempts it never closes keep
        // occupying the head of every ordered batch. That only helps if it translates.
        var now = new DateTime(2026, 9, 3, 12, 0, 0, DateTimeKind.Utc);
        var sql = _db.BewerbungTestAssignments
            .Where(a => a.CompletedAt == null && a.DeadlineAt != null && a.DeadlineAt <= now
                && _db.Bewerbungen.Any(b => b.Id == a.BewerbungId && !Decided.Contains(b.Status)))
            .OrderBy(a => a.DeadlineAt)
            .Take(100)
            .ToQueryString();

        Assert.Contains("EXISTS", sql, StringComparison.Ordinal);
        Assert.Contains("LIMIT", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void TheOverdueCloseClaim_Translates()
    {
        var now = new DateTime(2026, 9, 3, 12, 0, 0, DateTimeKind.Utc);
        var sql = _db.BewerbungTestAssignments
            .Where(a => a.Id == "a1" && a.CompletedAt == null)
            .Where(a => a.DeadlineAt != null && a.DeadlineAt <= now && a.StartedAt != null)
            .ToQueryString();

        Assert.Contains("FristBis", sql, StringComparison.Ordinal);
        Assert.Contains("GestartetAm", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void TheSweepsDecidedFilter_TranslatesToAnInClause()
    {
        var ids = new[] { "b1", "b2" };
        var sql = _db.Bewerbungen
            .Where(b => ids.Contains(b.Id) && !Decided.Contains(b.Status))
            .ToQueryString();

        Assert.Contains("IN (", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void TheAttemptStartClaim_Translates()
    {
        // the compare-and-swap that stamps the clock exactly once despite prerender, a second tab and F5.
        // ExecuteUpdate cannot be compiled without a connection, so the Where clause is what is checked.
        var sql = _db.BewerbungTestAssignments
            .Where(a => a.Id == "a1" && a.StartedAt == null)
            .ToQueryString();

        Assert.Contains("GestartetAm", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void TheAttemptCloseClaim_Translates()
    {
        var sql = _db.BewerbungTestAssignments
            .Where(a => a.Id == "a1" && a.CompletedAt == null)
            .ToQueryString();

        Assert.Contains("AbgeschlossenAm", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void TheLiveAttemptGuard_Translates()
    {
        // the guard that refuses a structural edit while a timed attempt runs
        var now = new DateTime(2026, 9, 3, 12, 0, 0, DateTimeKind.Utc);
        var sql = _db.BewerbungTestAssignments
            .Where(a => a.TestId == "t1" && a.StartedAt != null && a.CompletedAt == null
                && a.DeadlineAt != null && a.DeadlineAt > now)
            .ToQueryString();

        Assert.Contains("SELECT", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void TheDraftUpsertLookup_Translates()
    {
        var questionIds = new[] { "q1", "q2" };
        var sql = _db.BewerbungTestAnswers
            .Where(a => a.AssignmentId == "a1" && questionIds.Contains(a.QuestionId))
            .ToQueryString();

        Assert.Contains("IN (", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void TheRecentErrorSum_TranslatesToAGroupedSum()
    {
        List<string> numbers = ["F-22222", "F-33333"];
        var from = new DateOnly(2026, 12, 9);
        var today = new DateOnly(2026, 12, 15);
        var sql = _db.ErrorDays.AsNoTracking()
            .Where(d => numbers.Contains(d.Number) && d.Day >= from && d.Day <= today)
            .GroupBy(d => d.Number)
            .Select(g => new { Number = g.Key, Count = g.Sum(d => d.Count) })
            .ToQueryString();

        Assert.Contains("SUM(", sql, StringComparison.Ordinal);
        Assert.Contains("GROUP BY", sql, StringComparison.Ordinal);
        Assert.Contains("IN (", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void TheBountySum_TranslatesToAGroupedSum()
    {
        // this is the number an anonymous visitor reads; "could not be translated" here is an HTTP 500 on /gesucht
        List<string> ids = ["f1", "f2"];
        var sql = _db.FahndungKopfgeldAnteile
            .AsNoTracking()
            .Where(k => ids.Contains(k.WantedId)
                && (k.Status == BountyShareStatus.Zugesagt || k.Status == BountyShareStatus.Gesichert))
            .GroupBy(k => k.WantedId)
            .Select(g => new { WantedId = g.Key, Total = g.Sum(k => k.Amount) })
            .ToQueryString();

        Assert.Contains("GROUP BY", sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("SUM(", sql, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TheCoverageQuery_TranslatesGroupingOverANullableEnum()
    {
        // grouping by Account!.Value is the shape most likely to fall over: a nullable enum key on Pomelo
        var sql = _db.FahndungKopfgeldAnteile
            .AsNoTracking()
            .Where(k => k.Account != null
                && ((k.Origin == BountyOrigin.NooseKasse && k.Status == BountyShareStatus.Zugesagt)
                    || (k.Origin == BountyOrigin.AgentPrivat && k.Status == BountyShareStatus.Gesichert)))
            .GroupBy(k => k.Account!.Value)
            .Select(g => new { Account = g.Key, Total = g.Sum(k => k.Amount) })
            .ToQueryString();

        Assert.Contains("GROUP BY", sql, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ThePendingBountyRequestQuery_TranslatesItsCorrelatedExists()
    {
        var sql = _db.Requests
            .Where(a => a.Type == RequestType.Kopfgeld
                && a.Status == RequestStatus.Requested
                && _db.FahndungKopfgeldAnteile.Any(k => k.Id == a.BountyShareId
                    && k.Status == BountyShareStatus.Beantragt))
            .ToQueryString();

        Assert.Contains("EXISTS", sql, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TheBountyRequestInbox_TranslatesItsJoinAndNavigation()
    {
        var sql = _db.Requests
            .Where(a => a.Type == RequestType.Kopfgeld && a.Status == RequestStatus.Requested)
            .OrderBy(a => a.CreatedAt)
            .Join(_db.FahndungKopfgeldAnteile, a => a.BountyShareId, k => k.Id, (a, k) => new { Request = a, Share = k })
            .Select(x => new { x.Request.Id, Name = x.Share.Wanted!.DisplayName, x.Share.Amount, x.Share.Account })
            .ToQueryString();

        Assert.Contains("JOIN", sql, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TheBountyRequestDeduplication_TranslatesItsNestedExists()
    {
        // two correlated subqueries in one predicate; it runs on a write path, so a failure here is a 500 for an agent
        var sql = _db.Requests
            .Where(a => a.Type == RequestType.Kopfgeld && a.Status == RequestStatus.Requested
                && _db.FahndungKopfgeldAnteile.Any(k => k.Id == a.BountyShareId
                    && k.Status == BountyShareStatus.Beantragt
                    && _db.OeffentlicheFahndungen.Any(f => f.Id == k.WantedId)))
            .Where(a => _db.FahndungKopfgeldAnteile.Any(k => k.Id == a.BountyShareId && k.WantedId == "f1"))
            .ToQueryString();

        Assert.Contains("EXISTS", sql, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TheViewCounterPredicate_Translates()
    {
        // ExecuteUpdate itself cannot be compiled without a connection; its Where clause is the part that could fail
        var now = new DateTime(2026, 8, 14, 12, 0, 0, DateTimeKind.Utc);
        var sql = _db.OeffentlicheFahndungen
            .Where(f => f.CaseNumber == "FIB-FA-2026-0001"
                && f.Status == PublicWantedStatus.Veroeffentlicht
                && (f.ExpiresAt == null || f.ExpiresAt > now))
            .ToQueryString();

        Assert.Contains("SELECT", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void TheTipQuotaCount_TranslatesWithTheSoftDeleteFilterOff()
    {
        // IgnoreQueryFilters is the point: a deleted tip must still count against the quota
        var since = new DateTime(2026, 8, 16, 12, 0, 0, DateTimeKind.Utc);
        var unfiltered = _db.Hinweise.IgnoreQueryFilters()
            .Where(h => h.CitizenProfileId == "profil1" && h.CreatedAt >= since)
            .Select(h => h.Id)
            .ToQueryString();
        var filtered = _db.Hinweise
            .Where(h => h.CitizenProfileId == "profil1" && h.CreatedAt >= since)
            .Select(h => h.Id)
            .ToQueryString();

        Assert.DoesNotContain("IstGeloescht", unfiltered, StringComparison.Ordinal);
        Assert.Contains("IstGeloescht", filtered, StringComparison.Ordinal);
    }

    [Fact]
    public void TheTipInboxProjection_TranslatesAcrossThreeOptionalNavigations()
    {
        // citizen profile, notice and handler are all optional; the inbox reads a column from each
        var sql = _db.Hinweise.AsNoTracking()
            .Where(h => h.Status == TipStatus.Neu)
            .OrderByDescending(h => h.Priority).ThenByDescending(h => h.CreatedAt)
            .Take(200)
            .Select(h => new
            {
                h.Id,
                h.CaseNumber,
                CitizenFirstName = h.CitizenProfile!.FirstName,
                WantedCaseNumber = h.Wanted!.CaseNumber,
                HandlerCodename = h.Handler!.Codename,
            })
            .ToQueryString();

        Assert.Contains("LEFT JOIN", sql, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TheUnreadMessageLookup_Translates()
    {
        var ids = new[] { "h1", "h2" };
        var sql = _db.HinweisNachrichten.AsNoTracking()
            .Where(m => ids.Contains(m.HinweisId) && m.Audience == TipMessageAudience.Buerger && !m.AuthorIsCitizen)
            .Select(m => new { m.HinweisId, m.CreatedAt })
            .ToQueryString();

        Assert.Contains("SELECT", sql, StringComparison.Ordinal);
    }
    [Fact]
    public void TheDuplicateCandidateWindow_TranslatesInBothReferenceBranches()
    {
        // spelled-out branches: comparing the column to a null variable would translate to "= NULL" and find nothing
        var since = new DateTime(2026, 8, 16, 12, 0, 0, DateTimeKind.Utc);
        var withReference = _db.Hinweise.AsNoTracking()
            .Where(h => h.Id != "h1" && h.CreatedAt >= since)
            .Where(h => h.WantedId == "f1")
            .OrderByDescending(h => h.CreatedAt)
            .Take(300)
            .Select(h => new { h.Id, h.Text, h.DuplicateGroupId })
            .ToQueryString();
        var withoutReference = _db.Hinweise.AsNoTracking()
            .Where(h => h.Id != "h1" && h.CreatedAt >= since)
            .Where(h => h.WantedId == null)
            .OrderByDescending(h => h.CreatedAt)
            .Take(300)
            .Select(h => new { h.Id, h.Text, h.DuplicateGroupId })
            .ToQueryString();

        Assert.Contains("LIMIT", withReference, StringComparison.Ordinal);
        Assert.Contains("IS NULL", withoutReference, StringComparison.Ordinal);
    }

    [Fact]
    public void TheDuplicateGroupCount_TranslatesToAGroupedCountOverANullableColumn()
    {
        var groups = new[] { "g1", "g2" };
        var sql = _db.Hinweise.AsNoTracking()
            .Where(h => h.DuplicateGroupId != null && groups.Contains(h.DuplicateGroupId))
            .GroupBy(h => h.DuplicateGroupId!)
            .Select(g => new { Group = g.Key, Count = g.Count() })
            .ToQueryString();

        Assert.Contains("GROUP BY", sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("COUNT(", sql, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TheAdvertisedBountyPerNotice_TranslatesToAGroupedSum()
    {
        // the priority stamper reads the same predicate the public snapshot sums with
        var ids = new[] { "f1", "f2" };
        var sql = _db.FahndungKopfgeldAnteile.AsNoTracking()
            .Where(k => ids.Contains(k.WantedId))
            .Where(BountyShares.Advertised)
            .GroupBy(k => k.WantedId)
            .Select(g => new { WantedId = g.Key, Total = g.Sum(k => k.Amount) })
            .ToQueryString();

        Assert.Contains("SUM(", sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("GROUP BY", sql, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ThePriorityStampScope_TranslatesTheOpenRowsPredicate()
    {
        var sql = _db.Hinweise.AsNoTracking()
            .Where(TipRules.OpenRows)
            .Where(h => h.WantedId == "f1")
            .Select(h => new { h.Id, h.WantedId, h.CitizenProfileId, h.Priority })
            .ToQueryString();

        Assert.Contains("Status", sql, StringComparison.Ordinal);
        Assert.Contains("IstGeloescht", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void TheTrustCounterRecount_TranslatesItsConfirmedPredicate()
    {
        var sql = _db.Hinweise.AsNoTracking()
            .Where(TipRules.ConfirmedRows)
            .Where(h => h.CitizenProfileId == "profil1")
            .Select(h => h.Id)
            .ToQueryString();

        Assert.Contains("Status", sql, StringComparison.Ordinal);
        Assert.Contains("IstGeloescht", sql, StringComparison.Ordinal);
    }

    // ---- phase 9: the reward ----

    [Fact]
    public void TheRewardRowsOfANotice_TranslateAcrossThreeNavigations()
    {
        // reward → share and reward → tip → citizen in one projection; the deepest shape the phase introduced
        var ids = new[] { "k1", "k2" };
        var sql = _db.HinweisBelohnungen.AsNoTracking()
            .Where(b => ids.Contains(b.ShareId))
            .OrderByDescending(b => b.PaidAt)
            .Select(b => new
            {
                b.ReceiptNumber,
                TipCaseNumber = b.Tip!.CaseNumber,
                b.Tip!.WantsAnonymity,
                FirstName = b.Tip!.CitizenProfile!.FirstName,
                Origin = b.Share!.Origin,
                b.KassenBuchungId,
            })
            .ToQueryString();

        Assert.Contains("Hinweise", sql, StringComparison.Ordinal);
        Assert.Contains("FahndungKopfgeldAnteile", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void TheReceiptLookup_TranslatesTheWholeChainToTheNotice()
    {
        var sql = _db.HinweisBelohnungen.AsNoTracking()
            .Where(b => b.ReceiptNumber == "FIB-BEL-2026-0001")
            .Select(b => new
            {
                b.Amount,
                WantedCaseNumber = b.Tip!.Wanted!.CaseNumber,
                CitizenUserId = b.Tip!.CitizenProfile!.UserId,
            })
            .ToQueryString();

        Assert.Contains("BelegNummer", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void TheOwnRewardsOfACitizen_TranslateOverTheTipNavigation()
    {
        var sql = _db.HinweisBelohnungen.AsNoTracking()
            .Where(b => b.Tip!.CitizenProfileId == "profil1")
            .Select(b => new { b.ReceiptNumber, TipCaseNumber = b.Tip!.CaseNumber, b.Amount, b.PaidAt })
            .ToQueryString();

        Assert.Contains("BuergerProfilId", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void ThePayoutCompareAndSwap_TranslatesTheAdvertisedPredicate()
    {
        // the settle step runs as ExecuteUpdate; what has to translate is its filter
        var sql = _db.FahndungKopfgeldAnteile
            .Where(k => k.WantedId == "f1")
            .Where(BountyShares.Advertised)
            .ToQueryString();

        Assert.Contains("Status", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void TheChronicleFanInOfAReward_TranslatesItsThreeHops()
    {
        // reward → share → notice → person file, the shape ChronikParentResolver compiles
        var ids = new List<string> { "b1" };
        var sql = _db.HinweisBelohnungen.IgnoreQueryFilters()
            .Where(b => ids.Contains(b.Id) && b.Share!.Wanted!.PersonId != null)
            .Select(b => new { b.Id, ParentId = b.Share!.Wanted!.PersonId! })
            .ToQueryString();

        Assert.Contains("PersonId", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void TheTicketDeskProjection_TranslatesItsSearchAndItsTwoNavigations()
    {
        var sql = _db.Tickets.AsNoTracking()
            .Where(TicketRules.ScopeFilter(TicketInboxScope.Offen))
            .Where(t => t.CaseNumber.Contains("T-2026")
                || t.Subject.Contains("T-2026")
                || t.CitizenProfile!.FirstName.Contains("T-2026")
                || t.CitizenProfile!.LastName.Contains("T-2026"))
            .OrderByDescending(t => t.LastActivityAt)
            .Select(t => new
            {
                t.Id,
                FirstName = t.CitizenProfile!.FirstName,
                HandlerCodename = t.Handler!.Codename,
            })
            .ToQueryString();

        Assert.Contains("LetzteAktivitaetAm", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void TheTicketOpenCap_TranslatesTheOpenRowsPredicate()
    {
        // the cap runs the same expression the badge counts with; an untranslatable one would break opening
        var sql = _db.Tickets.AsNoTracking()
            .Where(t => t.CitizenProfileId == "profil1")
            .Where(TicketRules.OpenRows)
            .ToQueryString();

        Assert.Contains("Status", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void TheTicketDailyCap_TranslatesWithTheSoftDeleteFilterOff()
    {
        // IgnoreQueryFilters is what keeps deleting from refilling the quota
        var since = new DateTime(2026, 8, 19, 12, 0, 0, DateTimeKind.Utc);
        // projected to one column, like the Count the service runs: an entity query lists every column, and
        // the soft-delete flag would then show up in the SELECT rather than in the WHERE this asserts about
        var sql = _db.Tickets.IgnoreQueryFilters()
            .Where(t => t.CitizenProfileId == "profil1" && t.CreatedAt >= since)
            .Select(t => t.Id)
            .ToQueryString();

        Assert.DoesNotContain("IstGeloescht", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void TheTicketUnreadLookup_TranslatesItsAudienceAndSideFilter()
    {
        var ids = new List<string> { "t1" };
        var sql = _db.TicketNachrichten.AsNoTracking()
            .Where(m => ids.Contains(m.TicketId) && m.Audience == TicketMessageAudience.Buerger
                && m.AuthorIsCitizen == false)
            .Select(m => new { m.TicketId, m.CreatedAt })
            .ToQueryString();

        Assert.Contains("VonBuerger", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void TheActiveTemplateLookup_TranslatesItsKindAndOrder()
    {
        // the one shape the template read path knows, and the automatic confirmation runs it on every submission
        var sql = _db.OeffentlicheVorlagen.AsNoTracking()
            .Where(v => v.Kind == PublicTemplateKind.HinweisEingang && v.IsActive)
            .OrderBy(v => v.SortOrder).ThenBy(v => v.Title)
            .Select(v => new { v.Id, v.Kind, v.Title, v.Text, v.IsActive, v.SortOrder })
            .ToQueryString();

        Assert.Contains("Reihenfolge", sql, StringComparison.Ordinal);
        Assert.Contains("IstAktiv", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void TheOrganisationSnapshot_Translates()
    {
        // the one shape an anonymous visitor triggers on /organisationen and on both hazard rankings
        var sql = _db.OeffentlicheFraktionsprofile.AsNoTracking()
            .Where(p => p.Status == PublicProfileStatus.Veroeffentlicht)
            .OrderByDescending(p => p.PublishedAt)
            .Select(p => new
            {
                p.FactionId,
                p.DisplayName,
                p.Standing,
                p.PublicHazardLevel,
                p.DescriptionHtml,
                p.PublishedAt,
            })
            .ToQueryString();

        Assert.Contains("Einordnung", sql, StringComparison.Ordinal);
        Assert.Contains("OeffentlicheGefahrenstufe", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void TheSuppressionBelt_TranslatesOverTheFactionFiles()
    {
        // the second query the belt is: a subquery using IgnoreQueryFilters would strip the soft-delete filter from
        // the outer set as well, so this shape is the one that must compile
        var ids = new List<string> { "f1" };
        var sql = _db.Factions
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(f => ids.Contains(f.Id) && !f.IsDeleted
                && f.SecrecyLevel == DocumentClassification.None)
            .Select(f => f.Id)
            .ToQueryString();

        Assert.Contains("`Freigabe`", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void TheManagementProjection_TranslatesOverBothNavigations()
    {
        // the faction case number and the publisher's codename come through two optional navigations; on a deleted
        // faction the join has to yield null rather than fail
        var sql = _db.OeffentlicheFraktionsprofile.AsNoTracking()
            .OrderByDescending(p => p.CreatedAt)
            .Select(p => new { p.Id, Akte = p.Faction!.CaseNumber, Von = p.PublishedBy!.Codename })
            .ToQueryString();

        Assert.Contains("LEFT JOIN", sql, StringComparison.Ordinal);
    }

    /// <summary>Mirrors the state set in which a notice occupies its subject.</summary>
    private static readonly PublicWantedStatus[] LiveStates =
    [
        PublicWantedStatus.Entwurf,
        PublicWantedStatus.Beantragt,
        PublicWantedStatus.Veroeffentlicht,
    ];

    [Fact]
    public void TheItemDuplicateCheck_TranslatesOverKindNameAndState()
    {
        // deduplicated on the text rather than on the profile row: the file's profile children are replaced
        // wholesale on every save, so their ids are worthless a moment later
        var sql = _db.OeffentlicheFahndungen
            .Where(f => f.PersonId == "p1" && f.Kind == PublicWantedKind.Fahrzeug && f.DisplayName == "4XYZ123"
                && LiveStates.Contains(f.Status))
            .ToQueryString();

        Assert.Contains("AnzeigeName", sql, StringComparison.Ordinal);
        Assert.Contains("IN (", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void TheItemKindFilter_TranslatesAsANamedExpression()
    {
        // the kind axis is named rather than spelled out at each site; it has to survive the translation as one
        var sql = _db.OeffentlicheFahndungen
            .AsNoTracking()
            .Where(WantedKinds.ItemRows)
            .Where(f => f.PersonId == "p1")
            .Select(f => new { f.Kind, f.DisplayName })
            .ToQueryString();

        Assert.Contains("Art", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void TheObjectionDeskProjection_TranslatesOverAllThreeNavigations()
    {
        // notice, citizen profile and decider come through three optional navigations; on a deleted case the last
        // one has to yield null rather than fail
        var sql = _db.FahndungEinsprueche.AsNoTracking()
            .OrderByDescending(e => e.CreatedAt)
            .Select(e => new
            {
                e.Id,
                Fahndung = e.Wanted!.CaseNumber,
                Buerger = e.CitizenProfile!.FirstName + " " + e.CitizenProfile.LastName,
                Von = e.DecidedBy!.Codename,
                Vorgang = e.LinkedCase!.CaseNumber,
            })
            .ToQueryString();

        Assert.Contains("LEFT JOIN", sql, StringComparison.Ordinal);
        Assert.Contains("Aktenzeichen", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void TheObjectionCaps_TranslateIncludingTheNamedOpenPredicate()
    {
        // the per-notice cap names the open predicate rather than spelling it out; it has to survive translation
        var open = _db.FahndungEinsprueche
            .Where(e => e.CitizenProfileId == "b1" && e.WantedId == "f1")
            .Where(ObjectionRules.OpenRows)
            .ToQueryString();
        Assert.Contains("Status", open, StringComparison.Ordinal);

        // and the daily cap widens past the soft-delete filter on purpose. Counted rather than searched: the
        // column is in the SELECT list either way, so only the extra occurrence in the WHERE tells them apart.
        var daily = _db.FahndungEinsprueche.IgnoreQueryFilters()
            .Where(e => e.CitizenProfileId == "b1")
            .ToQueryString();
        var filtered = _db.FahndungEinsprueche
            .Where(e => e.CitizenProfileId == "b1")
            .ToQueryString();
        Assert.True(Occurrences(filtered, "IstGeloescht") > Occurrences(daily, "IstGeloescht"),
            "IgnoreQueryFilters muss den Soft-Delete-Filter aus dem WHERE nehmen.");
    }

    [Fact]
    public void ThePressHubProjection_TranslatesWithItsLimitAndNullFilter()
    {
        // the public hub reads a capped, ordered projection over a nullable case number; the filter is what makes
        // the dictionary key non-null rather than an assumption about it
        var sql = _db.Pressemitteilungen
            .AsNoTracking()
            .Where(x => x.Status == PressReleaseStatus.Veroeffentlicht && x.CaseNumber != null)
            .OrderByDescending(x => x.PublishedAt)
            .Take(50)
            .Select(x => new { x.CaseNumber, x.ContentTitle, x.ContentTeaser, x.ContentHtml, x.PublishedAt })
            .ToQueryString();

        Assert.Contains("Aktenzeichen", sql, StringComparison.Ordinal);
        Assert.Contains("LIMIT", sql, StringComparison.Ordinal);
        Assert.Contains("IS NOT NULL", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void ThePressPanelProjection_TranslatesTheDraftComparisonAndThePublisherName()
    {
        // the panel compares three snapshot columns against their working copies and reaches the publisher over an
        // optional navigation
        var sql = _db.Pressemitteilungen
            .AsNoTracking()
            .OrderByDescending(x => x.PublishedAt ?? x.CreatedAt)
            .Select(x => new
            {
                x.Id,
                Differs = (x.DraftHtml ?? string.Empty) != (x.ContentHtml ?? string.Empty)
                    || x.Title != (x.ContentTitle ?? string.Empty)
                    || x.Teaser != (x.ContentTeaser ?? string.Empty),
                Publisher = x.PublishedBy!.Codename,
            })
            .ToQueryString();

        Assert.Contains("LEFT JOIN", sql, StringComparison.Ordinal);
        Assert.Contains("EntwurfHtml", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void TheWarningHubQuery_TranslatesIncludingItsExpiryFilter()
    {
        var now = new DateTime(2026, 8, 31, 12, 0, 0, DateTimeKind.Utc);
        var sql = _db.OeffentlicheWarnungen
            .AsNoTracking()
            .Where(w => w.Status == PublicWarningStatus.Veroeffentlicht && (w.ValidUntil == null || w.ValidUntil > now))
            .OrderByDescending(w => w.PublishedAt)
            .Take(20)
            .Select(w => new { Title = w.ContentTitle ?? string.Empty, Html = w.ContentHtml ?? string.Empty, w.ValidUntil, w.PublishedAt })
            .ToQueryString();

        Assert.Contains("LIMIT", sql, StringComparison.Ordinal);
        Assert.Contains("GueltigBis", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void TheWarningPanelQuery_TranslatesIncludingTheExpiredFlagAndTheOptionalPublisher()
    {
        var now = new DateTime(2026, 8, 31, 12, 0, 0, DateTimeKind.Utc);
        var sql = _db.OeffentlicheWarnungen
            .AsNoTracking()
            .OrderByDescending(w => w.PublishedAt ?? w.CreatedAt)
            .Select(w => new
            {
                w.Id,
                Differs = (w.DraftHtml ?? string.Empty) != (w.ContentHtml ?? string.Empty)
                    || w.Title != (w.ContentTitle ?? string.Empty),
                Expired = w.ValidUntil != null && w.ValidUntil <= now,
                Publisher = w.PublishedBy!.Codename,
            })
            .ToQueryString();

        Assert.Contains("LEFT JOIN", sql, StringComparison.Ordinal);
        Assert.Contains("EntwurfHtml", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void TheReportHubQuery_TranslatesIncludingItsPeriodOrdering()
    {
        var sql = _db.OeffentlicheLageberichte
            .AsNoTracking()
            .Where(r => r.Status == PublicReportStatus.Veroeffentlicht)
            .OrderByDescending(r => r.Year).ThenByDescending(r => r.Month)
            .Take(24)
            .Select(r => new PublicReportView(r.Year, r.Month, r.ContentTitle ?? string.Empty,
                r.ContentHtml ?? string.Empty, r.PublishedAt))
            .ToQueryString();

        Assert.Contains("LIMIT", sql, StringComparison.Ordinal);
        Assert.Contains("Jahr", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void TheReportPanelQuery_TranslatesBothOptionalNavigationsAsLeftJoins()
    {
        var sql = _db.OeffentlicheLageberichte
            .AsNoTracking()
            .OrderByDescending(r => r.Year).ThenByDescending(r => r.Month)
            .Select(r => new
            {
                r.Id,
                Differs = (r.DraftHtml ?? string.Empty) != (r.ContentHtml ?? string.Empty)
                    || r.Title != (r.ContentTitle ?? string.Empty),
                Publisher = r.PublishedBy!.Codename,
                HasAnchor = r.SituationReport != null,
            })
            .ToQueryString();

        // the anchor is optional so the row survives a deleted monthly report; a required navigation would be INNER
        Assert.Contains("LEFT JOIN", sql, StringComparison.Ordinal);
        Assert.Contains("EntwurfHtml", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void TheReportAnchorQuery_TranslatesItsNotExistsSubquery()
    {
        // reads the internal archive minus the months that already have a public text; SQLite takes the shape, and
        // "could not be translated" would only show up on the settings page against MySQL
        var sql = _db.SituationReports
            .AsNoTracking()
            .Where(l => !_db.OeffentlicheLageberichte.Any(r => r.SituationReportId == l.Id))
            .OrderByDescending(l => l.Year).ThenByDescending(l => l.Month)
            .Select(l => new PublicReportAnchor(l.Id, l.Year, l.Month, l.Title))
            .ToQueryString();

        Assert.Contains("Lageberichte", sql, StringComparison.Ordinal);
        Assert.Contains("EXISTS", sql, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TheSituationQuery_TranslatesItsKeySetLookup()
    {
        // four rows out of the shared settings table; an IN list is trivial until it is not, and this one hangs
        // behind an anonymous page
        string[] keys =
        [
            SystemSettingKeys.PublicSituationLevel, SystemSettingKeys.PublicSituationNote,
            SystemSettingKeys.PublicSituationSince, SystemSettingKeys.PublicSituationPrevious,
        ];

        var sql = _db.SystemSettings
            .AsNoTracking()
            .Where(s => keys.Contains(s.Key))
            .Select(s => new { s.Key, s.Value })
            .ToQueryString();

        Assert.Contains("Schluessel", sql, StringComparison.Ordinal);
        Assert.Contains("GefahrenlageStufe", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void TheReportTrashQuery_TranslatesWithoutTheSoftDeleteFilter()
    {
        var sql = _db.OeffentlicheLageberichte
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(r => r.IsDeleted)
            .OrderByDescending(r => r.DeletedAt)
            .ToQueryString();

        Assert.Contains("IstGeloescht", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void ThePublicLawQuery_TranslatesIncludingItsProjectionIntoARecord()
    {
        // the projection constructs a record inside the query, which is the shape the grouping read path depends on
        var sql = _db.Laws
            .AsNoTracking()
            .Where(l => l.IsPublic)
            .OrderBy(l => l.LawBook).ThenBy(l => l.Paragraph).ThenBy(l => l.Title)
            .Select(l => new { l.LawBook, Entry = new PublicLawEntry(l.Paragraph, l.Title, l.Text, l.Sentence) })
            .ToQueryString();

        Assert.Contains("IstOeffentlich", sql, StringComparison.Ordinal);
        Assert.Contains("ORDER BY", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void TheCapturedCountQuery_TranslatesAndStaysUncapped()
    {
        var sql = _db.OeffentlicheFahndungen
            .AsNoTracking()
            .Where(f => f.Status == PublicWantedStatus.Gefasst && f.CaseNumber != null && f.CapturedAt != null)
            .Select(f => new { CaseNumber = f.CaseNumber!, f.PersonId, f.Kind })
            .ToQueryString();

        Assert.Contains("Aktenzeichen", sql, StringComparison.Ordinal);
        // the point of counting apart from the archive list: this one carries no display limit
        Assert.DoesNotContain("LIMIT", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void ThePublicTipCounts_TranslateTheirSharedPredicates()
    {
        // CountAsync(predicate) compiles to this shape; the predicates come from TipRules rather than being written
        // again in the statistics service, so it is those that have to translate
        var confirmed = _db.Hinweise.AsNoTracking().Where(TipRules.ConfirmedRows).ToQueryString();
        var captures = _db.Hinweise.AsNoTracking().Where(TipRules.CaptureRows).ToQueryString();

        Assert.Contains("Status", confirmed, StringComparison.Ordinal);
        Assert.Contains("Status", captures, StringComparison.Ordinal);
        // confirmed is the wider set, so its WHERE cannot be the narrower one
        Assert.NotEqual(confirmed, captures);
    }

    [Fact]
    public void ThePaidRewardSum_TranslatesWithoutASoftDeleteFilter()
    {
        var sql = _db.HinweisBelohnungen.AsNoTracking().Select(r => r.Amount).ToQueryString();

        Assert.Contains("Betrag", sql, StringComparison.Ordinal);
        // money history is append-only, so there is no filter here that a later change could weaken
        Assert.DoesNotContain("IstGeloescht", sql, StringComparison.Ordinal);
    }

    // ---- the shapes the search hookup and the key figures introduced ----

    /// <summary>The viewer scope the two publication-snapshot providers name their gate with.</summary>
    private static readonly ViewerScope Reader = new(
        MayClassifiedRead: false, MayAllTaskforces: false, MeId: "agent-1", PartnerAgency: null,
        Clearance: ClearanceScope.From(ClaimsPrincipalBuilder.Agent("agent-1").WithRank(Rank.SpecialAgent)));

    [Fact]
    public void TheNoticeProviderJoin_TranslatesAndCarriesTheClassificationGate()
    {
        // the join IS the visibility predicate; an untranslatable form here breaks the global search for everyone
        var sql = (
            from f in _db.OeffentlicheFahndungen.AsNoTracking()
            where f.DisplayName.Contains("x") || (f.ChargeHtml != null && f.ChargeHtml.Contains("x"))
            join p in _db.People.OnlyVisible(_db, Reader) on f.PersonId equals p.Id
            orderby f.PublishedAt descending
            select new { p.Id, p.Name, p.CaseNumber, f.Kind, f.Status, f.DisplayName })
            .Take(50)
            .ToQueryString();

        Assert.Contains("INNER JOIN", sql, StringComparison.Ordinal);
        Assert.Contains("`Freigabe`", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void TheFactionProfileProviderJoin_Translates()
    {
        var sql = (
            from p in _db.OeffentlicheFraktionsprofile.AsNoTracking()
            where p.DisplayName.Contains("x") || (p.DescriptionHtml != null && p.DescriptionHtml.Contains("x"))
            join f in _db.Factions.OnlyVisible(_db, Reader) on p.FactionId equals f.Id
            orderby p.PublishedAt descending
            select new { f.Id, f.Name, f.CaseNumber, p.DisplayName, p.Standing, p.Status })
            .Take(50)
            .ToQueryString();

        Assert.Contains("INNER JOIN", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void TheObjectionProviderRoot_KeepsItsHandWrittenSoftDeleteClause()
    {
        // rooted like the desk: over the query filter, with !IsDeleted written back, so both answer the same set
        var sql = _db.FahndungEinsprueche.IgnoreQueryFilters().AsNoTracking()
            .Where(e => !e.IsDeleted)
            .Where(e => e.CaseNumber.Contains("x") || e.Text.Contains("x"))
            .OrderByDescending(e => e.CreatedAt)
            .Select(e => new { e.Id, e.CaseNumber, e.Text, e.CreatedAt })
            .Take(50)
            .ToQueryString();

        Assert.Contains("IstGeloescht", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void TheTipsOfOneNotice_Translate()
    {
        var sql = _db.Hinweise.AsNoTracking()
            .Where(h => h.WantedId == "f1")
            .OrderByDescending(h => h.Priority).ThenByDescending(h => h.CreatedAt)
            .Select(h => new { h.Id, h.CaseNumber, h.Status, h.CreatedAt, h.Text, h.Priority })
            .Take(50)
            .ToQueryString();

        Assert.Contains("Aktenzeichen", sql, StringComparison.Ordinal);
        // no citizen projection, so no join that could drop the tips of a removed profile
        Assert.DoesNotContain("JOIN", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void TheClosedTipPredicate_Translates()
    {
        var sql = _db.Hinweise.AsNoTracking().Where(TipRules.ClosedRows).ToQueryString();
        var open = _db.Hinweise.AsNoTracking().Where(TipRules.OpenRows).ToQueryString();

        Assert.Contains("Status", sql, StringComparison.Ordinal);
        // decided and open are complements, so their WHERE cannot be the same text
        Assert.NotEqual(open, sql);
    }

    [Fact]
    public void TheAgencyMessagePredicate_Translates()
    {
        var ids = new List<string> { "t1", "t2" };
        var sql = _db.TicketNachrichten.AsNoTracking()
            .Where(TicketRules.AgencyRows)
            .Where(m => ids.Contains(m.TicketId))
            .Select(m => new { m.TicketId, m.Audience, m.AuthorIsCitizen, m.CreatedAt })
            .ToQueryString();

        // the column appears in the SELECT list either way, so the fact worth pinning is that the predicate
        // narrows: an unfiltered read of the same shape produces a different statement
        var unfiltered = _db.TicketNachrichten.AsNoTracking()
            .Where(m => ids.Contains(m.TicketId))
            .Select(m => new { m.TicketId, m.Audience, m.AuthorIsCitizen, m.CreatedAt })
            .ToQueryString();

        Assert.Contains("Zielgruppe", sql, StringComparison.Ordinal);
        Assert.Contains("VonBuerger", sql, StringComparison.Ordinal);
        Assert.NotEqual(unfiltered, sql);
    }

    /// <summary>The handler's thread projection: the edit stamp plus the computed ownership flag.</summary>
    /// <remarks>
    /// Ownership is a boolean the provider has to build in the SELECT list, and the spelled-out null branch exists
    /// so an actor without an id cannot come out as the owner of every system-written row. Both shapes are the ones
    /// the edit button reads, so an untranslatable projection here would blank the whole thread.
    /// </remarks>
    [Fact]
    public void TheHandlerThreadProjection_TranslatesTheEditStampAndTheOwnershipFlag()
    {
        string? me = "a1";

        var tip = _db.HinweisNachrichten.AsNoTracking()
            .Where(m => m.HinweisId == "h1" && m.Audience == TipMessageAudience.Intern)
            .OrderBy(m => m.CreatedAt)
            .Select(m => new TipMessageRow(m.Id, m.Audience, m.Text, m.AuthorIsCitizen,
                m.AuthorAgent!.Codename, m.CreatedAt, m.ModifiedAt,
                me != null && m.CreatedById != null && m.CreatedById == me && !m.IsAutomatic))
            .ToQueryString();

        var ticket = _db.TicketNachrichten.AsNoTracking()
            .Where(m => m.TicketId == "t1" && m.Audience == TicketMessageAudience.Intern)
            .OrderBy(m => m.CreatedAt)
            .Select(m => new TicketMessageRow(m.Id, m.Audience, m.Text, m.AuthorIsCitizen,
                m.AuthorAgent!.Codename, m.CreatedAt, m.ModifiedAt,
                me != null && m.CreatedById != null && m.CreatedById == me && !m.IsAutomatic,
                m.AttachmentFileName != null, m.AttachmentOriginalName))
            .ToQueryString();

        foreach (var sql in new[] { tip, ticket })
        {
            Assert.Contains("GeaendertAm", sql, StringComparison.Ordinal);
            Assert.Contains("ErstelltVonId", sql, StringComparison.Ordinal);
        }
    }

    /// <summary>The same stamp on the way out: the citizen is told a line was rewritten, never by whom.</summary>
    [Fact]
    public void TheCitizenThreadProjection_CarriesTheEditStampAndNoAuthor()
    {
        var tip = _db.HinweisNachrichten.AsNoTracking()
            .Where(m => m.HinweisId == "h1" && m.Audience == TipMessageAudience.Buerger)
            .OrderBy(m => m.CreatedAt)
            .Select(m => new CitizenTipMessage(m.CreatedAt, m.Text, m.AuthorIsCitizen, m.ModifiedAt))
            .ToQueryString();

        var ticket = _db.TicketNachrichten.AsNoTracking()
            .Where(m => m.TicketId == "t1" && m.Audience == TicketMessageAudience.Buerger)
            .OrderBy(m => m.CreatedAt)
            .Select(m => new CitizenTicketMessage(m.CreatedAt, m.Text, m.AuthorIsCitizen, m.ModifiedAt,
                m.AttachmentFileName != null, m.AttachmentOriginalName))
            .ToQueryString();

        foreach (var sql in new[] { tip, ticket })
        {
            Assert.Contains("GeaendertAm", sql, StringComparison.Ordinal);
            Assert.DoesNotContain("AutorAgentId", sql, StringComparison.Ordinal);
        }
    }

    /// <summary>The composite order plus Skip translates; the thread's positions address its attachments.</summary>
    /// <remarks>
    /// Whether the service uses the tie-break is pinned by <c>TicketServiceTests</c>; this is the usual question of
    /// this file, namely whether Pomelo turns the pair into one ORDER BY with a LIMIT/OFFSET rather than pulling
    /// the thread into memory.
    /// </remarks>
    [Fact]
    public void TheCitizenThreadAndItsAttachmentRoute_TranslateTheirCompositeOrder()
    {
        var thread = _db.TicketNachrichten.AsNoTracking()
            .Where(m => m.TicketId == "t1" && m.Audience == TicketMessageAudience.Buerger)
            .OrderBy(m => m.CreatedAt).ThenBy(m => m.Id)
            .Select(m => new CitizenTicketMessage(m.CreatedAt, m.Text, m.AuthorIsCitizen, m.ModifiedAt,
                m.AttachmentFileName != null, m.AttachmentOriginalName))
            .ToQueryString();

        var route = _db.TicketNachrichten.AsNoTracking()
            .Where(m => m.TicketId == "t1" && m.Audience == TicketMessageAudience.Buerger)
            .OrderBy(m => m.CreatedAt).ThenBy(m => m.Id)
            .Skip(1)
            .Select(m => new { m.AttachmentFileName, m.AttachmentContentType, m.AttachmentOriginalName })
            .ToQueryString();

        foreach (var sql in new[] { thread, route })
        {
            var order = sql[sql.LastIndexOf("ORDER BY", StringComparison.Ordinal)..];
            Assert.Contains("ErstelltAm", order, StringComparison.Ordinal);
            Assert.Contains("`Id`", order, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void TheRewardTwoHop_TranslatesToAJoinOntoTheShare()
    {
        // Belohnung -> Anteil -> Ausschreibung, so a payout can be attributed to the notice it closed
        var sql = _db.HinweisBelohnungen.AsNoTracking()
            .Where(r => r.PaidAt >= DateTime.UnixEpoch)
            .Select(r => new
            {
                r.Amount,
                Booked = r.KassenBuchungId != null,
                HandedOver = r.SelfPaidAt != null,
                NoticeId = r.Share!.WantedId,
            })
            .ToQueryString();

        Assert.Contains("JOIN", sql, StringComparison.Ordinal);
        Assert.Contains("Betrag", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void TheRewardedNoticeIds_TranslateWithoutAParameterList()
    {
        // intersected in memory afterwards: a WHERE IN over a year of capture ids is thousands of parameters
        var sql = _db.HinweisBelohnungen.AsNoTracking()
            .Select(r => r.Share!.WantedId)
            .Distinct()
            .ToQueryString();

        Assert.Contains("DISTINCT", sql, StringComparison.Ordinal);
        Assert.DoesNotContain("IN (", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void TheAttentionListQuery_ResolvesItsFilesInASecondQuery()
    {
        // the notices first, then their files over the soft-delete filter — never one compilation, because
        // IgnoreQueryFilters is compilation-scoped and would strip the filter from the notices as well
        var notices = _db.OeffentlicheFahndungen.AsNoTracking()
            .Where(f => f.PublishedAt != null && f.PublishedAt >= DateTime.UnixEpoch && f.CaseNumber != null)
            .Select(f => new { f.PersonId, CaseNumber = f.CaseNumber!, f.DisplayName, f.ViewCount, f.PublishedAt })
            .ToQueryString();

        var ids = new List<string> { "p1" };
        var people = _db.People.IgnoreQueryFilters().AsNoTracking()
            .Where(p => ids.Contains(p.Id))
            .Select(p => new { p.Id, p.SecrecyLevel })
            .ToQueryString();

        Assert.Contains("AufrufZaehler", notices, StringComparison.Ordinal);
        // the notice query keeps its own soft-delete filter; the second one deliberately does not
        Assert.Contains("IstGeloescht", notices, StringComparison.Ordinal);
        Assert.DoesNotContain("IstGeloescht", people, StringComparison.Ordinal);
    }

    [Fact]
    public void Link_kinds_contains_translates()
    {
        IReadOnlyCollection<LinkKind> kinds = [LinkKind.Conflict, LinkKind.Alliance];
        var sql = _db.Links.AsNoTracking()
            .Where(v => (v.SourceType == "Faction" && v.SourceId == "f1") || (v.TargetType == "Faction" && v.TargetId == "f1"))
            .Where(v => kinds.Contains(v.Kind))
            .OrderByDescending(v => v.CreatedAt)
            .ToQueryString();

        Assert.Contains("IN (", sql, StringComparison.Ordinal);
        Assert.Contains("IstGeloescht", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void TheTipLinkPicker_Translates()
    {
        // the excerpt is a conditional Substring in the projection, and SQLite accepts shapes Pomelo rejects.
        // This one runs while an agent types into the link dialog, so an untranslatable query would be a broken
        // dropdown in production against a green test suite
        var sql = _db.Hinweise.AsNoTracking()
            .Where(h => h.CaseNumber.Contains("H-2026") || h.Text.Contains("Hafen"))
            .OrderByDescending(h => h.CreatedAt)
            .Take(20)
            .Select(h => new TipPickRow(h.Id, h.CaseNumber, h.Status, h.Kind, h.CreatedAt,
                h.Text.Length > 160 ? h.Text.Substring(0, 160) : h.Text))
            .ToQueryString();

        Assert.Contains("Aktenzeichen", sql, StringComparison.Ordinal);
        // the soft-delete filter must survive: a deleted tip is no link target
        Assert.Contains("IstGeloescht", sql, StringComparison.Ordinal);
        // and no citizen table is touched at all — the promise is the shape of the query
        Assert.DoesNotContain("BuergerProfile", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void TheTicketLinkPicker_Translates()
    {
        var sql = _db.Tickets.AsNoTracking()
            .Where(t => t.CaseNumber.Contains("T-2026") || t.Subject.Contains("Fahrzeug"))
            .OrderByDescending(t => t.LastActivityAt)
            .Take(20)
            .Select(t => new TicketPickRow(t.Id, t.CaseNumber, t.Subject, t.Status, t.LastActivityAt))
            .ToQueryString();

        Assert.Contains("Betreff", sql, StringComparison.Ordinal);
        Assert.Contains("IstGeloescht", sql, StringComparison.Ordinal);
        Assert.DoesNotContain("BuergerProfile", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void TheTicketsReadableIdsQuery_Translates()
    {
        // the participant half of TicketVisibility: two round trips rather than a subquery, because the link panel
        // asks for a whole page of ids at once
        var ids = new List<string> { "t1", "t2" };
        var existing = _db.Tickets.AsNoTracking()
            .Where(t => ids.Contains(t.Id))
            .Select(t => t.Id)
            .ToQueryString();
        var attached = _db.TicketBeteiligte.AsNoTracking()
            .Where(p => ids.Contains(p.TicketId) && p.AgentId == "me")
            .Select(p => p.TicketId)
            .ToQueryString();

        Assert.Contains("IN (", existing, StringComparison.Ordinal);
        Assert.Contains("IN (", attached, StringComparison.Ordinal);
        // a deleted ticket drops out of the existence half, so it can never resolve as a link
        Assert.Contains("IstGeloescht", existing, StringComparison.Ordinal);
    }

    [Fact]
    public void TheRecordArchivePredicate_Translates()
    {
        // the archive filter rides on an interface property; SQLite accepts the shape, Pomelo must too
        var sql = _db.People.OnlyActive().OrderBy(p => p.Name).Take(5).ToQueryString();

        Assert.Contains("IstArchiviert", sql, StringComparison.Ordinal);
        Assert.Contains("LIMIT", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void ThePartnerRuleArms_Translate()
    {
        // every partner list and point check now carries the rule subqueries; untranslatable means every partner page throws
        var people = _db.People.OnlyPartnerVisible(_db, PartnerAgency.Parlament, "p1").ToQueryString();
        var factions = _db.Factions.OnlyPartnerVisible(_db, PartnerAgency.Parlament, "p1").ToQueryString();
        var laws = _db.Laws.OnlyPartnerVisible(_db, PartnerAgency.Parlament, null).ToQueryString();

        Assert.Contains("PartnerRegelFreigaben", people, StringComparison.Ordinal);
        Assert.Contains("FraktionMitglieder", people, StringComparison.Ordinal);
        Assert.Contains("IstBadfrak", factions, StringComparison.Ordinal);
        Assert.Contains("PartnerRegelFreigaben", laws, StringComparison.Ordinal);
    }

    [Fact]
    public void TheInactivityRadarsLatestTracePerAgent_TranslatesToAGroupedMax()
    {
        // the radar reads both logs this way; a client-side fallback would pull every log row into memory
        var ids = new List<string> { "a1", "a2" };
        var writes = _db.AuditLogs.AsNoTracking()
            .Where(l => l.AgentId != null && ids.Contains(l.AgentId))
            .GroupBy(l => l.AgentId!)
            .Select(g => new { AgentId = g.Key, At = g.Max(l => l.Timestamp) })
            .ToQueryString();
        var reads = _db.AccessLogs.AsNoTracking()
            .Where(l => l.AgentId != null && ids.Contains(l.AgentId))
            .GroupBy(l => l.AgentId!)
            .Select(g => new { AgentId = g.Key, At = g.Max(l => l.Timestamp) })
            .ToQueryString();

        Assert.Contains("GROUP BY", writes, StringComparison.Ordinal);
        Assert.Contains("MAX(", writes, StringComparison.Ordinal);
        Assert.Contains("GROUP BY", reads, StringComparison.Ordinal);
    }

    [Fact]
    public void TheHandoversInformantName_TranslatesItsFallbackSubquery()
    {
        // the handover names an informant by the free text or, failing that, by the linked person record
        var sql = _db.Informants.AsNoTracking()
            .Where(i => i.HandlerId == "a1" && i.Status != InformantStatus.Burned)
            .Select(i => new
            {
                i.Id, i.CaseNumber,
                Name = i.RealName ?? _db.People.Where(p => p.Id == i.PersonId).Select(p => p.Name).FirstOrDefault(),
            })
            .ToQueryString();

        Assert.Contains("COALESCE", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void TheSignatoryCandidates_TranslateWithTheRankFloor()
    {
        // the Board and admins, plus every Section Chief: the home of the chiefs is then resolved in memory
        var sql = _db.Users.AsNoTracking().OnlySelectable()
            .Where(u => u.IsAdmin || (u.Rank != null && u.Rank >= Rank.SectionChief))
            .ToQueryString();

        Assert.Contains("WHERE", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void ThePromotionRequestList_TranslatesBothQueriesItReads()
    {
        List<string> ids = ["a1", "a2"];

        var open = _db.AgentPromotionRequests.AsNoTracking()
            .Where(a => a.Status == PromotionStatus.Requested)
            .OrderBy(a => a.CreatedAt)
            .ToQueryString();
        var targets = _db.Users.AsNoTracking().Where(u => ids.Contains(u.Id)).ToQueryString();

        Assert.Contains("ORDER BY", open, StringComparison.Ordinal);
        Assert.Contains("IN (", targets, StringComparison.Ordinal);
    }

    [Fact]
    public void The_regulation_debt_translates_without_an_apply()
    {
        // MariaDB has no APPLY
        var sql = RegulationDebt.Owed(_db).Where(r => r.AgentId == "a").ToQueryString();

        Assert.Contains("NOT EXISTS", sql, StringComparison.Ordinal);
        Assert.DoesNotContain("APPLY", sql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("LATERAL", sql, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void The_regulation_audience_count_translates()
    {
        // Count would execute
        var sql = RegulationDebt.Audience(_db).Where(r => r.ParagraphId == "p1").ToQueryString();

        Assert.Contains("WHERE", sql, StringComparison.Ordinal);
        // the trashed section drops out through the join's soft-delete filter
        Assert.Contains("JOIN", sql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("APPLY", sql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("LATERAL", sql, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void The_open_paragraphs_with_their_since_translate_without_an_apply()
    {
        // the join the shift list reads; MariaDB has no APPLY
        var sql = RegulationDebt.OpenFor(_db, "a").ToQueryString();

        Assert.Contains("JOIN", sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("NOT EXISTS", sql, StringComparison.Ordinal);
        Assert.DoesNotContain("APPLY", sql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("LATERAL", sql, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void The_regulation_quota_acknowledgment_lookup_translates_without_an_apply()
    {
        // the flat read the quota groups in memory
        var sql = RegulationDebt.AcknowledgmentsOf(_db, "p1").ToQueryString();

        Assert.Contains("WHERE", sql, StringComparison.Ordinal);
        Assert.DoesNotContain("APPLY", sql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("LATERAL", sql, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void The_regulation_search_match_translates_without_an_apply()
    {
        // heading, section title and current wording in one WHERE
        var sql = RegulationService.Matching(_db, _db.RegulationParagraphs, "Funk").ToQueryString();

        Assert.Contains("EXISTS", sql, StringComparison.Ordinal);
        Assert.DoesNotContain("APPLY", sql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("LATERAL", sql, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void The_sap_list_of_a_record_translates()
    {
        var sql = SapGrantService.MembersQuery(_db, nameof(Person), "p1").ToQueryString();

        Assert.Contains("EXISTS", sql, StringComparison.Ordinal);
        Assert.Contains("`SapFreigaben`", sql, StringComparison.Ordinal);
        Assert.DoesNotContain("APPLY", sql, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void The_clearance_grants_of_a_roster_translate()
    {
        var now = new DateTime(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc);
        var lead = new ClearanceGrantAudience(All: false, Rap: true, MeId: "me");

        var sql = ClearanceGrantService.GrantsQuery(_db, ["a1", "a2"], lead, now).ToQueryString();

        Assert.Contains("`Programm` = 2", sql, StringComparison.Ordinal);
        Assert.Contains("`GueltigBis`", sql, StringComparison.Ordinal);
        Assert.DoesNotContain("APPLY", sql, StringComparison.OrdinalIgnoreCase);

        var log = _db.AuditLogs.OnlyReadable(_db, HiddenRecords.Of([], lead)).ToQueryString();
        Assert.Contains("`AgentSicherheitsfreigaben`", log, StringComparison.Ordinal);
        Assert.DoesNotContain("`AgentSicherheitsfreigaben`",
            _db.AuditLogs.OnlyReadable(_db, HiddenRecords.Of([])).ToQueryString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Person_list_page_translates()
    {
        var cutoffs = NOOSE_Website.Services.Lists.RecencyCutoffs.From(
            new RecencySettings(30, 90, false), false, new DateTime(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc));
        var now = new DateTime(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc);
        var scope = new ViewerScope(true, true, "me", null);
        string[] keys = ["aktenzeichen", "name", "aliase", "lebensstatus", "einstufung", "gefaehrdung", "verschluss", "aktualitaet", "zuletzt"];

        foreach (var key in keys)
        {
            var request = new NOOSE_Website.Services.Lists.ListRequest(2, 25,
                [new NOOSE_Website.Services.Lists.ListSort(key, true)], "a%b");
            var q = new NOOSE_Website.Models.Lists.PersonListQuery(request, ArchiveFilter.Active,
                Classification.ReviewCase, RecencyLevel.Stale, NOOSE_Website.Models.People.KeeperFilter.Mine, "me",
                DocumentClassification.Sap);
            var sql = PersonService.ListQuery(_db, q, scope, cutoffs, now).Skip(50).Take(25).ToQueryString();

            Assert.Contains("LIMIT", sql, StringComparison.Ordinal);
            Assert.Contains("ORDER BY", sql, StringComparison.Ordinal);
            Assert.Contains("LIKE", sql, StringComparison.Ordinal);
            var count = PersonService.ListQuery(_db, q, scope, cutoffs, now).GroupBy(_ => 1).Select(g => g.Count()).ToQueryString();
            Assert.Contains("COUNT", count, StringComparison.OrdinalIgnoreCase);

            var projected = PersonService.Project(PersonService.ListQuery(_db, q, scope, cutoffs, now).Skip(50).Take(25)).ToQueryString();
            Assert.Contains("COALESCE", projected, StringComparison.OrdinalIgnoreCase);
        }

        var partner = new ViewerScope(false, false, "pa", PartnerAgency.Parlament);
        var byAlias = new NOOSE_Website.Models.Lists.PersonListQuery(
            new NOOSE_Website.Services.Lists.ListRequest(0, 10, [new NOOSE_Website.Services.Lists.ListSort("aliase", false)], null),
            ArchiveFilter.Only, null, null, NOOSE_Website.Models.People.KeeperFilter.Unkept, null);
        Assert.NotEmpty(PersonService.ListQuery(_db, byAlias, partner, cutoffs, now).ToQueryString());
    }

    [Fact]
    public void Group_list_page_translates()
    {
        var now = new DateTime(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc);
        var cutoffs = NOOSE_Website.Services.Lists.RecencyCutoffs.From(new RecencySettings(30, 90, false), false, now);
        string[] keys = ["aktenzeichen", "name", "kategorie", "mitglieder", "einstufung", "verschluss", "aktualitaet", "zuletzt"];
        var scopes = new[]
        {
            new ViewerScope(true, true, "me", null),
            new ViewerScope(false, false, "pa", PartnerAgency.Parlament),
        };

        foreach (var scope in scopes)
        {
            foreach (var key in keys)
            {
                var request = new NOOSE_Website.Services.Lists.ListRequest(2, 25,
                    [new NOOSE_Website.Services.Lists.ListSort(key, true)], "a%b");
                var q = new NOOSE_Website.Models.Lists.GroupListQuery(request, ArchiveFilter.Active, GroupsKind.Personality,
                    DocumentClassification.Sap);
                var ordered = PersonGroupService.ListQuery(_db, q, scope, cutoffs);
                var page = ordered.Skip(50).Take(25);

                var sql = page.ToQueryString();
                Assert.Contains("LIMIT", sql, StringComparison.Ordinal);
                Assert.Contains("ORDER BY", sql, StringComparison.Ordinal);
                Assert.Contains("LIKE", sql, StringComparison.Ordinal);
                var count = ordered.GroupBy(_ => 1).Select(g => g.Count()).ToQueryString();
                Assert.Contains("COUNT", count, StringComparison.OrdinalIgnoreCase);

                var projected = PersonGroupService.Project(_db, page, scope).ToQueryString();
                Assert.Contains("COALESCE", projected, StringComparison.OrdinalIgnoreCase);
                if (!scope.IsPartner)
                {
                    Assert.Contains("COUNT", projected, StringComparison.OrdinalIgnoreCase);
                }
            }
        }
    }

    [Fact]
    public void Party_list_page_translates()
    {
        var now = new DateTime(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc);
        var cutoffs = NOOSE_Website.Services.Lists.RecencyCutoffs.From(new RecencySettings(30, 90, false), false, now);
        string[] keys = ["aktenzeichen", "name", "mitglieder", "einstufung", "verschluss", "aktualitaet", "zuletzt"];
        var scopes = new[]
        {
            new ViewerScope(true, true, "me", null),
            new ViewerScope(false, false, "pa", PartnerAgency.Parlament),
        };

        foreach (var scope in scopes)
        {
            foreach (var key in keys)
            {
                var request = new NOOSE_Website.Services.Lists.ListRequest(2, 25,
                    [new NOOSE_Website.Services.Lists.ListSort(key, true)], "a%b");
                var q = new NOOSE_Website.Models.Lists.PartyListQuery(request, ArchiveFilter.Active, DocumentClassification.Sap);
                var ordered = PartyService.ListQuery(_db, q, scope, cutoffs);
                var page = ordered.Skip(50).Take(25);

                var sql = page.ToQueryString();
                Assert.Contains("LIMIT", sql, StringComparison.Ordinal);
                Assert.Contains("ORDER BY", sql, StringComparison.Ordinal);
                Assert.Contains("LIKE", sql, StringComparison.Ordinal);

                var count = ordered.GroupBy(_ => 1).Select(g => g.Count()).ToQueryString();
                Assert.Contains("COUNT", count, StringComparison.OrdinalIgnoreCase);

                var projected = PartyService.Project(_db, page, scope).ToQueryString();
                Assert.Contains("COALESCE", projected, StringComparison.OrdinalIgnoreCase);
                if (!scope.IsPartner)
                {
                    Assert.Contains("COUNT", projected, StringComparison.OrdinalIgnoreCase);
                }
            }
        }
    }

    [Fact]
    public void Faction_list_page_translates()
    {
        var now = new DateTime(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc);
        var cutoffs = NOOSE_Website.Services.Lists.RecencyCutoffs.From(new RecencySettings(30, 90, false), false, now);
        string[] keys = ["aktenzeichen", "name", "art", "mitglieder", "einstufung", "gefaehrdung", "verschluss", "aktualitaet", "aeltesterstand"];
        var scopes = new[]
        {
            new ViewerScope(true, true, "me", null),
            new ViewerScope(false, false, "pa", PartnerAgency.Parlament),
        };

        foreach (var scope in scopes)
        {
            foreach (var key in keys)
            {
                var request = new NOOSE_Website.Services.Lists.ListRequest(2, 25,
                    [new NOOSE_Website.Services.Lists.ListSort(key, true)], "a%b");
                var q = new NOOSE_Website.Models.Lists.FactionListQuery(request, ArchiveFilter.Active,
                    Classification.ReviewCase, RecencyLevel.Stale, true, DocumentClassification.Sap);
                var page = FactionService.ListQuery(_db, q, scope, cutoffs).Skip(50).Take(25);

                var sql = page.ToQueryString();
                Assert.Contains("LIMIT", sql, StringComparison.Ordinal);
                Assert.Contains("ORDER BY", sql, StringComparison.Ordinal);
                Assert.Contains("LIKE", sql, StringComparison.Ordinal);
                var count = FactionService.ListQuery(_db, q, scope, cutoffs).GroupBy(_ => 1).Select(g => g.Count()).ToQueryString();
                Assert.Contains("COUNT", count, StringComparison.OrdinalIgnoreCase);

                var projected = FactionService.Project(_db, page, scope).ToQueryString();
                Assert.Contains("COALESCE", projected, StringComparison.OrdinalIgnoreCase);
                if (!scope.IsPartner)
                {
                    Assert.Contains("COUNT", projected, StringComparison.OrdinalIgnoreCase);
                }
            }
        }
    }

    [Fact]
    public void Case_list_page_translates()
    {
        var now = new DateTime(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc);
        var cutoffs = NOOSE_Website.Services.Lists.RecencyCutoffs.From(new RecencySettings(30, 90, false), false, now);
        string[] keys = ["aktenzeichen", "titel", "typ", "status", "einstufung", "verschluss", "aktualitaet", "zuletzt"];
        var scopes = new[]
        {
            new ViewerScope(true, true, "me", null),
            new ViewerScope(false, false, "pa", PartnerAgency.Parlament),
        };

        foreach (var scope in scopes)
        {
            foreach (var key in keys)
            {
                var request = new NOOSE_Website.Services.Lists.ListRequest(2, 25,
                    [new NOOSE_Website.Services.Lists.ListSort(key, true)], "a%b");
                var q = new NOOSE_Website.Models.Lists.CaseListQuery(request, ArchiveFilter.Active, CaseStatus.Open,
                    Classification.ReviewCase, RecencyLevel.Stale, DocumentClassification.Sap);
                var page = CaseService.ListQuery(_db, q, scope, cutoffs).Skip(50).Take(25);

                var sql = page.ToQueryString();
                Assert.Contains("LIMIT", sql, StringComparison.Ordinal);
                Assert.Contains("ORDER BY", sql, StringComparison.Ordinal);
                Assert.Contains("LIKE", sql, StringComparison.Ordinal);
                Assert.Contains("COALESCE", CaseService.Project(page).ToQueryString(), StringComparison.OrdinalIgnoreCase);
                var count = CaseService.ListQuery(_db, q, scope, cutoffs).GroupBy(_ => 1).Select(g => g.Count()).ToQueryString();
                Assert.Contains("COUNT", count, StringComparison.OrdinalIgnoreCase);
            }
        }
    }

    [Fact]
    public void Operation_list_page_translates()
    {
        var now = new DateTime(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc);
        var cutoffs = NOOSE_Website.Services.Lists.RecencyCutoffs.From(new RecencySettings(30, 90, false), false, now);
        string[] keys = ["aktenzeichen", "titel", "agenten", "typ", "status", "beginn", "einstufung", "verschluss", "aktualitaet", "zuletzt", "phase", "datum"];
        var scopes = new[]
        {
            new ViewerScope(true, true, "me", null, MayRealName: true),
            new ViewerScope(true, true, "me", null),
            new ViewerScope(false, false, "pa", PartnerAgency.Parlament),
        };

        foreach (var scope in scopes)
        {
            foreach (var key in keys)
            {
                var request = new NOOSE_Website.Services.Lists.ListRequest(2, 25,
                    [new NOOSE_Website.Services.Lists.ListSort(key, true)], "a%b");
                var q = new NOOSE_Website.Models.Lists.OperationListQuery(request, ArchiveFilter.Active,
                    OperationStatus.Running, Classification.ReviewCase, RecencyLevel.Stale, DocumentClassification.Sap,
                    // partners get nothing
                    NOOSE_Website.Models.Lists.OperationPhase.Open, scope.IsPartner ? null : "me");
                var page = OperationService.ListQuery(_db, q, scope, cutoffs, ["a1"]).Skip(50).Take(25);

                var sql = page.ToQueryString();
                Assert.Contains("LIMIT", sql, StringComparison.Ordinal);
                Assert.Contains("ORDER BY", sql, StringComparison.Ordinal);
                Assert.Contains("LIKE", sql, StringComparison.Ordinal);
                Assert.Contains("COALESCE", OperationService.Project(page).ToQueryString(), StringComparison.OrdinalIgnoreCase);
                var count = OperationService.ListQuery(_db, q, scope, cutoffs, ["a1"]).GroupBy(_ => 1).Select(g => g.Count()).ToQueryString();
                Assert.Contains("COUNT", count, StringComparison.OrdinalIgnoreCase);
                if (!scope.IsPartner)
                {
                    Assert.Contains("OperationAgenten", sql, StringComparison.Ordinal);
                }
            }
        }
    }

    [Fact]
    public void Drug_route_list_page_translates()
    {
        string[] keys = ["bezeichnung", "aktenzeichen", "substanz", "fraktion", "stationen", "einstufung", "verschluss", "zuletzt"];
        var scopes = new[]
        {
            new ViewerScope(true, true, "me", null),
            new ViewerScope(false, false, "pa", PartnerAgency.Parlament),
        };

        foreach (var scope in scopes)
        {
            foreach (var key in keys)
            {
                var request = new NOOSE_Website.Services.Lists.ListRequest(2, 25,
                    [new NOOSE_Website.Services.Lists.ListSort(key, true)], "a%b");
                var q = new NOOSE_Website.Models.Lists.DrugRouteListQuery(request, ArchiveFilter.Active, DocumentClassification.Sap);
                var ordered = DrugRouteService.ListQuery(_db, q, scope, PartnerContent.None);
                var page = ordered.Skip(50).Take(25);

                var sql = page.ToQueryString();
                Assert.Contains("LIMIT", sql, StringComparison.Ordinal);
                Assert.Contains("ORDER BY", sql, StringComparison.Ordinal);
                Assert.Contains("LIKE", sql, StringComparison.Ordinal);
                var count = ordered.GroupBy(_ => 1).Select(g => g.Count()).ToQueryString();
                Assert.Contains("COUNT", count, StringComparison.OrdinalIgnoreCase);

                var projected = DrugRouteService.Project(_db, page, scope, PartnerContent.None).ToQueryString();
                Assert.Contains("COUNT", projected, StringComparison.OrdinalIgnoreCase);
                Assert.Contains("COALESCE", projected, StringComparison.OrdinalIgnoreCase);
                if (scope.IsPartner)
                {
                    Assert.Contains("PartnerFreigaben", projected, StringComparison.Ordinal);
                }
            }
        }
    }

    [Fact]
    public void Activity_list_page_translates()
    {
        string[] keys = ["datum", "titel", "art", "agent"];
        var scopes = new[]
        {
            new ViewerScope(true, true, "me", null),
            new ViewerScope(false, false, "pa", PartnerAgency.Parlament),
        };

        foreach (var scope in scopes)
        {
            foreach (var key in keys)
            {
                var request = new NOOSE_Website.Services.Lists.ListRequest(2, 25,
                    [new NOOSE_Website.Services.Lists.ListSort(key, true)], "a%b");
                var q = new NOOSE_Website.Models.Lists.ActivityListQuery(request, new DateTime(2026, 11, 1), new DateTime(2026, 12, 1), "a1", "Razzia");
                var ordered = AgentActivityService.ListQuery(_db, q, scope);
                var page = ordered.Skip(50).Take(25);

                var sql = page.ToQueryString();
                Assert.Contains("LIMIT", sql, StringComparison.Ordinal);
                Assert.Contains("ORDER BY", sql, StringComparison.Ordinal);
                Assert.Contains("LIKE", sql, StringComparison.Ordinal);
                Assert.Contains("EXISTS", sql, StringComparison.OrdinalIgnoreCase);
                var count = ordered.GroupBy(_ => 1).Select(g => g.Count()).ToQueryString();
                Assert.Contains("COUNT", count, StringComparison.OrdinalIgnoreCase);

                var projected = AgentActivityService.Project(page, _db).ToQueryString();
                Assert.Contains("COALESCE", projected, StringComparison.OrdinalIgnoreCase);
            }
        }
    }

    [Fact]
    public void Activity_org_links_translate_to_a_union()
    {
        foreach (var scope in new[]
        {
            new ViewerScope(true, true, "me", null),
            new ViewerScope(false, false, "pa", PartnerAgency.Parlament),
        })
        {
            var sql = AgentActivityService.OrgLinks(_db, ["a1", "a2"], scope).ToQueryString();
            Assert.Contains("UNION", sql, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("JOIN", sql, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void The_bulk_read_filter_over_notifications_translates()
    {
        // filter only
        var cutoff = new DateTime(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc);
        var sql = _db.Notifications
            .Where(n => n.RecipientId == "a1" && n.Type == NotificationType.Account && n.Href == "/x"
                        && n.ReadAt == null && n.CreatedAt <= cutoff)
            .ToQueryString();

        Assert.Contains("IS NULL", sql, StringComparison.Ordinal);
        Assert.Contains("IstGeloescht", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void The_mark_all_read_filter_translates()
    {
        // filter only
        var sql = _db.Notifications
            .Where(n => n.RecipientId == "a1" && n.ReadAt == null)
            .ToQueryString();

        Assert.Contains("IS NULL", sql, StringComparison.Ordinal);
        Assert.Contains("IstGeloescht", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void Nav_preferences_row_projection_translates()
    {
        var sql = _db.Users.AsNoTracking()
            .Where(a => a.Id == "a1")
            .Select(a => new { a.NavPreferencesJson })
            .ToQueryString();

        Assert.Contains("NavPreferencesJson", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void Partner_allowed_types_inputs_translate()
    {
        var at = new DateTime(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc);
        var shared = PartnerVisibility.ActiveShares(_db, at)
            .Where(s => s.Agency == PartnerAgency.LSPD && (s.PartnerAgentId == null || s.PartnerAgentId == "p1"))
            .Select(s => new { s.EntityType, Individual = s.PartnerAgentId != null, s.ValidUntil })
            .Distinct()
            .ToQueryString();
        var unitShared = PartnerVisibility.ActiveUnitShares(_db, "p1", at)
            .Select(s => new { s.EntityType, s.ValidUntil })
            .Distinct()
            .ToQueryString();
        var unit = PartnerVisibilityPolicyService.UnitOf(_db, "p1").AsNoTracking().Take(1).ToQueryString();

        Assert.Contains("DISTINCT", shared, StringComparison.Ordinal);
        Assert.Contains("DISTINCT", unitShared, StringComparison.Ordinal);
        Assert.Contains("EXISTS", unit, StringComparison.Ordinal);
    }

    [Fact]
    public void Compiled_running_tests_translates()
    {
        var sql = CompiledQueries.RunningTestsSource.Compile()(_db, "a1", new DateTime(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc)).ToQueryString();

        Assert.Contains("JOIN", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void Dashboard_taskforce_counters_translate()
    {
        var cutoff = new DateTime(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc);
        var requested = _db.Taskforces.OnlyVisible(_db, false, "me").OnlyActive()
            .Where(t => t.Status == TaskforceStatus.Requested);
        var stale = _db.Taskforces.OnlyVisible(_db, true, "me").OnlyActive()
            .Where(t => !t.AgingDisabled && (t.ModifiedAt ?? t.CreatedAt) < cutoff);

        Assert.Contains("EXISTS", requested.ToQueryString(), StringComparison.Ordinal);
        Assert.Contains("COALESCE", stale.ToQueryString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Taskforce_chat_messages_after_translates()
    {
        var after = new DateTime(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc);
        var sql = _db.TaskforceMessages.Where(m => m.TaskforceId == "tf" && m.CreatedAt >= after)
            .OrderBy(m => m.CreatedAt).ThenBy(m => m.Id)
            .Take(100)
            .ToQueryString();

        Assert.Contains("`t`.`ErstelltAm` >= @__after_0", sql, StringComparison.Ordinal);
        Assert.Contains("`t`.`TaskforceId` = ", sql, StringComparison.Ordinal);
        Assert.Contains("ORDER BY `t`.`ErstelltAm`, `t`.`Id`", sql, StringComparison.Ordinal);
        Assert.Contains("LIMIT", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void Timeline_window_where_translates()
    {
        var since = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);

        var queries = new[]
        {
            TimelineService.SinceWindow(_db.AuditLogs, since).ToQueryString(),
            TimelineService.SinceWindow(_db.ClassificationHistory, since).ToQueryString(),
            TimelineService.SinceWindow(_db.Comments, since).ToQueryString(),
            TimelineService.SinceWindow(_db.Sources, since).ToQueryString(),
            TimelineService.SinceWindow(_db.Followups, since).ToQueryString(),
            TimelineService.SinceWindow(_db.Links.IgnoreQueryFilters(), since).ToQueryString(),
            TimelineService.SinceWindow(_db.Observations, since).ToQueryString(),
            TimelineService.SinceWindow(_db.PersonRelations, since).ToQueryString(),
            TimelineService.SinceWindow(_db.AgentActivities, since).ToQueryString(),
        };

        Assert.All(queries, sql =>
        {
            Assert.Contains("WHERE", sql, StringComparison.Ordinal);
            Assert.Contains("@__since", sql, StringComparison.Ordinal);
        });
        Assert.Contains(" OR ", queries[4], StringComparison.Ordinal);
        Assert.Contains(" OR ", queries[5], StringComparison.Ordinal);
    }

    [Fact]
    public void Timeline_audit_branches_keep_the_type_index()
    {
        foreach (var type in new[] { "Person", "Faction", "Meeting", "AdministrationWorkspace", "Job" })
        {
            var sql = TimelineService.AuditQuery(_db, type, "r1", selfOnly: false, q => q).ToQueryString();

            // branch per type
            var branches = sql.Split("UNION ALL", StringSplitOptions.None);
            Assert.True(branches.Length > 1, type);
            Assert.DoesNotContain(" OR ", sql, StringComparison.Ordinal);
            Assert.DoesNotContain("UNION", sql.Replace("UNION ALL", ""), StringComparison.Ordinal);
            Assert.All(branches, branch =>
            {
                var where = branch[branch.IndexOf("WHERE", StringComparison.Ordinal)..];
                Assert.Contains("`EntitaetTyp` = '", where, StringComparison.Ordinal);
                Assert.Contains("`EntitaetId`", where, StringComparison.Ordinal);
            });
        }

        // partner: record only
        var self = TimelineService.AuditQuery(_db, "Person", "p1", selfOnly: true, q => q).ToQueryString();
        Assert.DoesNotContain("UNION", self, StringComparison.Ordinal);
    }

    [Fact]
    public void Stale_score_sweep_translates()
    {
        var sql = NOOSE_Website.Infrastructure.Threat.ThreatScoreSweepWorker.StaleScoreIds(_db).ToQueryString();

        Assert.Contains("`Personen`", sql, StringComparison.Ordinal);
        Assert.Contains(" OR ", sql, StringComparison.Ordinal);
        Assert.Contains("IS NOT NULL", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void LinkSuggestion_neighbour_hop_translates()
    {
        // service-sized chunk
        var ids = Enumerable.Range(0, 1200).Select(i => $"a{i}").Chunk(500).First();
        var own = _db.Links
            .Where(v => (v.SourceType == "Person" && v.SourceId == "p1") || (v.TargetType == "Person" && v.TargetId == "p1"))
            .Select(v => new { v.SourceType, v.SourceId, v.TargetType, v.TargetId }).ToQueryString();
        var outgoing = _db.Links
            .Where(v => v.SourceType == "Faction" && ids.Contains(v.SourceId) && v.TargetType == "Person")
            .Select(v => v.TargetId).ToQueryString();
        var incoming = _db.Links
            .Where(v => v.TargetType == "Faction" && ids.Contains(v.TargetId) && v.SourceType == "Person")
            .Select(v => v.SourceId).ToQueryString();

        Assert.Contains(" OR ", own, StringComparison.Ordinal);
        Assert.Contains("IN (", outgoing, StringComparison.Ordinal);
        Assert.Contains("IN (", incoming, StringComparison.Ordinal);
    }

    [Fact]
    public void LinkSuggestion_subsequence_like_translates()
    {
        // literal non-ASCII
        var pattern = LinkSuggestionService.SubsequencePattern("m\u00fcller", literalNonAscii: true);
        var names = _db.People.OnlyActive()
            .Where(p => p.Id != "p1" && EF.Functions.Like(p.Name, pattern, "\\"))
            .Select(p => new { p.Id, p.Name }).ToQueryString();
        var aliases = _db.PersonAliases
            .Where(a => a.PersonId != "p1" && EF.Functions.Like(a.AliasName, pattern, "\\"))
            .Select(a => new { a.Id, a.PersonId, a.AliasName }).ToQueryString();
        var phones = _db.PersonPhones
            .Where(t => t.PersonId != "p1" && EF.Functions.Like(t.Number, LinkSuggestionService.SubsequencePattern("49"), "\\"))
            .Select(t => new { t.PersonId, t.Number }).ToQueryString();

        Assert.All(new[] { names, aliases, phones }, sql =>
        {
            Assert.Contains("LIKE", sql, StringComparison.Ordinal);
            Assert.Contains("ESCAPE", sql, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void Person_head_projection_translates()
    {
        var sql = PersonService.HeadProjection(_db.People.Where(p => p.Id == "p1")).ToQueryString();

        Assert.Contains("`Personen`", sql, StringComparison.Ordinal);
        Assert.DoesNotContain("Beschreibung", sql, StringComparison.Ordinal);
        Assert.DoesNotContain("BedrohungsDetailJson", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void Person_profile_split_query_translates()
    {
        var sql = PersonService.ProfileProjection(_db.People.Where(p => p.Id == "p1")).ToQueryString();

        Assert.Contains("Beschreibung", sql, StringComparison.Ordinal);
        Assert.DoesNotContain("BedrohungsDetailJson", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void Person_profile_child_selects_translate()
    {
        // child selects separately
        var statements = new[]
        {
            _db.PersonVehicles.Where(v => v.PersonId == "p1").Select(PersonService.VehicleSelect).ToQueryString(),
            _db.PersonWeapons.Where(w => w.PersonId == "p1").Select(PersonService.WeaponSelect).ToQueryString(),
            _db.PersonLocations.Where(l => l.PersonId == "p1").Select(PersonService.LocationSelect).ToQueryString(),
        };

        Assert.All(statements, sql => Assert.Contains("'p1'", sql, StringComparison.Ordinal));
    }

    [Fact]
    public void Faction_head_projection_translates()
    {
        var sql = FactionService.HeadProjection(_db.Factions.Where(f => f.Id == "f1")).ToQueryString();

        Assert.Contains("`Fraktionen`", sql, StringComparison.Ordinal);
        Assert.DoesNotContain("Beschreibung", sql, StringComparison.Ordinal);
        Assert.DoesNotContain("BedrohungsDetailJson", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void Faction_body_split_query_translates()
    {
        var sql = FactionService.BodyProjection(_db.Factions.Where(f => f.Id == "f1")).ToQueryString();

        Assert.Contains("Beschreibung", sql, StringComparison.Ordinal);
        Assert.DoesNotContain("BedrohungsDetailJson", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void Group_head_projection_translates()
    {
        var sql = PersonGroupService.HeadProjection(_db.PersonGroups.Where(g => g.Id == "g1")).ToQueryString();

        Assert.Contains("`Personengruppen`", sql, StringComparison.Ordinal);
        Assert.DoesNotContain("Beschreibung", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void Party_head_projection_translates()
    {
        var sql = PartyService.HeadProjection(_db.Parties.Where(p => p.Id == "p1")).ToQueryString();

        Assert.Contains("`Parteien`", sql, StringComparison.Ordinal);
        Assert.DoesNotContain("Beschreibung", sql, StringComparison.Ordinal);
        Assert.DoesNotContain("Bemerkungen", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void Group_body_projection_translates()
    {
        var sql = PersonGroupService.BodyProjection(_db.PersonGroups.Where(g => g.Id == "g1")).ToQueryString();

        Assert.Contains("Beschreibung", sql, StringComparison.Ordinal);
        Assert.DoesNotContain("`Name`", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void Party_body_projection_translates()
    {
        var sql = PartyService.BodyProjection(_db.Parties.Where(p => p.Id == "p1")).ToQueryString();

        Assert.Contains("Bemerkungen", sql, StringComparison.Ordinal);
        Assert.DoesNotContain("`Name`", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void Case_head_projection_translates()
    {
        var sql = CaseService.HeadProjection(_db.Cases.Where(c => c.Id == "c1")).ToQueryString();

        Assert.Contains("`Titel`", sql, StringComparison.Ordinal);
        Assert.DoesNotContain("Beschreibung", sql, StringComparison.Ordinal);
        Assert.DoesNotContain("Zusammenfassung", sql, StringComparison.Ordinal);
        Assert.DoesNotContain("Abschlussvermerk", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void Case_body_projection_translates()
    {
        var sql = CaseService.BodyProjection(_db.Cases.Where(c => c.Id == "c1")).ToQueryString();

        Assert.Contains("Abschlussvermerk", sql, StringComparison.Ordinal);
        Assert.DoesNotContain("`Titel`", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void Operation_head_projection_translates()
    {
        var sql = OperationService.HeadProjection(_db.Operations.Where(o => o.Id == "o1")).ToQueryString();

        Assert.Contains("`Ort`", sql, StringComparison.Ordinal);
        Assert.DoesNotContain("Beweismittel", sql, StringComparison.Ordinal);
        Assert.DoesNotContain("Legitimation", sql, StringComparison.Ordinal);
        Assert.DoesNotContain("`Ablauf`", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void Operation_body_projection_translates()
    {
        var sql = OperationService.BodyProjection(_db.Operations.Where(o => o.Id == "o1")).ToQueryString();

        Assert.Contains("Beweismittel", sql, StringComparison.Ordinal);
        Assert.DoesNotContain("`Ort`", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void DrugRoute_head_projection_translates()
    {
        var sql = DrugRouteService.HeadProjection(_db.DrugRoutes.Where(r => r.Id == "r1")).ToQueryString();

        Assert.Contains("`Bezeichnung`", sql, StringComparison.Ordinal);
        Assert.Contains("`Substanz`", sql, StringComparison.Ordinal);
        Assert.DoesNotContain("Erkenntnisse", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void DrugRoute_list_by_category_translates()
    {
        var request = NOOSE_Website.Models.Lists.DrugRouteListOrders.FirstRequest() with { Search = "geld" };
        var query = DrugRouteService.ListQuery(_db, new NOOSE_Website.Models.Lists.DrugRouteListFilter(Category: "k1").Query(request),
            TestScopes.Junior, PartnerContent.None);

        Assert.Contains("`RoutenKategorien`", query.ToQueryString(), StringComparison.Ordinal);
        Assert.Contains("GROUP BY", DrugRouteCategoryService.CountQuery(_db, TestScopes.Junior).ToQueryString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Decided_applications_with_an_open_case_translate()
        => Assert.Contains("NOT EXISTS", ApplicationCaseClosing.DecidedWithOpenCase(_db).ToQueryString().Replace("NOT (EXISTS", "NOT EXISTS",
            StringComparison.Ordinal), StringComparison.Ordinal);

    [Fact]
    public void DrugRoute_sighting_comparison_translates()
    {
        var sql = NOOSE_Website.Services.Statistics.DrugRouteStatisticsService
            .Query(_db, TestScopes.Junior, new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc)).ToQueryString();

        Assert.Contains("`DrogenroutenSichtungen`", sql, StringComparison.Ordinal);
        Assert.Contains("`IstArchiviert`", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void DrugRoute_body_projection_translates()
    {
        var sql = DrugRouteService.BodyProjection(_db.DrugRoutes.Where(r => r.Id == "r1")).ToQueryString();

        Assert.Contains("Erkenntnisse", sql, StringComparison.Ordinal);
        Assert.DoesNotContain("`Bezeichnung`", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void Taskforce_head_projection_translates()
    {
        var sql = TaskforceService.HeadProjection(_db.Taskforces.Where(t => t.Id == "t1")).ToQueryString();

        Assert.Contains("`Geltungsbereich`", sql, StringComparison.Ordinal);
        Assert.DoesNotContain("`Zweck`", sql, StringComparison.Ordinal);
        Assert.DoesNotContain("Bemerkungen", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void Taskforce_body_projection_translates()
    {
        var sql = TaskforceService.BodyProjection(_db.Taskforces.Where(t => t.Id == "t1")).ToQueryString();

        Assert.Contains("`Zweck`", sql, StringComparison.Ordinal);
        Assert.DoesNotContain("`Geltungsbereich`", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void Compromises_active_filter_translates()
    {
        var sql = AbductionService.ActiveForTarget(_db.AbductionCompromises, "Person", "p1").ToQueryString();

        var where = WhereOf(sql);
        Assert.Matches(@"`\w+`\.`Status` = ", where);
        Assert.Matches(@"`\w+`\.`ZielTyp` = ", where);
        Assert.Contains("ORDER BY", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void Compromises_without_status_filter_has_none_in_where()
    {
        var sql = _db.AbductionCompromises.Include(c => c.Abduction)
            .Where(c => c.TargetType == "Person" && c.TargetId == "p1").ToQueryString();

        Assert.DoesNotMatch(@"`\w+`\.`Status` = ", WhereOf(sql));
    }

    private static string WhereOf(string sql) => sql[sql.IndexOf("WHERE", StringComparison.Ordinal)..];

    private static int Occurrences(string text, string needle)
    {
        var count = 0;
        var at = 0;
        while ((at = text.IndexOf(needle, at, StringComparison.Ordinal)) >= 0)
        {
            count++;
            at += needle.Length;
        }
        return count;
    }

    [Fact]
    public void TheClearanceGate_TranslatesWithTheSapSubquery()
    {
        var scope = ClearanceScope.From(ClaimsPrincipalBuilder.Agent("agent-1").WithRank(Rank.SpecialAgent)
            .WithDepartment(Department.Giu));

        foreach (var sql in new[]
        {
            _db.People.OnlyVisible(_db, scope).ToQueryString(),
            _db.Cases.OnlyVisible(_db, scope).ToQueryString(),
            _db.LibraryFiles.OnlyVisible(_db, scope).ToQueryString(),
            _db.Documents.OnlyVisible(_db, scope).ToQueryString(),
        })
        {
            Assert.Contains("`Freigabe`", sql, StringComparison.Ordinal);
            Assert.Contains("EXISTS", sql, StringComparison.Ordinal);
            Assert.Contains("`SapFreigaben`", sql, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void TheClearanceRecipientFilter_Translates()
    {
        var now = new DateTime(2026, 12, 20, 12, 0, 0, DateTimeKind.Utc);
        foreach (var level in Enum.GetValues<DocumentClassification>())
        {
            var sql = _db.Users.WhoMaySee(_db, nameof(Person), "p1", level, now).Select(a => a.Id).ToQueryString();

            Assert.Contains("SELECT", sql, StringComparison.Ordinal);
        }
        Assert.Contains("`SapFreigaben`",
            _db.Users.WhoMaySee(_db, nameof(Person), "p1", DocumentClassification.Sap, now).ToQueryString(), StringComparison.Ordinal);
        // document layers
        var document = _db.Users.WhoMaySee(_db, nameof(NOOSE_Website.Data.Entities.Common.Document), "d1",
            DocumentClassification.Tru, now).Select(a => a.Id).ToQueryString();
        Assert.Contains("EXISTS", document, StringComparison.Ordinal);
        Assert.Contains("`Abteilung`", document, StringComparison.Ordinal);
    }

    [Fact]
    public void TheClearanceReconcilerLoad_TranslatesForAllNineTypes()
    {
        foreach (var sql in new[]
        {
            ClearanceLegacyReconciler.LoadQuery(_db.People).ToQueryString(),
            ClearanceLegacyReconciler.LoadQuery(_db.Factions).ToQueryString(),
            ClearanceLegacyReconciler.LoadQuery(_db.PersonGroups).ToQueryString(),
            ClearanceLegacyReconciler.LoadQuery(_db.Parties).ToQueryString(),
            ClearanceLegacyReconciler.LoadQuery(_db.Operations).ToQueryString(),
            ClearanceLegacyReconciler.LoadQuery(_db.Cases).ToQueryString(),
            ClearanceLegacyReconciler.LoadQuery(_db.DrugRoutes).ToQueryString(),
            ClearanceLegacyReconciler.LoadQuery(_db.Documents).ToQueryString(),
            ClearanceLegacyReconciler.LoadQuery(_db.LibraryFiles).ToQueryString(),
        })
        {
            Assert.Contains("`IstVerschlusssacheTRU`", sql, StringComparison.Ordinal);
            Assert.Contains("`IstVerschlusssacheHRB`", sql, StringComparison.Ordinal);
            Assert.Contains("`Freigabe`", sql, StringComparison.Ordinal);
            // trashed rows included
            Assert.DoesNotContain("`IstGeloescht`", sql, StringComparison.Ordinal);
        }
    }

    /// <summary>A hidden list with rows of the given types, as the database would return them.</summary>
    private static HiddenRecords Hidden(params string[] types)
        => HiddenRecords.Of(types.SelectMany(type => new[] { "hidden-1", "hidden-2" }
            .Select(id => new HiddenRecords.Reference { Type = type, Id = $"{type}-{id}" })));

    [Fact]
    public void TheHiddenList_TranslatesAsOneUnion()
    {
        var scope = ViewerScope.From(ClaimsPrincipalBuilder.Agent("agent-1").WithRank(Rank.DeputySectionChief)
            .WithDepartment(Department.Giu).Build());

        var sql = LogVisibility.HiddenQuery(_db, scope).ToQueryString();

        Assert.Equal(12, Occurrences(sql, "UNION ALL"));
        Assert.Contains("`SapFreigaben`", sql, StringComparison.Ordinal);
        Assert.Contains("`Freigabe`", sql, StringComparison.Ordinal);
        Assert.InRange(Occurrences(sql, "SELECT"), 13, 90);
    }

    [Fact]
    public void TheLogGate_StaysSmallAndWritesTheHiddenIdsOut()
    {
        var everything = Hidden(nameof(Person), "Faction", "PersonGroup", "Party", "DrugRoute", "Operation", "Case", "LibraryFile",
            "Document", "Warrant", "Informant", "EvidenceEntry", "AgentAbduction");

        foreach (var sql in new[]
        {
            _db.AuditLogs.OnlyReadable(_db, everything).OrderByDescending(a => a.Timestamp).Take(50).ToQueryString(),
            _db.AccessLogs.OnlyReadable(_db, everything).OrderByDescending(a => a.Timestamp).Take(50).ToQueryString(),
            _db.AuditLogs.OnlyReadableHistory(_db, everything).ToQueryString(),
        })
        {
            Assert.Contains("'Person-hidden-1'", sql, StringComparison.Ordinal);
            Assert.DoesNotContain("JSON_TABLE", sql, StringComparison.Ordinal);
            // rule ran first
            Assert.DoesNotContain("`Freigabe`", sql, StringComparison.Ordinal);
            Assert.InRange(Occurrences(sql, "SELECT"), 1, 125);
        }
        // type:id export rows
        Assert.Contains("SUBSTRING", _db.AccessLogs.OnlyReadable(_db, everything).ToQueryString(), StringComparison.Ordinal);

        // shorter statement
        Assert.InRange(Occurrences(_db.AuditLogs.OnlyReadable(_db, Hidden()).ToQueryString(), "SELECT"), 1, 80);
        Assert.Equal(1, Occurrences(_db.AuditLogs.OnlyReadable(_db, HiddenRecords.None).ToQueryString(), "SELECT"));
    }

    [Fact]
    public void TheReadableIds_TranslateForEveryTypeAndKeepTheTrash()
    {
        var scope = ViewerScope.From(ClaimsPrincipalBuilder.Agent("agent-1").WithRank(Rank.SpecialAgent).Build());
        var ids = new List<string> { "a", "b" };

        foreach (var type in new[]
        {
            nameof(Person), "Faction", "PersonGroup", "Party", "DrugRoute", "Operation", "Case", "LibraryFile", "Document",
            nameof(PersonDoc), nameof(Observation), "Warrant", "Informant", "EvidenceEntry", "AgentAbduction",
        })
        {
            Assert.True(LogVisibility.IsParent(type));
            var sql = LogVisibility.ReadableIds(_db, type, scope)!.Where(id => ids.Contains(id)).ToQueryString();

            Assert.Contains("`SapFreigaben`", sql, StringComparison.Ordinal);
        }
        Assert.DoesNotContain("`IstGeloescht`",
            LogVisibility.ReadableIds(_db, nameof(Person), scope)!.ToQueryString(), StringComparison.Ordinal);
        Assert.Null(LogVisibility.ReadableIds(_db, "Taskforce", scope));
        Assert.False(LogVisibility.IsParent("Taskforce"));
    }

    [Fact]
    public void ChildrenOfAPerson_TranslateThroughTheRecordGate()
    {
        var scope = ViewerScope.From(ClaimsPrincipalBuilder.Agent("agent-1").WithRank(Rank.SpecialAgent).Build());
        var visible = _db.People.OnlyVisible(_db, scope).Select(p => p.Id);

        foreach (var sql in new[]
        {
            _db.Observations.Include(o => o.Person).Where(o => o.Person != null && visible.Contains(o.PersonId)).ToQueryString(),
            _db.PersonDocs.Join(_db.People.OnlyVisible(_db, scope), d => d.PersonId, p => p.Id, (d, p) => new { d.Id, p.Name }).ToQueryString(),
            _db.People.IgnoreQueryFilters().Where(p => p.IsDeleted).OnlyVisible(_db, scope).OrderByDescending(p => p.DeletedAt).ToQueryString(),
        })
        {
            Assert.Contains("`SapFreigaben`", sql, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void CountsOverReferences_DropTheHiddenRecordsWithoutAskingTheRule()
    {
        var hidden = Hidden(nameof(Person), "Faction", "Document");

        foreach (var sql in new[]
        {
            _db.TagMappings.WithoutHidden(_db, hidden, z => z.EntityType, z => z.EntityId)
                .GroupBy(z => z.TagId).Select(g => new { g.Key, Count = g.Count() }).ToQueryString(),
            _db.Links.WithoutHidden(_db, hidden).GroupBy(l => new { l.SourceType, l.TargetType })
                .Select(g => new { g.Key.SourceType, g.Key.TargetType, Count = g.Count() }).ToQueryString(),
            _db.Followups.WithoutHidden(_db, hidden, w => w.EntityType, w => w.EntityId).Where(w => w.Done).ToQueryString(),
            _db.ClassificationHistory.WithoutHidden(_db, hidden, h => h.EntityType, h => h.EntityId).ToQueryString(),
        })
        {
            Assert.Contains("'Person-hidden-1'", sql, StringComparison.Ordinal);
            Assert.Contains("`PersonId` IN", sql, StringComparison.Ordinal);
            Assert.DoesNotContain("`Freigabe`", sql, StringComparison.Ordinal);
            Assert.DoesNotContain("JSON_TABLE", sql, StringComparison.Ordinal);
            Assert.InRange(Occurrences(sql, "SELECT"), 1, 8);
        }
        // no counted trash
        Assert.Contains("`IstGeloescht`", _db.Links.WithoutHidden(_db, hidden).ToQueryString(), StringComparison.Ordinal);
        Assert.Contains("`IstGeloescht`",
            _db.Followups.WithoutHidden(_db, hidden, w => w.EntityType, w => w.EntityId).ToQueryString(), StringComparison.Ordinal);
        Assert.Equal(1, Occurrences(_db.TagMappings.WithoutHidden(_db, HiddenRecords.None, z => z.EntityType, z => z.EntityId)
            .ToQueryString(), "SELECT"));
    }

    [Fact]
    public void CountsThroughAVisibleRecord_Translate()
    {
        var scope = ViewerScope.From(ClaimsPrincipalBuilder.Agent("agent-1").WithRank(Rank.SpecialAgent).Build());
        var people = _db.People.OnlyVisible(_db, scope.Clearance).Select(p => p.Id);
        var readable = _db.People.IgnoreQueryFilters().OnlyVisible(_db, scope.Clearance).Select(p => p.Id);

        foreach (var sql in new[]
        {
            _db.PersonDocs.Where(d => people.Contains(d.PersonId)).GroupBy(d => d.Outcome)
                .Select(g => new { g.Key, Count = g.Count() }).ToQueryString(),
            _db.FactionMembers.Where(m => m.FactionId == "f" && people.Contains(m.PersonId)).Select(m => m.PersonId).Distinct().ToQueryString(),
            _db.PersonRelations.Where(r => people.Contains(r.PersonAId) && people.Contains(r.PersonBId))
                .GroupBy(r => r.Type).Select(g => new { g.Key, Count = g.Count() }).ToQueryString(),
            // trash included
            _db.People.IgnoreQueryFilters().Where(p => !readable.Contains(p.Id)).Select(p => new { p.Name, p.CaseNumber }).ToQueryString(),
            _db.People.OnlyActive().OnlyVisible(_db, scope.Clearance).OnlyRestricted().ToQueryString(),
        })
        {
            Assert.Contains("`SapFreigaben`", sql, StringComparison.Ordinal);
            Assert.Contains("`Freigabe`", sql, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void WhatLeavesTheHouse_TranslatesThroughTheLevel()
    {
        var outside = default(ClearanceScope);
        var ids = new List<string> { "a", "b" };
        var open = _db.People.OnlyUnrestricted().Select(p => p.Id);

        foreach (var sql in new[]
        {
            _db.People.OnlyPartnerVisible(_db, PartnerAgency.LSPD, "partner").ToQueryString(),
            _db.Documents.OnlyPartnerVisible(_db, PartnerAgency.LSPD, "partner").ToQueryString(),
            PartnerVisibility.ActiveShares(_db).Where(s => s.EntityType == nameof(Person) && open.Contains(s.EntityId)).ToQueryString(),
            PublicNoticeNames.Closed(_db, outside).Where(f => ids.Contains(f.Id)).Select(f => f.Id).ToQueryString(),
            InvestigationAccess.ClosedSuspects(_db, outside).Where(e => ids.Contains(e.InvestigationId)).ToQueryString(),
            _db.People.OnlyActive().OnlyChannelSafe().Where(p => p.IsWanted || p.ThreatScore != null).ToQueryString(),
        })
        {
            Assert.Contains("`Freigabe`", sql, StringComparison.Ordinal);
        }
        // trash included
        Assert.DoesNotContain("`IstGeloescht`",
            PublicNoticeNames.Closed(_db, outside).Select(f => f.Id).ToQueryString(), StringComparison.Ordinal);
    }

    [Fact]
    public void TheRecipientsOfANotice_Translate()
    {
        var ids = new List<string> { "a", "b" };
        var quiet = new List<string> { "a" };
        var accounts = RecipientScopes.Accounts(_db, ids).ToQueryString();

        Assert.Contains("`Abteilung`", accounts, StringComparison.Ordinal);
        // nothing personal
        Assert.DoesNotContain("`Klarname`", accounts, StringComparison.Ordinal);
        Assert.DoesNotContain("JSON_TABLE", accounts, StringComparison.Ordinal);
        Assert.NotEmpty(_db.Notifications
            .Where(n => ids.Contains(n.RecipientId) && n.Type == NotificationType.RecordModified && n.Href == "/personen/p"
                && (n.ReadAt == null || quiet.Contains(n.RecipientId)))
            .ToQueryString());
        Assert.Contains("LIKE", PublicNoticeNames.QuotingInTheBody(_db, ids).Select(m => m.Id).ToQueryString(), StringComparison.Ordinal);
    }

    [Fact]
    public void TheEvidenceProtocolQueries_Translate()
    {
        var holders = OperationEvidenceService.HoldersQuery(_db, "A_1", TestScopes.Junior.Clearance).ToQueryString();
        Assert.Contains("LIKE", holders, StringComparison.Ordinal);
        Assert.Contains("ESCAPE", holders, StringComparison.Ordinal);
        Assert.Contains("`Freigabe`", holders, StringComparison.Ordinal);

        var operations = _db.Operations.Where(o => !o.IsDeleted).OnlyVisible(_db, TestScopes.Junior).Select(o => o.Id);
        Assert.Contains("`Freigabe`", _db.OperationEvidenceProtocols.IgnoreQueryFilters().Include(p => p.Operation)
            .Where(p => p.IsDeleted && operations.Contains(p.OperationId)).ToQueryString(), StringComparison.Ordinal);
        // hidden behind protocol
        Assert.Contains("`IstGeloescht`", _db.OperationEvidenceLines.Where(l => l.Protocol!.OperationId == "op")
            .Select(l => l.Name).ToQueryString(), StringComparison.Ordinal);
    }

    [Fact]
    public void TheRecordsBehindAnEntry_TranslateForEveryEntryType()
    {
        foreach (var (type, owners) in ChildRecords.ByType)
        {
            Assert.True(owners(_db, "x").ToQueryString().Contains("WHERE", StringComparison.Ordinal), type);
        }
    }
}
