using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Infrastructure.Audit;
using NOOSE_Website.Data.Entities.People;
using NOOSE_Website.Infrastructure.CurrentUser;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Integration tests for <see cref="RecordOpenService"/> against in-memory SQLite.</summary>
public sealed class RecordOpenServiceTests : IDisposable
{
    private static readonly CurrentUserInfo Falke = new("agent-1", "Falke", false, false, false);
    private static readonly ViewerScope Leader = new(true, true, "agent-1", null);
    private static readonly ViewerScope Plain = new(false, false, "agent-1", null);

    private readonly SqliteTestContext _ctx = new();

    private sealed record Head(string Name);

    private static ICurrentUserService User(CurrentUserInfo info)
    {
        var svc = Substitute.For<ICurrentUserService>();
        svc.GetAsync().Returns(info);
        return svc;
    }

    private RecordOpenService NewService(IAccessLogService accessLog)
        => new(accessLog, _ctx.Factory, new RecordOpenOptions(MaxConcurrency: 1));

    private RecordOpenService NewRealService(CurrentUserInfo user)
        => NewService(new AccessLogService(_ctx.Factory, User(user)));

    private void Seed(params Person[] people)
    {
        using var db = _ctx.NewContext();
        db.People.AddRange(people);
        db.SaveChanges();
    }

    private static Task<Head?> LoadHead(CancellationToken ct) => Task.FromResult<Head?>(new Head("head"));

    [Fact]
    public async Task Visible_record_writes_exactly_one_row_and_returns_head()
    {
        Seed(Infrastructure.Seed.Person("p-1"));

        var result = await NewRealService(Falke).OpenAsync("Person", "p-1", Leader, LoadHead);

        Assert.Equal("head", result.Head?.Name);
        using var check = _ctx.NewContext();
        var row = Assert.Single(await check.AccessLogs.ToListAsync());
        Assert.Equal("Person", row.EntityType);
        Assert.Equal("p-1", row.EntityId);
        Assert.Equal("agent-1", row.AgentId);
    }

    [Theory]
    [InlineData("classified")]
    [InlineData("partner")]
    [InlineData("deleted")]
    [InlineData("unknown")]
    public async Task Hidden_record_writes_no_row_and_returns_no_head(string kind)
    {
        Seed(
            Infrastructure.Seed.Person("p-vs", configure: p => p.IsClassified = true),
            Infrastructure.Seed.Person("p-open"),
            Infrastructure.Seed.Person("p-gone", configure: p => p.IsDeleted = true));
        var (id, scope) = kind switch
        {
            "classified" => ("p-vs", Plain),
            "partner" => ("p-open", new ViewerScope(false, false, "agent-1", PartnerAgency.LSPD)),
            "deleted" => ("p-gone", Leader),
            _ => ("p-missing", Leader),
        };

        using (var seedDb = _ctx.NewContext())
        {
            seedDb.AccessLogs.Add(new AccessLog { Timestamp = DateTime.UtcNow.AddDays(-3), AgentId = "agent-1", AgentName = "Falke", EntityType = "Person", EntityId = id });
            seedDb.SaveChanges();
        }

        var result = await NewRealService(Falke).OpenAsync("Person", id, scope, LoadHead);

        Assert.Null(result.Head);
        Assert.Null(result.PreviousVisit);
        using var check = _ctx.NewContext();
        Assert.Single(await check.AccessLogs.ToListAsync());
    }

    [Fact]
    public async Task Log_failure_withholds_the_head()
    {
        Seed(Infrastructure.Seed.Person("p-1"));
        var accessLog = Substitute.For<IAccessLogService>();
        accessLog.LogViewAsync(default!, default!, default).ReturnsForAnyArgs(Task.FromException(new InvalidOperationException("log down")));
        var headStarted = false;

        var open = NewService(accessLog).OpenAsync("Person", "p-1", Leader, ct =>
        {
            headStarted = true;
            return Task.FromResult<Head?>(new Head("head"));
        });

        await Assert.ThrowsAsync<InvalidOperationException>(() => open);
        Assert.True(headStarted);
    }

    [Fact]
    public async Task Head_is_not_returned_before_the_log_row_exists()
    {
        Seed(Infrastructure.Seed.Person("p-1"));
        var release = new TaskCompletionSource();
        var logEntered = new TaskCompletionSource();
        var headDone = new TaskCompletionSource();
        var accessLog = Substitute.For<IAccessLogService>();
        accessLog.LogViewAsync(default!, default!, default).ReturnsForAnyArgs(_ =>
        {
            logEntered.SetResult();
            return release.Task;
        });

        var open = NewService(accessLog).OpenAsync("Person", "p-1", Leader, ct =>
        {
            headDone.SetResult();
            return Task.FromResult<Head?>(new Head("head"));
        });

        // both parts have started and the head is finished, only the log write is still pending
        await Task.WhenAll(logEntered.Task, headDone.Task).WaitAsync(TimeSpan.FromSeconds(10));
        Assert.False(open.IsCompleted);
        await accessLog.Received(1).LogViewAsync("Person", "p-1", Arg.Any<CancellationToken>());
        release.SetResult();
        Assert.Equal("head", (await open).Head?.Name);
    }

    [Fact]
    public async Task Previous_visit_ignores_a_row_of_the_current_session()
    {
        Seed(Infrastructure.Seed.Person("p-1"));
        var earlier = DateTime.UtcNow.AddDays(-3);
        using (var db = _ctx.NewContext())
        {
            db.AccessLogs.Add(new AccessLog { Timestamp = earlier.AddHours(-1), AgentId = "agent-1", AgentName = "Falke", EntityType = "Person", EntityId = "p-1" });
            db.AccessLogs.Add(new AccessLog { Timestamp = earlier, AgentId = "agent-1", AgentName = "Falke", EntityType = "Person", EntityId = "p-1" });
            // stands in for the row the other tab or the circuit pass wrote a moment ago
            db.AccessLogs.Add(new AccessLog { Timestamp = DateTime.UtcNow, AgentId = "agent-1", AgentName = "Falke", EntityType = "Person", EntityId = "p-1" });
            db.SaveChanges();
        }

        var result = await NewRealService(Falke).OpenAsync("Person", "p-1", Leader, LoadHead);

        Assert.Equal(earlier, result.PreviousVisit);
        using var check = _ctx.NewContext();
        Assert.Equal(4, await check.AccessLogs.CountAsync());
    }

    [Fact]
    public async Task Demo_visitor_gets_no_previous_visit()
    {
        Seed(Infrastructure.Seed.Person("p-1"));
        using (var db = _ctx.NewContext())
        {
            db.AccessLogs.Add(new AccessLog { Timestamp = DateTime.UtcNow.AddDays(-3), AgentId = "demo-agent", AgentName = "Demo", EntityType = "Person", EntityId = "p-1" });
            db.SaveChanges();
        }
        var demo = new CurrentUserInfo("demo-agent", "Demo", false, false, IsDemo: true);

        var result = await NewRealService(demo).OpenAsync("Person", "p-1", Leader, LoadHead);

        Assert.Null(result.PreviousVisit);
    }

    public void Dispose() => _ctx.Dispose();
}
