using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.Gamification;
using NOOSE_Website.Data.Entities.Investigations;
using NOOSE_Website.Data.Entities.Operations;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Infrastructure.Audit;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;
using NOOSE_Website.Tests.Infrastructure;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Integration tests for <see cref="GamificationService"/> (stats, badges, leaderboard, sweep).</summary>
public sealed class GamificationServiceTests
{
    private static GamificationService Svc(SqliteTestContext ctx) => new(ctx.Factory, new MemoryCache(new MemoryCacheOptions()));

    private static AuditLog CaseStatusChange(string agentId, string changesJson, string entityType = "Case", string? entityId = null)
        => new()
        {
            Timestamp = DateTime.UtcNow,
            EntityType = entityType,
            EntityId = entityId ?? Guid.NewGuid().ToString(),
            Action = AuditAction.Modified,
            AgentId = agentId,
            AgentName = agentId,
            ChangesJson = changesJson,
        };

    [Fact]
    public async Task GetStats_CountsContributions_ExcludesSoftDeletedAndOtherAgents()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.People.Add(Seed.Person(id: "p1", configure: p => p.CreatedById = "a1"));
            db.People.Add(Seed.Person(id: "p2", configure: p => p.CreatedById = "a1"));
            db.Factions.Add(Seed.Faction(id: "f1", configure: f => f.CreatedById = "a1"));
            db.People.Add(Seed.Person(id: "pDel", configure: p => { p.CreatedById = "a1"; p.IsDeleted = true; }));
            db.People.Add(Seed.Person(id: "pOther", configure: p => p.CreatedById = "a2"));
            db.Observations.Add(new Observation { PersonId = "p1", ObservingAgentId = "a1", Start = DateTime.UtcNow, CreatedById = "a1" });
            db.ClassificationHistory.Add(new ClassificationHistory
            {
                EntityType = nameof(Person), EntityId = "p1", Value = Classification.SuspicionCase, AgentId = "a1", Timestamp = DateTime.UtcNow,
            });
            db.SaveChanges();
        }

        var stats = await Svc(ctx).GetStatsAsync("a1");

        Assert.Equal(3, stats.Records); // 2 people + 1 faction; soft-deleted and a2's record excluded
        Assert.Equal(1, stats.Observations);
        Assert.Equal(1, stats.Classifications);
    }

    [Fact]
    public async Task GetStats_CountsSolvedCases_DistinctExistingCompletedOnly()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.Cases.Add(Seed.Case(id: "cSolved"));
            db.Cases.Add(Seed.Case(id: "cReopened"));
            db.Cases.Add(Seed.Case(id: "cDeleted", configure: c => c.IsDeleted = true));
            db.AuditLogs.Add(CaseStatusChange("a1", "{\"Status\":[1,3]}", entityId: "cSolved"));         // -> Completed: counts
            db.AuditLogs.Add(CaseStatusChange("a1", "{\"Status\":[1,3]}", entityId: "cReopened"));       // completed
            db.AuditLogs.Add(CaseStatusChange("a1", "{\"Status\":[3,1]}", entityId: "cReopened"));       // reopened: ignored
            db.AuditLogs.Add(CaseStatusChange("a1", "{\"Status\":[1,3]}", entityId: "cReopened"));       // re-completed: same case, dedup
            db.AuditLogs.Add(CaseStatusChange("a1", "{\"Status\":[1,3]}", entityId: "cDeleted"));        // completed but soft-deleted: excluded
            db.AuditLogs.Add(CaseStatusChange("a1", "{\"Status\":[0,1]}", entityId: "cSolved"));         // -> InProcessing: no
            db.AuditLogs.Add(CaseStatusChange("a1", "{\"Titel\":[\"a\",\"b\"]}", entityId: "cSolved"));  // no Status field: no
            db.AuditLogs.Add(CaseStatusChange("a1", "{\"Status\":[1,3]}", entityType: "Person", entityId: "cSolved")); // wrong type: no
            db.SaveChanges();
        }

        var stats = await Svc(ctx).GetStatsAsync("a1");

        Assert.Equal(2, stats.SolvedCases); // cSolved + cReopened counted once each; re-completion deduped, deleted excluded
    }

    [Fact]
    public async Task Sweep_AwardsEarnedBadges_AndIsIdempotent()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.Users.Add(Seed.Agent("a1"));
            db.People.Add(Seed.Person(id: "p1", configure: p => p.CreatedById = "a1"));
            db.SaveChanges();
        }
        var svc = Svc(ctx);

        var first = await svc.SweepAsync();
        var second = await svc.SweepAsync();

        Assert.Equal(1, first);  // erste-akte
        Assert.Equal(0, second); // idempotent
        using var check = ctx.NewContext();
        Assert.Equal(1, await check.AgentBadges.CountAsync(b => b.AgentId == "a1"));
        Assert.Equal("erste-akte", (await check.AgentBadges.SingleAsync(b => b.AgentId == "a1")).BadgeKey);
    }

    [Fact]
    public async Task Sweep_SkipsDeletedAccounts_AndStillAwardsTheRest()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.Users.Add(Seed.Agent("a1"));
            db.People.Add(Seed.Person(id: "p1", configure: p => p.CreatedById = "a1"));
            db.People.Add(Seed.Person(id: "p2", configure: p => p.CreatedById = "deleted"));
            db.SaveChanges();
        }

        var added = await Svc(ctx).SweepAsync();

        Assert.Equal(1, added);
        using var check = ctx.NewContext();
        Assert.Equal("a1", (await check.AgentBadges.SingleAsync()).AgentId);
    }

    [Fact]
    public async Task Sweep_AwardsMultipleTiers_WhenThresholdsMet()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.Users.Add(Seed.Agent("a1"));
            for (var i = 0; i < 25; i++)
            {
                db.People.Add(Seed.Person(id: $"p{i}", configure: p => p.CreatedById = "a1"));
            }
            db.SaveChanges();
        }

        await Svc(ctx).SweepAsync();

        using var check = ctx.NewContext();
        var keys = await check.AgentBadges.Where(b => b.AgentId == "a1").Select(b => b.BadgeKey).ToListAsync();
        Assert.Contains("erste-akte", keys);
        Assert.Contains("aktenfuchs", keys);
    }

    [Fact]
    public async Task GetBadges_ResolvesCatalog_SkipsUnknownKeys()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.AgentBadges.Add(new AgentBadge { AgentId = "a1", BadgeKey = "erste-akte", AwardedAt = DateTime.UtcNow });
            db.AgentBadges.Add(new AgentBadge { AgentId = "a1", BadgeKey = "bogus-removed-badge", AwardedAt = DateTime.UtcNow });
            db.SaveChanges();
        }

        var badges = await Svc(ctx).GetBadgesAsync("a1");

        Assert.Single(badges);
        Assert.Equal("Erste Akte", badges[0].Label);
    }

    [Fact]
    public async Task GetLeaderboard_RanksByPoints_ExcludesInactivePartnerAndZeroActivity()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.Users.Add(Seed.Agent("a1", rank: Rank.SpecialAgent));
            db.Users.Add(Seed.Agent("a2", rank: Rank.SpecialAgent));
            db.Users.Add(Seed.Agent("a3", rank: Rank.SpecialAgent, status: AgentStatus.Pending)); // inactive -> excluded
            db.Users.Add(Seed.Agent("a4", rank: Rank.SpecialAgent));                              // active but no activity -> excluded
            db.Cases.Add(Seed.Case(id: "c1", configure: c => c.CreatedById = "a1"));
            db.Cases.Add(Seed.Case(id: "c2", configure: c => c.CreatedById = "a1"));
            db.People.Add(Seed.Person(id: "p1", configure: p => p.CreatedById = "a2"));
            db.People.Add(Seed.Person(id: "p2", configure: p => p.CreatedById = "a3"));
            db.SaveChanges();
        }

        var rows = (await Svc(ctx).GetLeaderboardAsync(GamificationPeriod.AllTime)).Ranked;

        Assert.Equal(2, rows.Count);
        Assert.Equal("a1", rows[0].AgentId);
        Assert.Equal(1, rows[0].Position);
        Assert.True(rows[0].Points > rows[1].Points);
        Assert.Equal("a2", rows[1].AgentId);
        Assert.DoesNotContain(rows, r => r.AgentId is "a3" or "a4");
    }

    [Fact]
    public async Task GetLeaderboard_ExcludesTeamLeads()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.Users.Add(Seed.Agent("a1", rank: Rank.SpecialAgent));
            db.Users.Add(Seed.Agent("tl", configure: a => a.IsTeamLead = true));
            db.Users.Add(Seed.Agent("tl-adm", configure: a => { a.IsTeamLead = true; a.IsAdmin = true; }));
            db.Users.Add(Seed.Agent("partner", configure: a => a.PartnerAgency = PartnerAgency.LSPD));
            // scoring rows for everyone, so a zero-points filter cannot mask the exclusion
            db.Cases.Add(Seed.Case(id: "c1", configure: c => c.CreatedById = "a1"));
            db.Cases.Add(Seed.Case(id: "c2", configure: c => c.CreatedById = "tl"));
            db.Cases.Add(Seed.Case(id: "c3", configure: c => c.CreatedById = "tl-adm"));
            db.Cases.Add(Seed.Case(id: "c4", configure: c => c.CreatedById = "partner"));
            db.SaveChanges();
        }

        var board = await Svc(ctx).GetLeaderboardAsync(GamificationPeriod.AllTime);

        Assert.Equal("a1", Assert.Single(board.Ranked).AgentId);
        // the leadership slice must not become a back door: those three are leadership-ranked by default
        Assert.Empty(board.OutOfCompetition);
    }

    [Fact]
    public async Task GetLeaderboard_Period_ExcludesRecordsOutsideWindow()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.Users.Add(Seed.Agent("a1", rank: Rank.SpecialAgent));
            db.People.Add(Seed.Person(id: "old", configure: p => { p.CreatedById = "a1"; p.CreatedAt = DateTime.UtcNow.AddDays(-60); }));
            db.People.Add(Seed.Person(id: "new", configure: p => { p.CreatedById = "a1"; p.CreatedAt = DateTime.UtcNow.AddDays(-3); }));
            db.SaveChanges();
        }
        var svc = Svc(ctx);

        var week = await svc.GetLeaderboardAsync(GamificationPeriod.Week);
        var all = await svc.GetLeaderboardAsync(GamificationPeriod.AllTime);

        Assert.Equal(1, week.Ranked[0].Records);
        Assert.Equal(2, all.Ranked[0].Records);
    }

    [Fact]
    public async Task GetLeaderboard_SurfacesClassificationAndObservationColumns()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.Users.Add(Seed.Agent("a1", rank: Rank.SpecialAgent));
            db.Observations.Add(new Observation { PersonId = "p1", ObservingAgentId = "a1", Start = DateTime.UtcNow, CreatedById = "a1" });
            db.ClassificationHistory.Add(new ClassificationHistory
            {
                EntityType = nameof(Person), EntityId = "p1", Value = Classification.SuspicionCase, AgentId = "a1", Timestamp = DateTime.UtcNow,
            });
            db.SaveChanges();
        }

        var rows = (await Svc(ctx).GetLeaderboardAsync(GamificationPeriod.AllTime)).Ranked;

        var a1 = Assert.Single(rows);
        Assert.Equal(1, a1.Classifications);
        Assert.Equal(1, a1.Observations);
        Assert.Equal(6, a1.Points); // three each
    }

    [Fact]
    public async Task Points_IgnoreAutomaticColleagueLinks()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.Users.Add(Seed.Agent("a1", rank: Rank.SpecialAgent));
            // spawned colleague links
            for (var i = 0; i < 20; i++)
            {
                db.Links.Add(new Link
                {
                    SourceType = nameof(Person), SourceId = "p0", TargetType = nameof(Person), TargetId = $"p{i + 1}",
                    Automatic = true, CreatedById = "a1", CreatedAt = DateTime.UtcNow,
                });
            }
            db.Links.Add(new Link
            {
                SourceType = nameof(Person), SourceId = "p0", TargetType = nameof(Person), TargetId = "p99",
                CreatedById = "a1", CreatedAt = DateTime.UtcNow,
            });
            db.SaveChanges();
        }

        var stats = await Svc(ctx).GetStatsAsync("a1");

        Assert.Equal(1, stats.Links);
        Assert.Equal(1, stats.Points);
    }

    [Fact]
    public async Task Points_RewardLongTextsOverShortOnes()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.Operations.Add(new Operation
            {
                CaseNumber = "FIB-O-2026-0001", Title = "Kurz", Remarks = "ok", CreatedById = "short", CreatedAt = DateTime.UtcNow,
            });
            db.Operations.Add(new Operation
            {
                CaseNumber = "FIB-O-2026-0002", Title = "Lang", Expiry = new string('x', 2500), CreatedById = "long",
                CreatedAt = DateTime.UtcNow,
            });
            db.SaveChanges();
        }
        var svc = Svc(ctx);

        var brief = await svc.GetStatsAsync("short");
        var detailed = await svc.GetStatsAsync("long");

        Assert.Equal(10, brief.Points);
        Assert.Equal(0, brief.TextPoints);
        Assert.Equal(20, detailed.Points); // plus ten
        Assert.Equal(10, detailed.TextPoints);
    }

    [Fact]
    public async Task Points_ImportedDocumentEarnsNoTextBonus()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.Documents.Add(new Document
            {
                Title = "Import", ContentHtml = new string('x', 5000), ImportedHtml = "<p>x</p>", CreatedById = "a1",
                CreatedAt = DateTime.UtcNow,
            });
            db.SaveChanges();
        }

        var stats = await Svc(ctx).GetStatsAsync("a1");

        Assert.Equal(1, stats.Reports);
        Assert.Equal(4, stats.Points);
    }

    [Fact]
    public async Task Points_EmbeddedImageIsNoText()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.Documents.Add(new Document
            {
                Title = "Bild", ContentHtml = "<p><img src=\"data:image/png;base64," + new string('A', 50_000) + "\"></p>",
                CreatedById = "a1", CreatedAt = DateTime.UtcNow,
            });
            db.SaveChanges();
        }

        var stats = await Svc(ctx).GetStatsAsync("a1");

        Assert.Equal(4, stats.Points);
        Assert.Equal(0, stats.TextPoints);
    }

    private static AuditLog Edit(string agentId, string operationId, string? before, string? after, DateTime at) => new()
    {
        Timestamp = at, AgentId = agentId, EntityType = nameof(Operation), EntityId = operationId, Action = AuditAction.Modified,
        ChangesJson = JsonSerializer.Serialize(new Dictionary<string, object?[]> { [nameof(Operation.Expiry)] = [before, after] }),
    };

    [Fact]
    public async Task Points_EditorGetsTheTextTheyAdded()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.Operations.Add(new Operation
            {
                Id = "o1", CaseNumber = "FIB-O-2026-0001", Title = "Op", Expiry = new string('x', 2500), CreatedById = "author",
                CreatedAt = DateTime.UtcNow.AddHours(-2),
            });
            db.AuditLogs.Add(Edit("editor", "o1", new string('x', 100), new string('x', 2500), DateTime.UtcNow.AddHours(-1)));
            db.SaveChanges();
        }
        var svc = Svc(ctx);

        var author = await svc.GetStatsAsync("author");
        var editor = await svc.GetStatsAsync("editor");
        var points = await svc.GetPointsAsync(3650);

        Assert.Equal((12, 2), (author.Points, author.TextPoints));
        Assert.Equal((8, 8), (editor.Points, editor.TextPoints));
        Assert.Equal(0, editor.Records);
        Assert.Equal(8, points["editor"]);
        Assert.Equal(12, points["author"]);
    }

    [Fact]
    public async Task Points_DeletingAndRewritingEarnsNothingNew()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.Operations.Add(new Operation
            {
                Id = "o1", CaseNumber = "FIB-O-2026-0001", Title = "Op", Expiry = new string('x', 2500), CreatedById = "author",
                CreatedAt = DateTime.UtcNow.AddHours(-3),
            });
            db.AuditLogs.Add(Edit("wiper", "o1", new string('x', 2500), "", DateTime.UtcNow.AddHours(-2)));
            db.AuditLogs.Add(Edit("rewriter", "o1", "", new string('x', 2500), DateTime.UtcNow.AddHours(-1)));
            db.SaveChanges();
        }

        var points = await Svc(ctx).GetPointsAsync(3650);

        Assert.Equal(20, points["author"]);
        Assert.False(points.ContainsKey("wiper"));
        Assert.False(points.ContainsKey("rewriter"));
    }

    [Fact]
    public async Task Points_EditCountsInTheWeekItWasWritten()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.Operations.Add(new Operation
            {
                Id = "o1", CaseNumber = "FIB-O-2026-0001", Title = "Op", Expiry = new string('x', 2500), CreatedById = "author",
                CreatedAt = DateTime.UtcNow.AddDays(-60),
            });
            db.AuditLogs.Add(Edit("editor", "o1", "", new string('x', 2500), DateTime.UtcNow.AddDays(-1)));
            db.SaveChanges();
        }

        var week = await Svc(ctx).GetPointsAsync(7);

        Assert.Equal(10, week["editor"]);
        Assert.False(week.ContainsKey("author"));
    }

    [Fact]
    public async Task Points_InvestigationWorkCounts()
    {
        using var ctx = new SqliteTestContext();
        var now = DateTime.UtcNow;
        using (var db = ctx.NewContext())
        {
            db.Investigations.Add(new Investigation { Id = "i1", CaseNumber = "FIB-E-2026-0001", Title = "E", CreatedById = "lead", CreatedAt = now });
            db.Investigations.Add(new Investigation
            {
                Id = "gone", CaseNumber = "FIB-E-2026-0002", Title = "Weg", CreatedById = "lead", CreatedAt = now, IsDeleted = true,
            });
            db.InvestigationInterrogations.Add(new InvestigationInterrogation
            {
                Id = "v1", InvestigationId = "i1", Name = "Zeuge", CreatedById = "a1", CreatedAt = now,
            });
            db.InvestigationInterrogationEntries.Add(new InvestigationInterrogationEntry
            {
                InterrogationId = "v1", Question = new string('q', 150), Answer = new string('a', 250), CreatedById = "a1", CreatedAt = now,
            });
            db.InvestigationEvidence.Add(new InvestigationEvidence { InvestigationId = "i1", Name = "Waffe", CreatedById = "a1", CreatedAt = now });
            db.InvestigationNotes.Add(new InvestigationNote { InvestigationId = "i1", Text = "x", CreatedById = "a1", CreatedAt = now });
            db.InvestigationCharges.Add(new InvestigationCharge { InvestigationId = "i1", CreatedById = "a1", CreatedAt = now });
            db.InvestigationCharges.Add(new InvestigationCharge { InvestigationId = "gone", CreatedById = "a2", CreatedAt = now });
            db.SaveChanges();
        }

        var points = await Svc(ctx).GetPointsAsync(3650);

        Assert.Equal(10, points["lead"]);
        Assert.Equal(6 + 4 + 3 + 2, points["a1"]); // note too short
        Assert.False(points.ContainsKey("a2"));
    }

    [Fact]
    public async Task Points_InterrogationQuestionsCreditTheirWriter()
    {
        using var ctx = new SqliteTestContext();
        var now = DateTime.UtcNow;
        using (var db = ctx.NewContext())
        {
            db.Investigations.Add(new Investigation { Id = "i1", CaseNumber = "FIB-E-2026-0001", Title = "E", CreatedAt = now });
            db.InvestigationInterrogations.Add(new InvestigationInterrogation
            {
                Id = "v1", InvestigationId = "i1", Name = "Zeuge", CreatedById = "opener", CreatedAt = now.AddHours(-3),
            });
            db.InvestigationInterrogationEntries.Add(new InvestigationInterrogationEntry
            {
                Id = "f1", InterrogationId = "v1", Question = new string('q', 150), Answer = new string('a', 750),
                CreatedById = "asker", CreatedAt = now.AddHours(-2),
            });
            db.AuditLogs.Add(new AuditLog
            {
                Timestamp = now.AddHours(-1), AgentId = "editor", EntityType = nameof(InvestigationInterrogationEntry), EntityId = "f1",
                Action = AuditAction.Modified,
                ChangesJson = JsonSerializer.Serialize(new Dictionary<string, object?[]>
                {
                    [nameof(InvestigationInterrogationEntry.Answer)] = [new string('a', 250), new string('a', 750)],
                }),
            });
            db.SaveChanges();
        }

        var points = await Svc(ctx).GetPointsAsync(3650);

        Assert.Equal(6, points["opener"]);
        Assert.Equal(4, points["asker"]); // 400 characters
        Assert.Equal(2, points["editor"]); // up to 900
    }

    [Fact]
    public async Task Points_PhotosCountUpToFivePerRecord()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.People.Add(Seed.Person(id: "p1"));
            db.People.Add(Seed.Person(id: "p2"));
            for (var i = 0; i < 7; i++)
            {
                db.PersonPhotos.Add(new PersonPhoto { PersonId = "p1", CreatedById = "a1", CreatedAt = DateTime.UtcNow });
            }
            db.PersonPhotos.Add(new PersonPhoto { PersonId = "p2", CreatedById = "a1", CreatedAt = DateTime.UtcNow });
            db.SaveChanges();
        }

        var stats = await Svc(ctx).GetStatsAsync("a1");

        Assert.Equal(6, stats.Photos);
        Assert.Equal(12, stats.Points);
    }

    [Fact]
    public async Task Points_TooShortLogEntryDoesNotCount()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.Operations.Add(new Operation { Id = "o1", CaseNumber = "FIB-O-2026-0001", Title = "Op", CreatedAt = DateTime.UtcNow });
            db.OperationLogEntries.Add(new OperationLogEntry { OperationId = "o1", Text = "x", CreatedById = "a1", CreatedAt = DateTime.UtcNow });
            db.OperationLogEntries.Add(new OperationLogEntry
            {
                OperationId = "o1", Text = "Zugriff erfolgt, zwei Personen festgenommen.", CreatedById = "a1", CreatedAt = DateTime.UtcNow,
            });
            db.SaveChanges();
        }

        var stats = await Svc(ctx).GetStatsAsync("a1");

        Assert.Equal(1, stats.Reports);
        Assert.Equal(3, stats.Points);
    }

    [Fact]
    public async Task Points_CountDutyOnStartedOperationsOnly()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.Users.Add(Seed.Agent("a1", rank: Rank.SpecialAgent));
            db.Users.Add(Seed.Agent("lead", rank: Rank.SpecialAgent));
            db.Operations.Add(new Operation
            {
                Id = "done", CaseNumber = "FIB-O-2026-0001", Title = "Op", Status = OperationStatus.Completed, CreatedAt = DateTime.UtcNow,
            });
            db.Operations.Add(new Operation
            {
                Id = "planned", CaseNumber = "FIB-O-2026-0002", Title = "Plan", Status = OperationStatus.Planned, CreatedAt = DateTime.UtcNow,
            });
            db.OperationAgents.Add(new OperationAgent { OperationId = "done", AgentId = "a1" });
            db.OperationAgents.Add(new OperationAgent { OperationId = "done", AgentId = "lead", IsInvestigationLead = true });
            db.OperationAgents.Add(new OperationAgent { OperationId = "planned", AgentId = "a1" });
            db.SaveChanges();
        }
        var svc = Svc(ctx);

        var a1 = await svc.GetStatsAsync("a1");
        var lead = await svc.GetStatsAsync("lead");

        Assert.Equal((1, 3), (a1.Operations, a1.Points));
        Assert.Equal((1, 5), (lead.Operations, lead.Points));
    }

    [Fact]
    public async Task Points_LeaderboardAndProfileAgree()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.Users.Add(Seed.Agent("a1", rank: Rank.SpecialAgent));
            db.People.Add(Seed.Person(id: "p1", configure: p => { p.CreatedById = "a1"; p.Description = new string('x', 400); }));
            db.PersonDocs.Add(new PersonDoc { PersonId = "p1", Reason = new string('y', 900), CreatedById = "a1", CreatedAt = DateTime.UtcNow });
            db.Cases.Add(Seed.Case(id: "c1", configure: c => { c.CreatedById = "a1"; c.Description = "kurz"; }));
            db.SaveChanges();
        }
        var svc = Svc(ctx);

        var row = Assert.Single((await svc.GetLeaderboardAsync(GamificationPeriod.AllTime)).Ranked);
        var stats = await svc.GetStatsAsync("a1");
        var points = await svc.GetPointsAsync(3650);

        Assert.Equal(row.Points, stats.Points);
        Assert.Equal(row.Points, points["a1"]);
        Assert.Equal(3 + 4 + 4 + 6 + 5, stats.Points);
    }

    [Fact]
    public async Task GetLeaderboard_Leadership_IsListedButHoldsNoPlace()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.Users.Add(Seed.Agent("boss", rank: Rank.Director));
            db.Users.Add(Seed.Agent("a1", rank: Rank.SpecialAgent));
            // the top scorer is leadership, so the medal has to go to the weaker agent
            db.Cases.Add(Seed.Case(id: "c1", configure: c => c.CreatedById = "boss"));
            db.Cases.Add(Seed.Case(id: "c2", configure: c => c.CreatedById = "boss"));
            db.Cases.Add(Seed.Case(id: "c3", configure: c => c.CreatedById = "a1"));
            db.SaveChanges();
        }

        var board = await Svc(ctx).GetLeaderboardAsync(GamificationPeriod.AllTime);

        Assert.Equal("a1", Assert.Single(board.Ranked).AgentId);
        Assert.Equal(1, board.Ranked[0].Position);
        var boss = Assert.Single(board.OutOfCompetition);
        Assert.Equal("boss", boss.AgentId);
        Assert.Equal(0, boss.Position);
        Assert.True(boss.Points > board.Ranked[0].Points);
    }

    [Theory]
    [InlineData(Rank.Trainee, false)]
    [InlineData(Rank.SpecialAgent, false)]
    [InlineData(Rank.SeniorSpecialAgent, false)]
    [InlineData(Rank.AssistantSpecialAgentInCharge, false)]
    [InlineData(Rank.SpecialAgentInCharge, false)]
    [InlineData(Rank.DeputySectionChief, true)]
    [InlineData(Rank.SectionChief, true)]
    [InlineData(Rank.AssistantDirector, true)]
    [InlineData(Rank.DeputyDirector, true)]
    [InlineData(Rank.Director, true)]
    public async Task GetLeaderboard_FloorStartsAtDeputySectionChief(Rank rank, bool outOfCompetition)
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.Users.Add(Seed.Agent("a1", rank: rank));
            db.Cases.Add(Seed.Case(id: "c1", configure: c => c.CreatedById = "a1"));
            db.SaveChanges();
        }

        var board = await Svc(ctx).GetLeaderboardAsync(GamificationPeriod.AllTime);

        Assert.Equal(outOfCompetition ? 0 : 1, board.Ranked.Count);
        Assert.Equal(outOfCompetition ? 1 : 0, board.OutOfCompetition.Count);
    }

    [Fact]
    public async Task GetLeaderboard_AdminBelowTheFloor_StillCompetes()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            // the floor is rank-only on purpose; the admin flag is out-of-character and benches nobody
            db.Users.Add(Seed.Agent("a1", rank: Rank.SpecialAgent, configure: a => a.IsAdmin = true));
            db.Cases.Add(Seed.Case(id: "c1", configure: c => c.CreatedById = "a1"));
            db.SaveChanges();
        }

        var board = await Svc(ctx).GetLeaderboardAsync(GamificationPeriod.AllTime);

        Assert.Equal("a1", Assert.Single(board.Ranked).AgentId);
        Assert.Empty(board.OutOfCompetition);
    }

    [Fact]
    public async Task GetLeaderboard_RanklessAgent_CompetesAndAppearsOnce()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            // a null rank compares false against the floor either way, so it must not fall out of both slices
            db.Users.Add(Seed.Agent("a1", configure: a => a.Rank = null));
            db.Cases.Add(Seed.Case(id: "c1", configure: c => c.CreatedById = "a1"));
            db.SaveChanges();
        }

        var board = await Svc(ctx).GetLeaderboardAsync(GamificationPeriod.AllTime);

        Assert.Equal("a1", Assert.Single(board.Ranked).AgentId);
        Assert.Empty(board.OutOfCompetition);
    }

    [Fact]
    public async Task GetLeaderboard_TopN_CapsEachSliceOnItsOwn()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            for (var i = 0; i < 3; i++)
            {
                db.Users.Add(Seed.Agent($"a{i}", rank: Rank.SpecialAgent));
                db.Users.Add(Seed.Agent($"l{i}", rank: Rank.Director));
                db.Cases.Add(Seed.Case(id: $"ca{i}", configure: c => c.CreatedById = $"a{i}"));
                db.Cases.Add(Seed.Case(id: $"cl{i}", configure: c => c.CreatedById = $"l{i}"));
            }
            db.SaveChanges();
        }

        var board = await Svc(ctx).GetLeaderboardAsync(GamificationPeriod.AllTime, topN: 2);

        Assert.Equal(2, board.Ranked.Count);
        Assert.Equal(2, board.OutOfCompetition.Count);
    }

    [Fact]
    public async Task GetLeaderboard_ZeroPoints_IsInNeitherSlice()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            // the points filter runs before the split, or the post grows a leadership block of zero-point names
            db.Users.Add(Seed.Agent("boss", rank: Rank.Director));
            db.Users.Add(Seed.Agent("a1", rank: Rank.SpecialAgent));
            db.Cases.Add(Seed.Case(id: "c1", configure: c => c.CreatedById = "a1"));
            db.SaveChanges();
        }

        var board = await Svc(ctx).GetLeaderboardAsync(GamificationPeriod.AllTime);

        Assert.Equal("a1", Assert.Single(board.Ranked).AgentId);
        Assert.Empty(board.OutOfCompetition);
    }

    [Fact]
    public async Task GetLeaderboard_OutOfCompetition_IsOrderedByPoints()
    {
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.Users.Add(Seed.Agent("a1", rank: Rank.SpecialAgent));
            db.Users.Add(Seed.Agent("low", rank: Rank.Director));
            db.Users.Add(Seed.Agent("high", rank: Rank.DeputyDirector));
            db.Cases.Add(Seed.Case(id: "c1", configure: c => c.CreatedById = "a1"));
            db.Cases.Add(Seed.Case(id: "c2", configure: c => c.CreatedById = "low"));
            db.Cases.Add(Seed.Case(id: "c3", configure: c => c.CreatedById = "high"));
            db.Cases.Add(Seed.Case(id: "c4", configure: c => c.CreatedById = "high"));
            db.SaveChanges();
        }

        var board = await Svc(ctx).GetLeaderboardAsync(GamificationPeriod.AllTime);

        Assert.Equal(new[] { "high", "low" }, board.OutOfCompetition.Select(r => r.AgentId));
    }

    [Fact]
    public async Task GetLeaderboard_WindowDays_HonoursTheDayCount()
    {
        // the day-count overload is the one the announcement calls; a sign flip here would be invisible otherwise
        using var ctx = new SqliteTestContext();
        using (var db = ctx.NewContext())
        {
            db.Users.Add(Seed.Agent("a1", rank: Rank.SpecialAgent));
            db.People.Add(Seed.Person(id: "old", configure: p => { p.CreatedById = "a1"; p.CreatedAt = DateTime.UtcNow.AddDays(-60); }));
            db.People.Add(Seed.Person(id: "new", configure: p => { p.CreatedById = "a1"; p.CreatedAt = DateTime.UtcNow.AddDays(-3); }));
            db.SaveChanges();
        }
        var svc = Svc(ctx);

        Assert.Equal(1, (await svc.GetLeaderboardAsync(7)).Ranked[0].Records);
        Assert.Equal(2, (await svc.GetLeaderboardAsync(90)).Ranked[0].Records);
        Assert.Equal(2, (await svc.GetLeaderboardAsync(0)).Ranked[0].Records); // 0 or less means all time
    }
}
