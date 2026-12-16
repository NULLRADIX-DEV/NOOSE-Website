using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Tests.Infrastructure;

namespace NOOSE_Website.Tests.Authorization;

public sealed class AgentSessionCheckTests : IDisposable
{
    private readonly SqliteTestContext _ctx = new();
    private readonly IOptions<IdentityOptions> _options = Options.Create(new IdentityOptions());

    public void Dispose() => _ctx.Dispose();

    private string Add(AgentStatus status, string id = "a1", string stamp = "stamp-1")
    {
        using var db = _ctx.NewContext();
        db.Users.Add(Seed.Agent(id, status: status, configure: a => a.SecurityStamp = stamp));
        db.SaveChanges();
        return id;
    }

    private ClaimsPrincipal Cookie(string id, string stamp = "stamp-1")
        => new(new ClaimsIdentity(
        [
            new Claim(_options.Value.ClaimsIdentity.UserIdClaimType, id),
            new Claim(_options.Value.ClaimsIdentity.SecurityStampClaimType, stamp),
        ], "test"));

    private AgentSessionCheck Check(IDbContextFactory<AppDbContext>? factory = null, ILogger<AgentSessionCheck>? logger = null)
        => new(factory ?? _ctx.Factory, _options, logger ?? NullLogger<AgentSessionCheck>.Instance);

    [Fact]
    public async Task Active_agent_with_matching_stamp_is_valid()
        => Assert.True(await Check().IsValidAsync(Cookie(Add(AgentStatus.Active))));

    [Fact]
    public async Task Blocked_agent_is_invalid_within_one_check()
        => Assert.False(await Check().IsValidAsync(Cookie(Add(AgentStatus.Blocked))));

    [Fact]
    public async Task Changed_stamp_is_invalid()
    {
        var id = Add(AgentStatus.Active, stamp: "rotated");
        Assert.False(await Check().IsValidAsync(Cookie(id, "stamp-1")));
    }

    [Theory]
    [InlineData(AgentStatus.Applicant)]
    [InlineData(AgentStatus.Civilian)]
    public async Task Applicant_and_citizen_keep_their_session(AgentStatus status)
        => Assert.True(await Check().IsValidAsync(Cookie(Add(status))));

    [Theory]
    [InlineData(AgentStatus.Pending)]
    [InlineData(AgentStatus.Terminated)]
    public async Task Statuses_without_access_are_invalid(AgentStatus status)
        => Assert.False(await Check().IsValidAsync(Cookie(Add(status))));

    [Fact]
    public async Task Missing_agent_is_invalid()
        => Assert.False(await Check().IsValidAsync(Cookie("ghost")));

    [Fact]
    public async Task Cookie_without_stamp_claim_is_invalid()
    {
        var id = Add(AgentStatus.Active);
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(_options.Value.ClaimsIdentity.UserIdClaimType, id)], "test"));
        Assert.False(await Check().IsValidAsync(principal));
    }

    [Fact]
    public async Task Demo_principal_is_always_valid()
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(AgentClaimTypes.IsDemo, "true")], "demo"));
        Assert.True(await Check().IsValidAsync(principal));
    }

    [Fact]
    public async Task Database_fault_keeps_the_session()
        => Assert.True(await Check(new ThrowingFactory()).IsValidAsync(Cookie("a1")));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Database_fault_keeps_the_session_only_until_the_database_is_back(bool removed)
    {
        var id = Add(AgentStatus.Active);
        var factory = new SwitchableFactory(_ctx) { Down = true };
        var check = Check(factory);
        Assert.True(await check.IsValidAsync(Cookie(id)));

        // barred during outage
        using (var db = _ctx.NewContext())
        {
            var agent = db.Users.Single(a => a.Id == id);
            if (removed)
            {
                db.Users.Remove(agent);
            }
            else
            {
                agent.Status = AgentStatus.Blocked;
            }
            db.SaveChanges();
        }
        Assert.True(await check.IsValidAsync(Cookie(id)));

        factory.Down = false;
        Assert.False(await check.IsValidAsync(Cookie(id)));
    }

    [Fact]
    public async Task Database_fault_logs_a_warning_without_the_agent()
    {
        var logger = new ListLogger();

        await Check(new ThrowingFactory(), logger).IsValidAsync(Cookie("agent-7731"));

        var entry = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.DoesNotContain("agent-7731", entry.Message, StringComparison.Ordinal);
        Assert.Null(entry.Exception);
    }

    [Fact]
    public async Task Cancelled_check_logs_nothing()
    {
        var logger = new ListLogger();
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();

        Assert.True(await Check(new ThrowingFactory(), logger).IsValidAsync(Cookie("a1"), cancelled.Token));

        Assert.Empty(logger.Entries);
    }

    [Fact]
    public async Task Check_reads_one_row_without_the_full_agent()
    {
        var id = Add(AgentStatus.Active);
        var counter = new CountingCommandInterceptor();
        var factory = new InterceptedFactory(_ctx, counter);

        await Check(factory).IsValidAsync(Cookie(id));

        var sql = Assert.Single(counter.Commands);
        Assert.Contains("Status", sql, StringComparison.Ordinal);
        Assert.Contains("SecurityStamp", sql, StringComparison.Ordinal);
        Assert.DoesNotContain("Navigation", sql, StringComparison.Ordinal);
        Assert.DoesNotContain("Beschreibung", sql, StringComparison.Ordinal);
        Assert.DoesNotContain("Codename", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void Documented_times_are_the_agreed_ones()
    {
        Assert.Equal(TimeSpan.FromSeconds(30), AuthTimings.CookieValidation);
        Assert.Equal(TimeSpan.FromSeconds(30), AuthTimings.CircuitValidation);
        Assert.True(AuthTimings.CookieValidation >= AuthTimings.CircuitValidation);
    }

    private sealed class ThrowingFactory : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext() => throw new InvalidOperationException("db down");
    }

    private sealed class SwitchableFactory(SqliteTestContext ctx) : IDbContextFactory<AppDbContext>
    {
        public bool Down { get; set; }

        public AppDbContext CreateDbContext() => Down ? throw new InvalidOperationException("db down") : ctx.NewContext();
    }

    private sealed class ListLogger : ILogger<AgentSessionCheck>
    {
        public List<(LogLevel Level, string Message, Exception? Exception)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
            => Entries.Add((logLevel, formatter(state, exception), exception));
    }

    private sealed class InterceptedFactory(SqliteTestContext ctx, CountingCommandInterceptor counter)
        : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext() => new(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(ctx.Connection).AddInterceptors(counter).Options);
    }
}
