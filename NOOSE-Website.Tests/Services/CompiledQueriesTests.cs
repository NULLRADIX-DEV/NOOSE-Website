using System.Reflection;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Cases;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.DrugRoutes;
using NOOSE_Website.Data.Entities.Groups;
using NOOSE_Website.Data.Entities.Notifications;
using NOOSE_Website.Data.Entities.Operations;
using NOOSE_Website.Data.Entities.Parties;
using NOOSE_Website.Data.Entities.Personnel;
using NOOSE_Website.Data.Entities.Recruiting;
using NOOSE_Website.Data.Entities.Taskforces;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Services;

/// <summary>The compiled click-path lookups return what the inline queries they replace returned.</summary>
public sealed class CompiledQueriesTests : IDisposable
{
    private static readonly DateTime Ts = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);

    private readonly SqliteTestContext _ctx = new();

    public void Dispose() => _ctx.Dispose();

    /// <summary>The name lookup as NavLabelService ran it before.</summary>
    private static Task<string?> OldName(AppDbContext db, string typeKey, string id) => typeKey switch
    {
        "Person" => db.People.Where(x => x.Id == id).Select(x => x.Name).FirstOrDefaultAsync(),
        "Faction" => db.Factions.Where(x => x.Id == id).Select(x => x.Name).FirstOrDefaultAsync(),
        "PersonGroup" => db.PersonGroups.Where(x => x.Id == id).Select(x => x.Name).FirstOrDefaultAsync(),
        "Party" => db.Parties.Where(x => x.Id == id).Select(x => x.Name).FirstOrDefaultAsync(),
        "DrugRoute" => db.DrugRoutes.Where(x => x.Id == id).Select(x => x.Designation).FirstOrDefaultAsync(),
        "Operation" => db.Operations.Where(x => x.Id == id).Select(x => x.Title).FirstOrDefaultAsync(),
        "Case" => db.Cases.Where(x => x.Id == id).Select(x => x.Title).FirstOrDefaultAsync(),
        "Document" => db.Documents.Where(x => x.Id == id).Select(x => x.Title).FirstOrDefaultAsync(),
        "Law" => db.Laws.Where(x => x.Id == id).Select(x => x.Title).FirstOrDefaultAsync(),
        "Taskforce" => db.Taskforces.Where(x => x.Id == id).Select(x => x.Name).FirstOrDefaultAsync(),
        _ => Task.FromResult<string?>(null),
    };

    private static readonly string[] TypeKeys =
        ["Person", "Faction", "PersonGroup", "Party", "DrugRoute", "Operation", "Case", "Document", "Law", "Taskforce"];

    private void SeedRecords()
    {
        using var db = _ctx.NewContext();
        db.People.AddRange(Seed.Person("pe", "Max Mustermann"), Seed.Person("pe-del", "Gelöscht", p => p.IsDeleted = true));
        db.Factions.Add(Seed.Faction("fa", "Ballas"));
        db.PersonGroups.Add(new PersonGroup { Id = "gr", Name = "Gruppe", CaseNumber = "FIB-G-2026-0001", CreatedAt = Ts });
        db.Parties.Add(new Party { Id = "pa", Name = "Hafenpartei", CaseNumber = "FIB-PA-2026-0001", CreatedAt = Ts });
        db.DrugRoutes.Add(new DrugRoute { Id = "dr", Designation = "Küstenroute", CaseNumber = "FIB-DR-2026-0001", CreatedAt = Ts });
        db.Operations.Add(new Operation { Id = "op", Title = "Nachtfalke", CaseNumber = "FIB-O-2026-0001", CreatedAt = Ts });
        db.Cases.Add(Seed.Case("ca", "Ermittlung"));
        db.Documents.Add(new Document { Id = "do", Title = "Vermerk", CreatedAt = Ts });
        db.Laws.Add(new Law { Id = "la", LawBook = "StGB", Paragraph = "1", Title = "Mord", CreatedAt = Ts });
        db.Taskforces.Add(new Taskforce { Id = "tf", Name = "Taskforce", CaseNumber = "FIB-TF-2026-0001", CreatedAt = Ts });
        db.SaveChanges();
    }

    [Fact]
    public async Task Record_name_matches_the_old_lookup_for_every_type()
    {
        SeedRecords();
        var ids = new Dictionary<string, string>
        {
            ["Person"] = "pe", ["Faction"] = "fa", ["PersonGroup"] = "gr", ["Party"] = "pa", ["DrugRoute"] = "dr",
            ["Operation"] = "op", ["Case"] = "ca", ["Document"] = "do", ["Law"] = "la", ["Taskforce"] = "tf",
        };
        await using var db = _ctx.NewContext();

        Assert.Equal(TypeKeys.Order(), CompiledQueries.RecordName.Keys.Order());
        foreach (var typeKey in TypeKeys)
        {
            var compiled = await CompiledQueries.RecordName[typeKey](db, ids[typeKey], CancellationToken.None);
            Assert.NotNull(compiled);
            Assert.Equal(await OldName(db, typeKey, ids[typeKey]), compiled);
            Assert.Null(await CompiledQueries.RecordName[typeKey](db, "missing", CancellationToken.None));
        }
        Assert.Null(await OldName(db, "Person", "pe-del"));
        Assert.Null(await CompiledQueries.RecordName["Person"](db, "pe-del", CancellationToken.None));
    }

    [Fact]
    public async Task Unread_count_matches_the_old_count_and_ignores_other_recipients()
    {
        using (var seed = _ctx.NewContext())
        {
            seed.Notifications.AddRange(
                new Notification { RecipientId = "a1", CreatedAt = Ts },
                new Notification { RecipientId = "a1", CreatedAt = Ts },
                new Notification { RecipientId = "a1", CreatedAt = Ts, ReadAt = Ts },
                new Notification { RecipientId = "a1", CreatedAt = Ts, IsDeleted = true },
                new Notification { RecipientId = "a2", CreatedAt = Ts });
            seed.SaveChanges();
        }
        await using var db = _ctx.NewContext();

        var old = await db.Notifications.CountAsync(n => n.RecipientId == "a1" && n.ReadAt == null);
        Assert.Equal(2, old);
        Assert.Equal(old, await CompiledQueries.UnreadCount(db, "a1", CancellationToken.None));
        Assert.Equal(1, await CompiledQueries.UnreadCount(db, "a2", CancellationToken.None));
        Assert.Equal(0, await CompiledQueries.UnreadCount(db, "a3", CancellationToken.None));
    }

    [Fact]
    public async Task Running_tests_match_the_old_query()
    {
        var openFrom = Ts - TestDeadline.SubmitGrace;
        using (var seed = _ctx.NewContext())
        {
            seed.BewerbungTests.AddRange(
                new BewerbungTest { Id = "t1", Title = "DVO-Test", Usage = TestUsage.Intern, BlockedPages = "dienstverordnung", CreatedAt = Ts },
                new BewerbungTest { Id = "t2", Title = "Frei", Usage = TestUsage.Intern, BlockedPages = null, CreatedAt = Ts });
            seed.AgentTestAssignments.AddRange(
                // no deadline: runs
                Attempt("z1", "t1", Ts.AddMinutes(-30), deadline: null),
                // deadline ahead: runs
                Attempt("z2", "t1", Ts.AddMinutes(-20), deadline: Ts.AddMinutes(10)),
                // inside grace: runs
                Attempt("z3", "t1", Ts.AddMinutes(-40), deadline: Ts.AddSeconds(-1)),
                // grace over: ends
                Attempt("z4", "t1", Ts.AddMinutes(-60), deadline: openFrom.AddSeconds(-1)),
                // handed in
                Attempt("z5", "t1", Ts.AddMinutes(-10), deadline: null, completed: Ts.AddMinutes(-1)),
                // not started
                Attempt("z6", "t1", null, deadline: null),
                // locks nothing
                Attempt("z7", "t2", Ts.AddMinutes(-5), deadline: null),
                Attempt("z8", "t1", Ts.AddMinutes(-5), deadline: null, agentId: "a2"));
            seed.SaveChanges();
        }
        await using var db = _ctx.NewContext();

        var old = await db.AgentTestAssignments.AsNoTracking()
            .Where(a => a.AgentId == "a1" && a.StartedAt != null && a.CompletedAt == null
                && (a.DeadlineAt == null || a.DeadlineAt > openFrom))
            .Join(db.BewerbungTests.Where(t => t.BlockedPages != null), a => a.TestId, t => t.Id,
                (a, t) => new TestLockService.RunningAttempt(a.Id, a.StartedAt, t.Title, t.BlockedPages, a.DeadlineAt))
            .ToListAsync();
        var compiled = new List<TestLockService.RunningAttempt>();
        await foreach (var row in CompiledQueries.RunningTests(db, "a1", openFrom))
        {
            compiled.Add(row);
        }

        Assert.Equal(["z1", "z2", "z3"], old.Select(r => r.Id).Order());
        Assert.Equal(old.OrderBy(r => r.Id), compiled.OrderBy(r => r.Id));
    }

    private static AgentTestAssignment Attempt(string id, string testId, DateTime? started, DateTime? deadline,
        DateTime? completed = null, string agentId = "a1")
        => new()
        {
            Id = id, AgentId = agentId, TestId = testId, CreatedAt = Ts,
            StartedAt = started, DeadlineAt = deadline, CompletedAt = completed,
        };

    [Fact]
    public async Task Session_row_returns_status_and_stamp()
    {
        using (var seed = _ctx.NewContext())
        {
            seed.Users.Add(Seed.Agent("a1", status: AgentStatus.Blocked, configure: a => a.SecurityStamp = "stamp-1"));
            seed.SaveChanges();
        }
        await using var db = _ctx.NewContext();

        var row = await CompiledQueries.SessionRow(db, "a1", CancellationToken.None);

        Assert.NotNull(row);
        Assert.Equal(AgentStatus.Blocked, row.Status);
        Assert.Equal("stamp-1", row.SecurityStamp);
        Assert.Null(await CompiledQueries.SessionRow(db, "missing", CancellationToken.None));
        Assert.Empty(db.ChangeTracker.Entries());
    }

    [Fact]
    public async Task Compiled_delegates_are_static_and_reused()
    {
        SeedRecords();
        var fields = typeof(CompiledQueries).GetFields(BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        Assert.NotEmpty(fields);
        Assert.All(fields, f => Assert.True(f.IsStatic && f.IsInitOnly, f.Name));
        var first = CompiledQueries.RecordName["Person"];
        await using (var db = _ctx.NewContext())
        {
            Assert.Equal("Max Mustermann", await first(db, "pe", CancellationToken.None));
        }
        await using (var db = _ctx.NewContext())
        {
            Assert.Equal("Max Mustermann", await CompiledQueries.RecordName["Person"](db, "pe", CancellationToken.None));
        }
        Assert.Same(first, CompiledQueries.RecordName["Person"]);
        Assert.Same(CompiledQueries.UnreadCount, CompiledQueries.UnreadCount);
        Assert.Same(CompiledQueries.RunningTests, CompiledQueries.RunningTests);
        Assert.Same(CompiledQueries.SessionRow, CompiledQueries.SessionRow);
    }

    [Fact]
    public async Task Compiled_delegates_serve_every_model()
    {
        SeedRecords();
        using var other = new SqliteTestContext();
        using (var seed = other.NewContext())
        {
            seed.People.Add(Seed.Person("pe", "Erika Musterfrau"));
            seed.SaveChanges();
        }
        var counter = new CountingCommandInterceptor();
        var otherOptions = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(other.Connection).AddInterceptors(counter).Options;

        await using var first = _ctx.NewContext();
        await using var second = new AppDbContext(otherOptions);

        Assert.NotSame(first.Model, second.Model);
        Assert.Equal("Max Mustermann", await CompiledQueries.RecordName["Person"](first, "pe", CancellationToken.None));
        Assert.Equal("Erika Musterfrau", await CompiledQueries.RecordName["Person"](second, "pe", CancellationToken.None));
        Assert.Single(counter.Commands);
    }
}
