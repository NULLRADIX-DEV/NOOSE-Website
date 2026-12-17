using NOOSE_Website.Infrastructure.Audit;
using NOOSE_Website.Tests.Infrastructure;

namespace NOOSE_Website.Tests.Infrastructure; // avoids Data shadowing

public sealed class AccessLogIndexTests : IDisposable
{
    private readonly SqliteTestContext _ctx = new();

    public void Dispose() => _ctx.Dispose();

    private List<string[]> Indexes()
    {
        using var db = _ctx.NewContext();
        return db.Model.FindEntityType(typeof(AccessLog))!.GetIndexes()
            .Select(i => i.Properties.Select(p => p.Name).ToArray())
            .ToList();
    }

    [Fact]
    public void Window_index_covers_the_cockpit_read()
    {
        var expected = new[]
        {
            nameof(AccessLog.Timestamp), nameof(AccessLog.AgentId), nameof(AccessLog.AgentName),
            nameof(AccessLog.EntityType), nameof(AccessLog.EntityId),
        };

        Assert.Contains(Indexes(), i => i.SequenceEqual(expected));
    }

    [Fact]
    public void Single_timestamp_index_is_gone()
    {
        Assert.DoesNotContain(Indexes(), i => i.SequenceEqual(new[] { nameof(AccessLog.Timestamp) }));
    }

    [Fact]
    public void Window_index_has_a_short_explicit_name()
    {
        using var db = _ctx.NewContext();
        var index = db.Model.FindEntityType(typeof(AccessLog))!.GetIndexes()
            .Single(i => i.Properties.Count == 5 && i.Properties[0].Name == nameof(AccessLog.Timestamp));

        Assert.Equal("IX_ZugriffsLogs_Fenster", index.GetDatabaseName());
        Assert.True(index.GetDatabaseName()!.Length <= 64);
    }
}
