using System.Security.Claims;
using Microsoft.Extensions.Logging.Abstractions;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Recruiting;
using NOOSE_Website.Infrastructure.Chat;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Recruiting;
using NOOSE_Website.Models.Tests;
using NOOSE_Website.Services;
using NSubstitute;

namespace NOOSE_Website.Tests.Services.Integration;

/// <summary>Pool tests: draw, history, partial credit, rules and import.</summary>
public sealed class AgentTestPoolTests
{
    private static readonly DateTime Ts = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private static AgentTestService BuildAgentTests(SqliteTestContext ctx)
        => new(ctx.Factory, new AgentTestBroadcaster(), Substitute.For<INotificationService>(),
            new TrainingModuleService(ctx.Factory), NullLogger<AgentTestService>.Instance);

    private static BewerbungTestService BuildCatalog(SqliteTestContext ctx)
        => new(ctx.Factory, new BewerbungBroadcaster(), Substitute.For<INotificationService>(),
            Substitute.For<IApplicantDmNotifier>());

    private static ClaimsPrincipal Hrb()
        => ClaimsPrincipalBuilder.Agent("hrb1").WithRank(Rank.SpecialAgent).AsHrb().WithCodename("HRB-Alpha").Build();

    private static ClaimsPrincipal Taker(string id) => ClaimsPrincipalBuilder.Agent(id).WithRank(Rank.SpecialAgent)
        .WithCodename($"Codename-{id}").Build();

    private static void SeedAgents(SqliteTestContext ctx)
    {
        using var db = ctx.NewContext();
        db.Users.AddRange(
            Seed.Agent("hrb1", Rank.SpecialAgent, configure: a => a.IsHRB = true),
            Seed.Agent("a1", Rank.SpecialAgent));
        db.SaveChanges();
    }

    private static void AddChoice(AppDbContext db, string id, string? category, int sorting, bool keyed = true)
    {
        db.BewerbungTestQuestions.Add(new BewerbungTestQuestion
        {
            Id = id, TestId = "p1", Type = TestQuestionType.MultipleChoice, Prompt = $"Frage {id}", Sorting = sorting,
            Points = 1, Category = category, CreatedAt = Ts,
        });
        db.BewerbungTestOptions.AddRange(
            new BewerbungTestOption { Id = $"{id}-o1", QuestionId = id, Label = "Ja", IsCorrect = keyed, Sorting = 1, CreatedAt = Ts },
            new BewerbungTestOption { Id = $"{id}-o2", QuestionId = id, Label = "Nein", Sorting = 2, CreatedAt = Ts });
    }

    /// <summary>Nine keyed questions plus two undrawable ones; draws 4 + 2.</summary>
    private static void SeedPool(SqliteTestContext ctx)
    {
        using var db = ctx.NewContext();
        db.BewerbungTests.Add(new BewerbungTest
        {
            Id = "p1", Title = "Aufstieg", Usage = TestUsage.Intern, PassPercent = 50, CreatedAt = Ts,
        });
        var sorting = 0;
        for (var i = 1; i <= 6; i++)
        {
            AddChoice(db, $"r{i}", "Recht", ++sorting);
        }
        for (var i = 1; i <= 3; i++)
        {
            AddChoice(db, $"l{i}", "Logik", ++sorting);
        }
        AddChoice(db, "nokey", "Recht", ++sorting, keyed: false);
        AddChoice(db, "nocat", null, ++sorting);
        db.BewerbungTestDrawRules.AddRange(
            new BewerbungTestDrawRule { TestId = "p1", Category = "Recht", DrawCount = 4, Sorting = 1, CreatedAt = Ts },
            new BewerbungTestDrawRule { TestId = "p1", Category = "Logik", DrawCount = 2, Sorting = 2, CreatedAt = Ts });
        db.SaveChanges();
    }

    private static async Task<string> AssignAsync(AgentTestService svc, SqliteTestContext ctx)
    {
        await svc.AssignAsync("p1", new AgentTestTargets { AgentIds = ["a1"] }, null, Hrb());
        using var db = ctx.NewContext();
        return db.AgentTestAssignments.Single(a => a.AgentId == "a1" && a.GradedAt == null).Id;
    }

    private static List<TestAnswerInput> TickFirst(IEnumerable<string> questionIds)
        => questionIds.Select(q => new TestAnswerInput { QuestionId = q, SelectedOptionIds = [$"{q}-o1"] }).ToList();

    [Fact]
    public async Task Open_draws_per_rule_and_keeps_the_draw_on_a_second_open()
    {
        using var ctx = new SqliteTestContext();
        SeedAgents(ctx);
        SeedPool(ctx);
        var svc = BuildAgentTests(ctx);
        var id = await AssignAsync(svc, ctx);

        var first = await svc.OpenAsync(id, Taker("a1"));
        var second = await svc.OpenAsync(id, Taker("a1"));

        var ids = first!.Questions.Select(q => q.QuestionId).ToList();
        Assert.Equal(6, ids.Count);
        Assert.All(ids.Take(4), q => Assert.StartsWith("r", q));
        Assert.All(ids.Skip(4), q => Assert.StartsWith("l", q));
        Assert.DoesNotContain("nokey", ids);
        Assert.DoesNotContain("nocat", ids);
        Assert.Equal(ids, second!.Questions.Select(q => q.QuestionId));

        using var db = ctx.NewContext();
        var rows = db.AgentTestDrawnQuestions.Where(d => d.AssignmentId == id).OrderBy(d => d.Sorting).ToList();
        Assert.Equal(ids, rows.Select(r => r.QuestionId));
        Assert.All(rows, r => Assert.Equal(first.AttemptNumber, r.Attempt));
    }

    [Fact]
    public async Task Reset_draws_a_new_attempt_and_keeps_the_old_rows_as_history()
    {
        using var ctx = new SqliteTestContext();
        SeedAgents(ctx);
        SeedPool(ctx);
        var svc = BuildAgentTests(ctx);
        var id = await AssignAsync(svc, ctx);

        var first = await svc.OpenAsync(id, Taker("a1"));
        await svc.ResetAsync(id, "Neuer Versuch", Hrb());
        var second = await svc.OpenAsync(id, Taker("a1"));

        Assert.NotEqual(first!.AttemptNumber, second!.AttemptNumber);
        Assert.Equal(6, second.Questions.Count);
        using var db = ctx.NewContext();
        var attempts = db.AgentTestDrawnQuestions.Where(d => d.AssignmentId == id)
            .GroupBy(d => d.Attempt).Select(g => g.Count()).ToList();
        Assert.Equal(new[] { 6, 6 }, attempts);
    }

    [Fact]
    public async Task Evaluation_counts_only_the_drawn_questions_and_ignores_foreign_ids()
    {
        using var ctx = new SqliteTestContext();
        SeedAgents(ctx);
        SeedPool(ctx);
        var svc = BuildAgentTests(ctx);
        var id = await AssignAsync(svc, ctx);
        var view = await svc.OpenAsync(id, Taker("a1"));
        var drawn = view!.Questions.Select(q => q.QuestionId).ToList();
        var undrawn = new[] { "r1", "r2", "r3", "r4", "r5", "r6" }.First(q => !drawn.Contains(q));

        await svc.SubmitAsync(id, view.AttemptNumber, TickFirst(drawn.Append(undrawn)), Taker("a1"));

        var evaluation = await svc.GetEvaluationAsync(id, Hrb());
        Assert.Equal(6, evaluation!.MaxPoints);
        Assert.Equal(6, evaluation.TotalPoints);
        Assert.Equal(drawn.Order(), evaluation.Items.Select(i => i.QuestionId).Order());
        using var db = ctx.NewContext();
        Assert.DoesNotContain(db.AgentTestAnswers.Where(a => a.AssignmentId == id), a => a.QuestionId == undrawn);
    }

    [Fact]
    public async Task Partial_credit_awards_a_share_and_deducts_wrong_ticks()
    {
        using var ctx = new SqliteTestContext();
        SeedAgents(ctx);
        using (var db = ctx.NewContext())
        {
            db.BewerbungTests.Add(new BewerbungTest { Id = "p1", Title = "Aufstieg", Usage = TestUsage.Intern, CreatedAt = Ts });
            db.BewerbungTestQuestions.Add(new BewerbungTestQuestion
            {
                Id = "m1", TestId = "p1", Type = TestQuestionType.MultipleChoice, Prompt = "Welche stimmen?", Sorting = 1,
                Points = 3, AllowMultiple = true, PartialCredit = true, Category = "Mehrfach", CreatedAt = Ts,
            });
            db.BewerbungTestOptions.AddRange(
                new BewerbungTestOption { Id = "a", QuestionId = "m1", Label = "A", IsCorrect = true, Sorting = 1, CreatedAt = Ts },
                new BewerbungTestOption { Id = "b", QuestionId = "m1", Label = "B", IsCorrect = true, Sorting = 2, CreatedAt = Ts },
                new BewerbungTestOption { Id = "c", QuestionId = "m1", Label = "C", IsCorrect = true, Sorting = 3, CreatedAt = Ts },
                new BewerbungTestOption { Id = "d", QuestionId = "m1", Label = "D", Sorting = 4, CreatedAt = Ts });
            db.BewerbungTestDrawRules.Add(new BewerbungTestDrawRule
            {
                TestId = "p1", Category = "Mehrfach", DrawCount = 1, Sorting = 1, CreatedAt = Ts,
            });
            db.SaveChanges();
        }
        var svc = BuildAgentTests(ctx);
        var id = await AssignAsync(svc, ctx);
        var view = await svc.OpenAsync(id, Taker("a1"));

        await svc.SubmitAsync(id, view!.AttemptNumber,
            [new TestAnswerInput { QuestionId = "m1", SelectedOptionIds = ["a", "b", "d"] }], Taker("a1"));

        var evaluation = await svc.GetEvaluationAsync(id, Hrb());
        var item = Assert.Single(evaluation!.Items);
        Assert.Equal(1, item.AwardedPoints);
        Assert.False(item.EffectiveCorrect);
        Assert.Equal((1, 3), (evaluation.TotalPoints, evaluation.MaxPoints));

        await svc.SetAwardedPointsAsync(id, "m1", 3, Hrb());
        Assert.Equal(3, (await svc.GetEvaluationAsync(id, Hrb()))!.TotalPoints);
    }

    [Fact]
    public async Task Draw_rules_are_refused_for_shared_tests_duplicates_and_bad_counts()
    {
        using var ctx = new SqliteTestContext();
        SeedAgents(ctx);
        SeedPool(ctx);
        using (var db = ctx.NewContext())
        {
            db.BewerbungTests.Add(new BewerbungTest { Id = "both", Title = "Beides", Usage = TestUsage.Beide, CreatedAt = Ts });
            db.SaveChanges();
        }
        var catalog = BuildCatalog(ctx);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => catalog.SaveDrawRulesAsync("both", [new DrawRuleInput("Recht", 2)], Hrb()));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => catalog.SaveDrawRulesAsync("p1", [new DrawRuleInput("Recht", 2), new DrawRuleInput(" recht ", 1)], Hrb()));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => catalog.SaveDrawRulesAsync("p1", [new DrawRuleInput("Recht", 0)], Hrb()));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => catalog.UpdateUsageAsync("p1", TestUsage.Beide, null, null, Hrb()));

        await catalog.SaveDrawRulesAsync("p1", [new DrawRuleInput("Logik", 3)], Hrb());
        using var check = ctx.NewContext();
        var rule = Assert.Single(check.BewerbungTestDrawRules, r => r.TestId == "p1");
        Assert.Equal(("Logik", 3), (rule.Category, rule.DrawCount));
    }

    [Fact]
    public async Task Import_adds_only_complete_questions_with_category_and_section()
    {
        using var ctx = new SqliteTestContext();
        SeedAgents(ctx);
        SeedPool(ctx);
        var catalog = BuildCatalog(ctx);
        const string text = """
            1. Erfundene Frage eins
               a. Falsch
               b. Wahr - Richtig
            2. Erfundene Frage zwei
               a. Wahr - Richtig
               b. Auch wahr - Richtig
               c. Falsch
            3. Ohne Lösung
               a. Eins
               b. Zwei
            """;

        var added = await catalog.ImportQuestionsAsync("p1", "Neu", "Sachkunde", text, Hrb());

        Assert.Equal(2, added);
        using var db = ctx.NewContext();
        var imported = db.BewerbungTestQuestions
            .Where(q => q.TestId == "p1" && q.Category == "Neu").OrderBy(q => q.Sorting).ToList();
        Assert.Equal(2, imported.Count);
        Assert.All(imported, q => Assert.Equal("Sachkunde", q.Section));
        Assert.False(imported[0].AllowMultiple);
        Assert.Equal((true, true, 2), (imported[1].AllowMultiple, imported[1].PartialCredit, imported[1].Points));
        Assert.Equal(2, db.BewerbungTestOptions.Count(o => o.QuestionId == imported[1].Id && o.IsCorrect));
    }
}
