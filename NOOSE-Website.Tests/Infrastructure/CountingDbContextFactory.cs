using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>Context factory over a test database that counts every successful SaveChanges.</summary>
public sealed class CountingDbContextFactory(SqliteTestContext ctx, DbContextOptions<AppDbContext>? options = null) : IDbContextFactory<AppDbContext>
{
    private int _created;

    public int Saves { get; private set; }

    /// <summary>Contexts handed out so far.</summary>
    public int Created => Volatile.Read(ref _created);

    public AppDbContext CreateDbContext()
    {
        Interlocked.Increment(ref _created);
        var db = options is null ? ctx.NewContext() : new AppDbContext(options);
        db.SavedChanges += (_, _) => Saves++;
        return db;
    }
}
