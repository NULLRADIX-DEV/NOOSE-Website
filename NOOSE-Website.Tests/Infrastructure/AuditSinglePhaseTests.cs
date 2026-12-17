using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities;
using NOOSE_Website.Data.Entities.Common;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Data.Entities.Public;
using NOOSE_Website.Infrastructure.Audit;
using NOOSE_Website.Infrastructure.CurrentUser;
using NOOSE_Website.Models.Abstractions;
using NOOSE_Website.Models.Enums;
using static NOOSE_Website.Tests.Infrastructure.AuditChain;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>The audit rows ride in the same save as the change, except for rows whose key the database hands out.</summary>
public sealed class AuditSinglePhaseTests
{
    private static readonly CurrentUserInfo Lead = new("lead", "Falcon", false, false, false);

    private static AppDbContext Chain(SqliteTestContext ctx, CurrentUserInfo? user = null)
        => new(Options(ctx, new FixedUser(user ?? Lead)));

    private static async Task<List<AuditLog>> RowsAsync(SqliteTestContext ctx)
    {
        await using var db = ctx.NewContext();
        return await db.AuditLogs.OrderBy(a => a.Id).ToListAsync();
    }

    [Fact]
    public async Task Save_with_audit_commits_once()
    {
        using var ctx = new SqliteTestContext();
        var factory = new CountingDbContextFactory(ctx, Options(ctx, new FixedUser(Lead)));

        await using (var db = factory.CreateDbContext())
        {
            db.People.Add(Seed.Person("p1"));
            await db.SaveChangesAsync();
        }

        Assert.Equal(1, factory.Saves);
        Assert.Single(await RowsAsync(ctx), a => a.EntityId == "p1" && a.Action == AuditAction.Created);
    }

    [Fact]
    public async Task Audit_row_is_atomic_with_the_change()
    {
        using var ctx = new SqliteTestContext();
        await using (var seed = ctx.NewContext())
        {
            seed.People.Add(Seed.Person("taken", configure: p => p.CaseNumber = "FIB-P-DUP"));
            await seed.SaveChangesAsync();
        }
        var before = (await RowsAsync(ctx)).Count;

        await using (var db = Chain(ctx))
        {
            db.People.Add(Seed.Person("good"));
            db.People.Add(Seed.Person("dup", configure: p => p.CaseNumber = "FIB-P-DUP"));
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }

        await using var check = ctx.NewContext();
        Assert.False(await check.People.AnyAsync(p => p.Id == "good"));
        Assert.Equal(before, await check.AuditLogs.CountAsync());
    }

    [Fact]
    public async Task Rows_match_the_two_phase_output()
    {
        using var ctx = new SqliteTestContext();
        await using (var db = Chain(ctx))
        {
            db.People.Add(Seed.Person("p1", "Alt"));
            db.People.Add(Seed.Person("p2", "Zwei"));
            await db.SaveChangesAsync();
        }
        await using (var db = Chain(ctx))
        {
            (await db.People.SingleAsync(p => p.Id == "p1")).Name = "Neu";
            db.People.Remove(await db.People.SingleAsync(p => p.Id == "p2"));
            await db.SaveChangesAsync();
        }
        await using (var db = Chain(ctx))
        {
            (await db.People.IgnoreQueryFilters().SingleAsync(p => p.Id == "p2")).IsDeleted = false;
            await db.SaveChangesAsync();
        }

        var rows = await RowsAsync(ctx);
        Assert.Equal(
            [("p1", AuditAction.Created), ("p2", AuditAction.Created), ("p1", AuditAction.Modified),
             ("p2", AuditAction.Deleted), ("p2", AuditAction.Restored)],
            rows.Select(r => (r.EntityId, r.Action)));
        Assert.All(rows, r =>
        {
            Assert.Equal(nameof(Person), r.EntityType);
            Assert.Equal("lead", r.AgentId);
            Assert.Equal("Falcon", r.AgentName);
        });
        Assert.Null(rows[0].ChangesJson);
        var pair = JsonDocument.Parse(rows[2].ChangesJson!).RootElement.GetProperty(nameof(Person.Name));
        Assert.Equal(["Alt", "Neu"], pair.EnumerateArray().Select(v => v.GetString()));
        Assert.Equal(rows[0].Timestamp, rows[1].Timestamp);
        Assert.Equal(rows[2].Timestamp, rows[3].Timestamp);
    }

    [Fact]
    public async Task Redacted_fields_stay_out()
    {
        using var ctx = new SqliteTestContext();
        await using (var db = Chain(ctx))
        {
            db.Add(new TicketNachricht { Id = "m1", TicketId = "t1", Text = "Geheim alt" });
            db.Add(Seed.Agent("ag1", configure: a => a.CalendarFeedTokenHash = "hash-alt"));
            await db.SaveChangesAsync();
        }
        await using (var db = Chain(ctx))
        {
            (await db.Set<TicketNachricht>().SingleAsync()).Text = "Geheim neu";
            (await db.Users.SingleAsync(a => a.Id == "ag1")).CalendarFeedTokenHash = "hash-neu";
            await db.SaveChangesAsync();
        }

        var modified = (await RowsAsync(ctx)).Where(r => r.Action == AuditAction.Modified).ToList();
        Assert.Contains(modified, r => r.EntityType == nameof(TicketNachricht));
        Assert.All(modified, r => Assert.DoesNotContain("Geheim", r.ChangesJson ?? string.Empty));
        Assert.All(modified, r => Assert.DoesNotContain("hash-", r.ChangesJson ?? string.Empty));
        Assert.All(modified, r => Assert.DoesNotContain(nameof(Agent.CalendarFeedTokenHash), r.ChangesJson ?? string.Empty));
    }

    [Fact]
    public async Task RichText_images_added_by_the_earlier_interceptor_are_audited()
    {
        using var ctx = new SqliteTestContext();
        const string pixel = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==";
        await using (var db = Chain(ctx))
        {
            db.Documents.Add(new Document
            {
                Id = "d1", Title = "Lagebild", ContentHtml = $"<p>x</p><img src=\"data:image/png;base64,{pixel}\">",
            });
            await db.SaveChangesAsync();
        }

        var rows = await RowsAsync(ctx);
        Assert.Contains(rows, r => r.EntityType == nameof(TextImage) && r.Action == AuditAction.Created);
        Assert.Contains(rows, r => r.EntityType == nameof(Document) && r.EntityId == "d1");
    }

    [Fact]
    public async Task Audit_rows_do_not_audit_themselves()
    {
        using var ctx = new SqliteTestContext();
        await using (var db = Chain(ctx))
        {
            db.People.Add(Seed.Person("p1"));
            await db.SaveChangesAsync();
            (await db.People.SingleAsync()).Name = "Anders";
            await db.SaveChangesAsync();
        }

        var rows = await RowsAsync(ctx);
        Assert.Equal(2, rows.Count);
        Assert.DoesNotContain(rows, r => r.EntityType == nameof(AuditLog));
    }

    [Fact]
    public async Task Failed_save_leaves_no_pending_state_for_the_next_save()
    {
        using var ctx = new SqliteTestContext();
        await using (var seed = ctx.NewContext())
        {
            seed.People.Add(Seed.Person("taken", configure: p => p.CaseNumber = "FIB-P-DUP"));
            await seed.SaveChangesAsync();
        }
        var before = (await RowsAsync(ctx)).Count;

        await using (var db = Chain(ctx))
        {
            var dup = Seed.Person("dup", configure: p => p.CaseNumber = "FIB-P-DUP");
            db.People.Add(Seed.Person("good"));
            db.People.Add(dup);
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());

            db.Entry(dup).State = EntityState.Detached;
            await db.SaveChangesAsync();
        }

        var rows = (await RowsAsync(ctx)).Skip(before).ToList();
        var row = Assert.Single(rows);
        Assert.Equal("good", row.EntityId);
    }

    [Fact]
    public async Task Interceptor_instance_is_reusable_across_contexts()
    {
        using var first = new SqliteTestContext();
        using var second = new SqliteTestContext();
        var shared = new AuditSaveChangesInterceptor(new FixedUser(Lead, delayMs: 30));

        async Task SaveAsync(SqliteTestContext ctx, string prefix)
        {
            await using var db = new AppDbContext(Options(ctx, new FixedUser(Lead, delayMs: 30), shared));
            for (var i = 0; i < 5; i++)
            {
                db.People.Add(Seed.Person($"{prefix}{i}"));
            }
            await db.SaveChangesAsync();
        }

        await Task.WhenAll(SaveAsync(first, "a"), SaveAsync(second, "b"));

        Assert.Equal(5, (await RowsAsync(first)).Count(r => r.EntityId.StartsWith('a')));
        Assert.DoesNotContain(await RowsAsync(first), r => r.EntityId.StartsWith('b'));
        Assert.Equal(5, (await RowsAsync(second)).Count(r => r.EntityId.StartsWith('b')));
        Assert.DoesNotContain(await RowsAsync(second), r => r.EntityId.StartsWith('a'));
    }

    private sealed class Counted : IAuditable
    {
        public long Id { get; set; }

        public string Name { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; }

        public string? CreatedById { get; set; }

        public DateTime? ModifiedAt { get; set; }

        public string? ModifiedById { get; set; }
    }

    private sealed class CountedContext(DbContextOptions<AppDbContext> options) : AppDbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.Entity<Counted>().ToTable("Counted");
        }
    }

    [Fact]
    public async Task Generated_key_entity_is_still_audited()
    {
        using var ctx = new SqliteTestContext();
        using (var cmd = ctx.Connection.CreateCommand())
        {
            cmd.CommandText = "CREATE TABLE Counted (Id INTEGER PRIMARY KEY AUTOINCREMENT, Name TEXT NOT NULL, " +
                              "CreatedAt TEXT NOT NULL, CreatedById TEXT, ModifiedAt TEXT, ModifiedById TEXT)";
            cmd.ExecuteNonQuery();
        }

        await using (var db = new CountedContext(Options(ctx, new FixedUser(Lead))))
        {
            var thing = new Counted { Name = "Eins" };
            db.Add(thing);
            db.People.Add(Seed.Person("p1"));
            await db.SaveChangesAsync();
            Assert.NotEqual(0, thing.Id);
        }

        var rows = await RowsAsync(ctx);
        var generated = Assert.Single(rows, r => r.EntityType == nameof(Counted));
        Assert.Equal("1", generated.EntityId);
        Assert.Equal(AuditAction.Created, generated.Action);
        Assert.Single(rows, r => r.EntityType == nameof(Person));
    }
}
