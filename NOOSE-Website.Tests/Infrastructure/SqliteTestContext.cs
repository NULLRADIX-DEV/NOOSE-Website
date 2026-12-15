using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using NOOSE_Website.Data;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>Owns one open in-memory SQLite connection and hands out contexts against it.</summary>
public sealed class SqliteTestContext : IDisposable
{
    private readonly SqliteConnection _connection;

    public SqliteTestContext(IEnumerable<IInterceptor>? interceptors = null)
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        // The production database is MySQL; these tests exercise service logic, not referential
        // integrity, so relax FK enforcement (EF's Sqlite provider turns it on by default) to allow
        // seeding partial object graphs.
        using (var pragma = _connection.CreateCommand())
        {
            pragma.CommandText = "PRAGMA foreign_keys = OFF;";
            pragma.ExecuteNonQuery();
        }

        var builder = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .ConfigureWarnings(w => w.Ignore(RelationalEventId.AmbientTransactionWarning));
        if (interceptors is not null)
        {
            builder.AddInterceptors(interceptors);
        }
        Options = builder.Options;

        using var db = new AppDbContext(Options);
        db.Database.EnsureCreated();

        Factory = new TestDbContextFactory(Options);
    }

    public DbContextOptions<AppDbContext> Options { get; }

    /// <summary>The shared connection, for tests that need their own options (e.g. with interceptors attached).</summary>
    public SqliteConnection Connection => _connection;

    /// <summary>Factory mirroring the production `IDbContextFactory` injection pattern.</summary>
    public TestDbContextFactory Factory { get; }

    /// <summary>Short-lived context on the shared in-memory database.</summary>
    public AppDbContext NewContext() => new(Options);

    public void Dispose() => _connection.Dispose();
}

/// <summary>Test double for the injected `IDbContextFactory&lt;AppDbContext&gt;`.</summary>
public sealed class TestDbContextFactory(DbContextOptions<AppDbContext> options) : IDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext() => new(options);
}
