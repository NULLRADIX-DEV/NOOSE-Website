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

/// <summary>Question editor writes, the all-questions draw and the grading options.</summary>
public sealed class TestQuestionEditorTests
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

    /// <summary>Internal test p1: six law, three logic, one unkeyed and one uncategorized question.</summary>
    private static SqliteTestContext Seeded()
    {
        var ctx = new SqliteTestContext();
        using var db = ctx.NewContext();
        db.Users.AddRange(
            Seed.Agent("hrb1", Rank.SpecialAgent, configure: a => a.IsHRB = true),
            Seed.Agent("a1", Rank.SpecialAgent));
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
        db.SaveChanges();
        return ctx;
    }

    private static async Task<string> AssignAsync(AgentTestService svc, SqliteTestContext ctx)
    {
        await svc.AssignAsync("p1", new AgentTestTargets { AgentIds = ["a1"] }, null, Hrb());
        using var db = ctx.NewContext();
        return db.AgentTestAssignments.Single(a => a.AgentId == "a1" && a.GradedAt == null).Id;
    }

    private static TestQuestionInput Choice(string prompt, params (string Label, bool Correct)[] options) => new()
    {
        Type = TestQuestionType.MultipleChoice,
        Prompt = prompt,
        Options = options.Select(o => new TestOptionInput { Label = o.Label, IsCorrect = o.Correct }).ToList(),
    };

    [Fact]
    public async Task An_all_questions_rule_fills_up_after_the_category_rules()
    {
        using var ctx = Seeded();
        await BuildCatalog(ctx).SaveDrawRulesAsync("p1", [new DrawRuleInput("", 8), new DrawRuleInput("Logik", 3)], Hrb());
        var svc = BuildAgentTests(ctx);
        var id = await AssignAsync(svc, ctx);

        var ids = (await svc.OpenAsync(id, Taker("a1")))!.Questions.Select(q => q.QuestionId).ToList();

        Assert.Equal(10, ids.Count);
        Assert.All(ids.Take(3), q => Assert.StartsWith("l", q));
        Assert.Contains("nocat", ids);
        Assert.DoesNotContain("nokey", ids);
        Assert.Equal(ids.Count, ids.Distinct().Count());
    }

    [Fact]
    public async Task Only_one_all_questions_rule_is_allowed()
    {
        using var ctx = Seeded();
        var catalog = BuildCatalog(ctx);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => catalog.SaveDrawRulesAsync("p1", [new DrawRuleInput("", 2), new DrawRuleInput("  ", 1)], Hrb()));
        await catalog.SaveDrawRulesAsync("p1", [new DrawRuleInput(" ", 5)], Hrb());

        using var db = ctx.NewContext();
        var rule = Assert.Single(db.BewerbungTestDrawRules, r => r.TestId == "p1");
        Assert.Equal(("", 5), (rule.Category, rule.DrawCount));
    }

    [Fact]
    public async Task Save_question_creates_and_then_replaces_the_options_in_one_go()
    {
        using var ctx = Seeded();
        var catalog = BuildCatalog(ctx);
        var input = Choice("  Neue Frage  ", ("A", true), ("B", true), ("   ", false), ("C", false));
        input.Points = 2;
        input.AllowMultiple = true;
        input.PartialCredit = true;
        input.Category = " Recht ";

        var id = await catalog.SaveQuestionAsync("p1", null, input, Hrb());

        using (var db = ctx.NewContext())
        {
            var q = db.BewerbungTestQuestions.Single(x => x.Id == id);
            Assert.Equal(("Neue Frage", "Recht", 2, true, true), (q.Prompt, q.Category, q.Points, q.AllowMultiple, q.PartialCredit));
            Assert.Equal(12, q.Sorting);
            Assert.Equal(["A", "B", "C"],
                db.BewerbungTestOptions.Where(o => o.QuestionId == id).OrderBy(o => o.Sorting).Select(o => o.Label).ToList());
        }

        var edit = (await catalog.GetEditModelAsync("p1", Hrb()))!.Questions.Single(q => q.Question.Id == id);
        var change = TestQuestionInput.From(edit);
        change.AllowMultiple = false;
        change.Options.RemoveAt(1);
        change.Options[0].IsCorrect = false;
        change.Options.Add(new TestOptionInput { Label = "D", IsCorrect = true });
        change.Options.Add(new TestOptionInput { Id = "r1-o1", Label = "Fremd" });

        Assert.Equal(id, await catalog.SaveQuestionAsync("p1", id, change, Hrb()));

        using var check = ctx.NewContext();
        var after = check.BewerbungTestQuestions.Single(x => x.Id == id);
        Assert.Equal((false, false), (after.AllowMultiple, after.PartialCredit));
        var options = check.BewerbungTestOptions.Where(o => o.QuestionId == id).OrderBy(o => o.Sorting).ToList();
        Assert.Equal(["A", "C", "D", "Fremd"], options.Select(o => o.Label).ToList());
        Assert.Equal(edit.Options[0].Id, options[0].Id);
        Assert.Equal([false, false, true, false], options.Select(o => o.IsCorrect).ToList());
        Assert.Equal("Ja", check.BewerbungTestOptions.Single(o => o.Id == "r1-o1").Label);
    }

    [Fact]
    public async Task Save_question_refuses_an_empty_prompt_one_answer_and_a_foreign_test()
    {
        using var ctx = Seeded();
        var catalog = BuildCatalog(ctx);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => catalog.SaveQuestionAsync("p1", null, Choice(" ", ("A", true), ("B", false)), Hrb()));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => catalog.SaveQuestionAsync("p1", null, Choice("Frage", ("A", true)), Hrb()));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => catalog.SaveQuestionAsync("other", "r1", Choice("Frage", ("A", true), ("B", false)), Hrb()));

        var yesNo = new TestQuestionInput { Type = TestQuestionType.YesNo, Prompt = "Ja?", CorrectYesNo = true };
        yesNo.Options.Add(new TestOptionInput { Label = "X" });
        var id = await catalog.SaveQuestionAsync("p1", null, yesNo, Hrb());

        using var db = ctx.NewContext();
        Assert.True(db.BewerbungTestQuestions.Single(q => q.Id == id).CorrectYesNo);
        Assert.Empty(db.BewerbungTestOptions.Where(o => o.QuestionId == id));
    }

    [Fact]
    public async Task Read_only_supervision_cannot_save_move_or_copy()
    {
        using var ctx = Seeded();
        var catalog = BuildCatalog(ctx);
        var reader = ClaimsPrincipalBuilder.Agent("tl").WithRank(Rank.Director).AsTeamLead().Build();

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => catalog.SaveQuestionAsync("p1", null, Choice("Frage", ("A", true), ("B", false)), reader));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => catalog.MoveQuestionAsync("r2", -1, reader));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => catalog.DuplicateQuestionAsync("r2", reader));
    }

    [Fact]
    public async Task Move_and_duplicate_keep_a_gapless_order()
    {
        using var ctx = Seeded();
        var catalog = BuildCatalog(ctx);

        await catalog.MoveQuestionAsync("r2", -1, Hrb());
        await catalog.MoveQuestionAsync("r2", -1, Hrb());
        var copy = await catalog.DuplicateQuestionAsync("r1", Hrb());

        using var db = ctx.NewContext();
        var order = db.BewerbungTestQuestions.Where(q => q.TestId == "p1").OrderBy(q => q.Sorting).ToList();
        Assert.Equal(["r2", "r1", copy, "r3"], order.Take(4).Select(q => q.Id).ToList());
        Assert.Equal(Enumerable.Range(1, order.Count).ToList(), order.Select(q => q.Sorting).ToList());
        Assert.Equal("Frage r1", order[2].Prompt);
        Assert.Equal(2, db.BewerbungTestOptions.Count(o => o.QuestionId == copy));
    }

    [Fact]
    public async Task Catalog_rows_count_questions_points_and_draw_size()
    {
        using var ctx = Seeded();
        var catalog = BuildCatalog(ctx);
        await catalog.SaveDrawRulesAsync("p1", [new DrawRuleInput("Recht", 4), new DrawRuleInput("Logik", 2)], Hrb());

        var row = Assert.Single(await catalog.GetCatalogAsync(Hrb()));

        // eleven in the pool, six in an attempt
        Assert.Equal((11, 6, 6, (int?)6), (row.QuestionCount, row.LeastPoints, row.MaxPoints, row.DrawCount));
    }

    [Fact]
    public async Task Catalog_rows_without_a_draw_count_every_question()
    {
        using var ctx = Seeded();

        var row = Assert.Single(await BuildCatalog(ctx).GetCatalogAsync(Hrb()));

        Assert.Equal((11, 11, 11, (int?)null), (row.QuestionCount, row.LeastPoints, row.MaxPoints, row.DrawCount));
    }

    [Theory]
    [InlineData("", 4)]
    [InlineData("Recht", 3)]
    [InlineData("Recht", 40)]
    public async Task The_catalog_promises_what_the_grading_sums(string category, int count)
    {
        using var ctx = Seeded();
        using (var db = ctx.NewContext())
        {
            // unequal points make the draw matter
            var weight = 1;
            foreach (var question in db.BewerbungTestQuestions.OrderBy(q => q.Sorting))
            {
                question.Points = weight++;
            }
            db.SaveChanges();
        }
        var catalog = BuildCatalog(ctx);
        await catalog.SaveDrawRulesAsync("p1", [new DrawRuleInput(category, count)], Hrb());
        var row = Assert.Single(await catalog.GetCatalogAsync(Hrb()));
        var svc = BuildAgentTests(ctx);
        var id = await AssignAsync(svc, ctx);

        var view = (await svc.OpenAsync(id, Taker("a1")))!;
        await svc.SubmitAsync(id, view.AttemptNumber, view.Questions
            .Select(q => new TestAnswerInput { QuestionId = q.QuestionId, SelectedOptionIds = [$"{q.QuestionId}-o1"] }).ToList(), Taker("a1"));
        var evaluation = (await svc.GetEvaluationAsync(id, Hrb()))!;

        Assert.Equal(row.DrawCount, view.Questions.Count);
        Assert.InRange(evaluation.MaxPoints, row.LeastPoints, row.MaxPoints);
    }

    [Fact]
    public async Task Evaluation_lists_each_option_with_key_and_tick()
    {
        using var ctx = Seeded();
        var svc = BuildAgentTests(ctx);
        var id = await AssignAsync(svc, ctx);
        var view = (await svc.OpenAsync(id, Taker("a1")))!;
        var answers = view.Questions
            .Select(q => new TestAnswerInput { QuestionId = q.QuestionId, SelectedOptionIds = [$"{q.QuestionId}-o2"] })
            .ToList();
        await svc.SubmitAsync(id, view.AttemptNumber, answers, Taker("a1"));

        var item = (await svc.GetEvaluationAsync(id, Hrb()))!.Items.First(i => i.QuestionId == "r1");

        Assert.Equal([("Ja", true, false), ("Nein", false, true)],
            item.Options!.Select(o => (o.Label, o.IsCorrect, o.Ticked)).ToList());
        Assert.Equal("Recht", item.Category);
    }
}
