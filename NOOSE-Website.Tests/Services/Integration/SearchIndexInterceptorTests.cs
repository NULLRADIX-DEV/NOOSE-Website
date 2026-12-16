using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Infrastructure.Search;
using NOOSE_Website.Services;
using NOOSE_Website.Tests.Infrastructure;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Integration tests for <see cref="SearchIndexInterceptor"/> (rebuilds the phonetic/stem side-index).</summary>
public sealed class SearchIndexInterceptorTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<AppDbContext> _options;
    private readonly CountingCommandInterceptor _commands = new();

    public SearchIndexInterceptorTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        using (var pragma = _connection.CreateCommand())
        {
            pragma.CommandText = "PRAGMA foreign_keys = OFF;";
            pragma.ExecuteNonQuery();
        }
        _options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .AddInterceptors(new SearchIndexInterceptor(), _commands)
            .ConfigureWarnings(w => w.Ignore(RelationalEventId.AmbientTransactionWarning))
            .Options;
        using var db = new AppDbContext(_options);
        db.Database.EnsureCreated();
    }

    private AppDbContext New() => new(_options);
    public void Dispose() => _connection.Dispose();

    [Fact]
    public void SavingPerson_CreatesPhoneticAndStemRows_KeyedToTheRecord()
    {
        using (var db = New())
        {
            db.People.Add(Seed.Person("p1", "Maier"));
            db.SaveChanges();
        }

        using var check = New();
        var keys = check.SearchPhoneticKeys.Where(k => k.EntityId == "p1").ToList();
        Assert.Contains(keys, k => k.Key == ColognePhonetic.Encode("Maier"));
        Assert.All(keys, k => Assert.Equal("p1", k.SourceId));
        Assert.True(check.SearchStemTokens.Any(s => s.EntityId == "p1"));
    }

    [Fact]
    public void RenamingPerson_ReplacesIndexRows()
    {
        using (var db = New())
        {
            db.People.Add(Seed.Person("p1", "Maier"));
            db.SaveChanges();
        }
        using (var db = New())
        {
            var p = db.People.Single(x => x.Id == "p1");
            p.Name = "Schmidt";
            db.SaveChanges();
        }

        using var check = New();
        var keys = check.SearchPhoneticKeys.Where(k => k.EntityId == "p1").Select(k => k.Key).ToList();
        Assert.Contains(ColognePhonetic.Encode("Schmidt"), keys);
        Assert.DoesNotContain(ColognePhonetic.Encode("Maier"), keys);
    }

    [Fact]
    public void Alias_IndexedUnderPerson_RemovingAliasKeepsPersonRows()
    {
        using (var db = New())
        {
            db.People.Add(Seed.Person("p1", "Maier"));
            db.SaveChanges();
        }
        using (var db = New())
        {
            db.PersonAliases.Add(new PersonAlias { Id = "a1", PersonId = "p1", AliasName = "Petrow" });
            db.SaveChanges();
        }

        using (var check = New())
        {
            var byPerson = check.SearchPhoneticKeys.Where(k => k.EntityId == "p1").ToList();
            Assert.Contains(byPerson, k => k.SourceId == "p1" && k.Key == ColognePhonetic.Encode("Maier"));
            Assert.Contains(byPerson, k => k.SourceId == "a1" && k.Key == ColognePhonetic.Encode("Petrow"));
        }

        using (var db = New())
        {
            db.PersonAliases.Remove(db.PersonAliases.Single(x => x.Id == "a1"));
            db.SaveChanges();
        }

        using var after = New();
        Assert.DoesNotContain(after.SearchPhoneticKeys, k => k.SourceId == "a1");
        Assert.Contains(after.SearchPhoneticKeys, k => k.SourceId == "p1"); // the person's own name row survives
    }

    private List<string> IndexCommands() => _commands.Commands.Where(c => c.Contains("Suche_", StringComparison.Ordinal)).ToList();

    private async Task SeedPersonAsync(string id = "p1", string name = "Maier", Action<Person>? configure = null)
    {
        using var db = New();
        db.People.Add(Seed.Person(id, name, configure));
        await db.SaveChangesAsync();
        _commands.Commands.Clear();
    }

    private List<(long Id, string Key)> Keys(string sourceId)
    {
        using var db = New();
        return db.SearchPhoneticKeys.Where(k => k.SourceId == sourceId).OrderBy(k => k.Id).AsEnumerable().Select(k => (k.Id, k.Key)).ToList();
    }

    [Fact]
    public async Task Login_stamp_on_an_agent_touches_no_index_rows()
    {
        using (var db = New())
        {
            db.Users.Add(Seed.Agent("ag1"));
            await db.SaveChangesAsync();
        }
        var before = Keys("ag1");
        _commands.Commands.Clear();

        using (var db = New())
        {
            var agent = db.Users.Single(a => a.Id == "ag1");
            agent.LastSeenAt = DateTime.UtcNow;
            agent.SecurityStamp = Guid.NewGuid().ToString();
            await db.SaveChangesAsync();
        }

        Assert.Empty(IndexCommands());
        Assert.Equal(before, Keys("ag1"));
    }

    [Fact]
    public async Task Unrelated_field_on_a_person_writes_no_index_commands()
    {
        await SeedPersonAsync();
        using (var db = New())
        {
            db.People.Single(p => p.Id == "p1").LifeStatus = NOOSE_Website.Models.Enums.LifeStatus.Dead;
            await db.SaveChangesAsync();
        }

        Assert.Empty(IndexCommands());
    }

    [Fact]
    public async Task New_person_issues_no_select_on_the_index_tables()
    {
        using (var db = New())
        {
            db.People.Add(Seed.Person("p10", "Neumeier"));
            await db.SaveChangesAsync();
        }
        Assert.DoesNotContain(IndexCommands(), c => c.TrimStart().StartsWith("SELECT", StringComparison.OrdinalIgnoreCase));
        Assert.NotEmpty(IndexCommands());
    }

    [Fact]
    public async Task Removing_a_person_loads_only_ids()
    {
        await SeedPersonAsync();
        using (var db = New())
        {
            db.People.Remove(db.People.Single(p => p.Id == "p1"));
            await db.SaveChangesAsync();
        }

        var selects = IndexCommands().Where(c => c.TrimStart().StartsWith("SELECT", StringComparison.OrdinalIgnoreCase)).ToList();
        Assert.NotEmpty(selects);
        Assert.All(selects, c =>
        {
            Assert.Contains("\"Id\"", c, StringComparison.Ordinal);
            Assert.DoesNotContain(".\"Schluessel\"", c, StringComparison.Ordinal);
            Assert.DoesNotContain(".\"Stamm\"", c, StringComparison.Ordinal);
            Assert.DoesNotContain(".\"EntitaetId\"", c, StringComparison.Ordinal);
        });
        using var check = New();
        Assert.DoesNotContain(check.SearchPhoneticKeys, k => k.SourceId == "p1");
        Assert.DoesNotContain(check.SearchStemTokens, k => k.SourceId == "p1");
    }

    [Fact]
    public async Task Failed_save_keeps_the_old_index_rows()
    {
        await SeedPersonAsync("p1", "Maier", p => p.CaseNumber = "FIB-P-DUP");
        var before = Keys("p1");

        using (var db = New())
        {
            db.People.Single(p => p.Id == "p1").Name = "Schmidt";
            db.People.Add(Seed.Person("p2", "Other", p => p.CaseNumber = "FIB-P-DUP"));
            await Assert.ThrowsAnyAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }

        Assert.Equal(before, Keys("p1"));
        Assert.Empty(Keys("p2"));
    }

    [Fact]
    public async Task Alias_edit_replaces_only_the_alias_source_rows()
    {
        await SeedPersonAsync();
        using (var db = New())
        {
            db.PersonAliases.Add(new PersonAlias { Id = "a1", PersonId = "p1", AliasName = "Petrow" });
            await db.SaveChangesAsync();
        }
        var personBefore = Keys("p1");
        var aliasBefore = Keys("a1");

        using (var db = New())
        {
            db.PersonAliases.Single(a => a.Id == "a1").AliasName = "Iwanow";
            await db.SaveChangesAsync();
        }

        Assert.Equal(personBefore, Keys("p1"));
        var aliasAfter = Keys("a1");
        Assert.Contains(aliasAfter, k => k.Key == ColognePhonetic.Encode("Iwanow"));
        Assert.DoesNotContain(aliasAfter, k => k.Key == ColognePhonetic.Encode("Petrow"));
        Assert.DoesNotContain(aliasAfter, k => aliasBefore.Any(b => b.Id == k.Id));
    }

    [Fact]
    public async Task Visibility_only_changes_on_a_person_leave_the_rows_alone()
    {
        // visibility lives elsewhere
        await SeedPersonAsync();
        var before = Keys("p1");
        using (var db = New())
        {
            var p = db.People.Single(x => x.Id == "p1");
            p.IsClassified = true;
            p.IsTRUClassified = true;
            p.IsHRBClassified = true;
            p.IsArchived = true;
            p.IsDeleted = true;
            p.DeletedAt = DateTime.UtcNow;
            await db.SaveChangesAsync();
        }
        Assert.Empty(IndexCommands());
        Assert.Equal(before, Keys("p1"));

        using (var db = New())
        {
            var p = db.People.IgnoreQueryFilters().Single(x => x.Id == "p1");
            p.IsDeleted = false;
            p.DeletedAt = null;
            await db.SaveChangesAsync();
        }
        Assert.Empty(IndexCommands());
        Assert.Equal(before, Keys("p1"));
    }

    [Fact]
    public async Task Renaming_a_soft_deleted_person_still_rewrites_its_rows()
    {
        await SeedPersonAsync();
        using (var db = New())
        {
            var p = db.People.Single(x => x.Id == "p1");
            p.IsDeleted = true;
            p.Name = "Schmidt";
            await db.SaveChangesAsync();
        }

        Assert.Contains(Keys("p1"), k => k.Key == ColognePhonetic.Encode("Schmidt"));
    }

    [Fact]
    public async Task Retry_on_the_same_context_after_a_failed_save_keeps_working()
    {
        await SeedPersonAsync("p1", "Maier", p => p.CaseNumber = "FIB-P-DUP");
        await using var db = New();
        db.People.Add(Seed.Person("p2", "Other", p => p.CaseNumber = "FIB-P-DUP"));
        await Assert.ThrowsAnyAsync<DbUpdateException>(() => db.SaveChangesAsync());

        db.People.Local.Single(p => p.Id == "p2").CaseNumber = "FIB-P-OK";
        db.People.Single(p => p.Id == "p1").Name = "Schmidt";
        await db.SaveChangesAsync();

        Assert.Contains(Keys("p1"), k => k.Key == ColognePhonetic.Encode("Schmidt"));
        Assert.DoesNotContain(Keys("p1"), k => k.Key == ColognePhonetic.Encode("Maier"));
        Assert.NotEmpty(Keys("p2"));
    }
}
