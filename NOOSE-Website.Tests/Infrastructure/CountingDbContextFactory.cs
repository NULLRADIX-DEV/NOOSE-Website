using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Data;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>Context factory over a test database that counts every successful SaveChanges.</summary>
public sealed class CountingDbContextFactory(SqliteTestContext ctx, DbContextOptions<AppDbContext>? options = null) : IDbContextFactory<AppDbContext>
{
    public int Saves { get; private set; }

    public AppDbContext CreateDbContext()
    {
        var db = options is null ? ctx.NewContext() : new AppDbContext(options);
        db.SavedChanges += (_, _) => Saves++;
        return db;
    }
}
