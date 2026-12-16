using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;

namespace NOOSE_Website.Services;

/// <summary>Pages locked for an agent by their running internal test attempts.</summary>
/// <param name="AssignmentId">The attempt to send the agent back to.</param>
/// <param name="TestTitle">Shown in the notice.</param>
/// <param name="Keys">Locked nav keys of all running attempts together.</param>
public sealed record TestLock(string AssignmentId, string TestTitle, IReadOnlyList<string> Keys)
{
    public IReadOnlyList<string> Routes { get; } = TestLockRules.Routes(Keys);

    public IReadOnlyList<string> Labels { get; } = TestLockRules.Labels(Keys);

    public bool Blocks(string? path) => TestLockRules.IsBlocked(path, Routes);

    /// <summary>Earliest deadline plus submit grace among the running attempts; null when none carries a limit.</summary>
    public DateTime? ReleasesAt { get; init; }
}

/// <summary>Reads the page lock of a running internal test; pages, search, FIBI and the bot all ask here.</summary>
public interface ITestLockService
{
    /// <summary>The viewer's own lock, or null when no running attempt locks anything.</summary>
    Task<TestLock?> GetActiveAsync(ClaimsPrincipal actor, CancellationToken cancellationToken = default);

    Task<TestLock?> GetActiveForAgentAsync(string? agentId, CancellationToken cancellationToken = default);
}

/// <inheritdoc cref="ITestLockService" />
/// <remarks>Started and not handed in counts as running, through the submit grace, the same window in which
/// answers are still accepted. Not cached: a lock must start with the first question and end with the hand-in.</remarks>
public class TestLockService(IDbContextFactory<AppDbContext> dbFactory, TimeProvider? clock = null) : ITestLockService
{
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;

    public Task<TestLock?> GetActiveAsync(ClaimsPrincipal actor, CancellationToken cancellationToken = default)
        => actor.Identity?.IsAuthenticated == true
            ? GetActiveForAgentAsync(actor.GetAgentId(), cancellationToken)
            : Task.FromResult<TestLock?>(null);

    public async Task<TestLock?> GetActiveForAgentAsync(string? agentId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(agentId))
        {
            return null;
        }
        var openFrom = _clock.GetUtcNow().UtcDateTime - TestDeadline.SubmitGrace;
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var running = await Running(db, agentId, openFrom).ToListAsync(cancellationToken);

        var keys = running.SelectMany(r => TestLockRules.Parse(r.BlockedPages)).Distinct(StringComparer.Ordinal).ToList();
        if (keys.Count == 0)
        {
            return null;
        }
        var first = running.OrderBy(r => r.StartedAt).First();
        return new TestLock(first.Id, first.Title, keys)
        {
            ReleasesAt = running.Where(r => r.DeadlineAt is not null).Select(r => r.DeadlineAt + TestDeadline.SubmitGrace).Min(),
        };
    }

    /// <summary>Started, not handed in and inside the grace, joined to a test that locks pages.</summary>
    public static IQueryable<RunningAttempt> Running(AppDbContext db, string agentId, DateTime openFrom)
        => db.AgentTestAssignments.AsNoTracking()
            .Where(a => a.AgentId == agentId && a.StartedAt != null && a.CompletedAt == null
                && (a.DeadlineAt == null || a.DeadlineAt > openFrom))
            .Join(db.BewerbungTests.Where(t => t.BlockedPages != null), a => a.TestId, t => t.Id,
                (a, t) => new RunningAttempt(a.Id, a.StartedAt, t.Title, t.BlockedPages, a.DeadlineAt));

    /// <summary>A running attempt and the test whose pages it locks.</summary>
    public sealed record RunningAttempt(string Id, DateTime? StartedAt, string Title, string? BlockedPages, DateTime? DeadlineAt);
}
