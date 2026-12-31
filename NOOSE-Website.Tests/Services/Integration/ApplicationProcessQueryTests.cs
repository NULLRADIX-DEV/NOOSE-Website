using System.Security.Claims;
using System.Text.Json;
using NOOSE_Website.Data.Entities.Recruiting;
using NOOSE_Website.Infrastructure.Chat;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Recruiting;
using NOOSE_Website.Services;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>What the test builder and the blind queue read.</summary>
public sealed class ApplicationProcessQueryTests
{
    private static ClaimsPrincipal Staff()
        => ClaimsPrincipalBuilder.Agent("hrb1").AsHrb().WithCodename("HRB-Alpha").Build();

    private static BewerbungTestService Build(IDbContextFactory<NOOSE_Website.Data.AppDbContext> factory)
        => new(factory, new BewerbungBroadcaster(), Substitute.For<INotificationService>(), Substitute.For<IApplicantDmNotifier>());

    private static async Task<int> EditModelCommandsAsync(int questions)
    {
        using var ctx = new SqliteTestContext();
        await using (var db = ctx.NewContext())
        {
            db.BewerbungTests.Add(new BewerbungTest { Id = "t1", Title = "Pool" });
            for (var i = 0; i < questions; i++)
            {
                db.BewerbungTestQuestions.Add(new BewerbungTestQuestion
                {
                    Id = $"q{i}", TestId = "t1", Type = TestQuestionType.MultipleChoice, Prompt = $"Frage {i}", Sorting = i,
                });
                db.BewerbungTestOptions.Add(new BewerbungTestOption { Id = $"o{i}", QuestionId = $"q{i}", Label = "Ja", Sorting = 1 });
            }
            await db.SaveChangesAsync();
        }
        var counter = new QueryCounter();
        var model = await Build(counter.FactoryFor(ctx)).GetEditModelAsync("t1", Staff());

        Assert.Equal(questions, model!.Questions.Count);
        return counter.Commands;
    }

    [Fact]
    public async Task A_large_pool_costs_no_more_queries_than_a_small_one()
        => Assert.Equal(await EditModelCommandsAsync(1), await EditModelCommandsAsync(500));

    [Fact]
    public async Task The_blind_queue_names_nobody()
    {
        using var ctx = new SqliteTestContext();
        await using (var db = ctx.NewContext())
        {
            db.Bewerbungen.Add(new Bewerbung
            {
                Id = "application-secret", ApplicantUserId = "user-secret", Name = "Nora Verborgen",
                CaseNumber = "FIB-B-2026-9999", Status = BewerbungStatus.ImTest, SubmittedAt = DateTime.UtcNow,
            });
            db.BewerbungTests.Add(new BewerbungTest { Id = "t1", Title = "Eignung" });
            db.BewerbungTestAssignments.Add(new BewerbungTestAssignment
            {
                Id = "attempt1", BewerbungId = "application-secret", TestId = "t1", CompletedAt = DateTime.UtcNow,
            });
            await db.SaveChangesAsync();
        }

        var queue = await Build(ctx.Factory).GetBlindQueueAsync(Staff());

        var shown = JsonSerializer.Serialize(queue) + JsonSerializer.Serialize(queue.Select(ApplicationProcess.Submission))
            + string.Concat(queue.Select(s => ApplicationProcess.Submission(s).Scene!.ToAttribute()));
        Assert.Single(queue);
        foreach (var secret in new[] { "Verborgen", "FIB-B-2026-9999", "application-secret", "user-secret" })
        {
            Assert.DoesNotContain(secret, shown, StringComparison.Ordinal);
        }
    }
}
