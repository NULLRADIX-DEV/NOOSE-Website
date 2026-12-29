using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NOOSE_Website.Authorization;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities.Recruiting;
using NOOSE_Website.Infrastructure.Chat;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Recruiting;

namespace NOOSE_Website.Services;

/// <inheritdoc cref="IBewerbungTestService" />
public class BewerbungTestService(
    IDbContextFactory<AppDbContext> dbFactory,
    BewerbungBroadcaster broadcaster,
    INotificationService notifications,
    IApplicantDmNotifier applicantMessages) : IBewerbungTestService
{
    private const int MaxCategoryLength = 100;
    private const int MaxDrawRules = 20;
    private const int MaxOptionLength = 500;
    private const int MaxOptions = 20;
    private const int MaxPoints = 100;

    public async Task<List<BewerbungTest>> GetTestsAsync(ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireStaffing(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.BewerbungTests.AsNoTracking()
            .OrderBy(t => t.Sorting).ThenBy(t => t.Title)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<TestCatalogRow>> GetCatalogAsync(ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireStaffing(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var tests = await db.BewerbungTests.AsNoTracking()
            .OrderBy(t => t.Sorting).ThenBy(t => t.Title)
            .ToListAsync(cancellationToken);
        var questions = (await db.BewerbungTestQuestions.AsNoTracking()
                .Select(q => new
                {
                    q.TestId, q.Id, q.Category, q.Type, q.CorrectYesNo, q.Points,
                    Keyed = db.BewerbungTestOptions.Any(o => o.QuestionId == q.Id && o.IsCorrect),
                })
                .ToListAsync(cancellationToken))
            .ToLookup(q => q.TestId, q => (Question: new DrawCandidate(q.Id, q.Category, TestQuestionChecks.Drawable(q.Type, q.Keyed, q.CorrectYesNo)), q.Points),
                StringComparer.Ordinal);
        var draws = (await db.BewerbungTestDrawRules.AsNoTracking()
                .Select(r => new { r.TestId, r.Category, r.DrawCount })
                .ToListAsync(cancellationToken))
            .ToLookup(r => r.TestId, r => new DrawRuleSpec(r.Category, r.DrawCount), StringComparer.Ordinal);
        return tests.Select(t =>
        {
            var pool = questions[t.Id].ToList();
            var rules = draws[t.Id].ToList();
            var worth = TestQuestionDraw.Worth(pool, rules);
            return new TestCatalogRow(t, pool.Count, worth.Most, rules.Count == 0 ? null : worth.Count) { LeastPoints = worth.Least };
        }).ToList();
    }

    public async Task<BewerbungTest> CreateTestAsync(string title, string? description, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireStaffing(actor);
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new InvalidOperationException("Der Titel darf nicht leer sein.");
        }
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var max = await db.BewerbungTests.MaxAsync(t => (int?)t.Sorting, cancellationToken) ?? 0;
        var test = new BewerbungTest { Title = title.Trim(), Description = Trim(description), Sorting = max + 1 };
        db.BewerbungTests.Add(test);
        await db.SaveChangesAsync(cancellationToken);
        return test;
    }

    public async Task UpdateTestAsync(string id, string title, string? description, bool isActive, int? passPercent, int? timeLimitMinutes, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireStaffing(actor);
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new InvalidOperationException("Der Titel darf nicht leer sein.");
        }
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var test = await db.BewerbungTests.FirstOrDefaultAsync(t => t.Id == id, cancellationToken)
            ?? throw new InvalidOperationException("Test nicht gefunden.");
        test.Title = title.Trim();
        test.Description = Trim(description);
        test.IsActive = isActive;
        test.PassPercent = passPercent is null ? null : Math.Clamp(passPercent.Value, 0, 100);
        // a running attempt keeps the deadline frozen at its start, so this only reaches later attempts
        test.TimeLimitMinutes = TestDeadline.Clamp(timeLimitMinutes);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateUsageAsync(string id, TestUsage usage, string? trainingModuleId, IReadOnlyCollection<string>? blockedPages,
        ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireStaffingWrite(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var test = await db.BewerbungTests.FirstOrDefaultAsync(t => t.Id == id, cancellationToken)
            ?? throw new InvalidOperationException("Test nicht gefunden.");
        var module = Trim(trainingModuleId);
        if (module is not null && !await db.TrainingModules.AnyAsync(m => m.Id == module, cancellationToken))
        {
            throw new InvalidOperationException("Das gewählte Ausbildungsmodul wurde nicht gefunden.");
        }
        if (usage != TestUsage.Intern
            && await db.BewerbungTestDrawRules.AnyAsync(r => r.TestId == id, cancellationToken))
        {
            throw new InvalidOperationException("Ein Fragenpool geht nur bei Tests, die ausschließlich intern verwendet werden. "
                + "Entferne zuerst die Ziehungsregeln.");
        }
        test.Usage = usage;
        // only an internal test can tick a module; an applicant has no personnel file
        test.TrainingModuleId = TestUsageDisplay.ForAgents(usage) ? module : null;
        // applicants never reach an internal page, so the lock only means something for agents
        if (!TestUsageDisplay.ForAgents(usage))
        {
            test.BlockedPages = null;
        }
        else if (blockedPages is not null)
        {
            test.BlockedPages = TestLockRules.Serialize(blockedPages);
        }
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteTestAsync(string id, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireStaffing(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var test = await db.BewerbungTests.FirstOrDefaultAsync(t => t.Id == id, cancellationToken);
        if (test is null)
        {
            return;
        }
        // an open assignment points at this test, and there is no way to un-assign one: deleting it left the
        // applicant unable to finish and the HRB unable to decide, with no route out for either
        if (await db.BewerbungTestAssignments
                .AnyAsync(a => a.TestId == id && a.CompletedAt == null, cancellationToken)
            || await db.AgentTestAssignments
                .AnyAsync(a => a.TestId == id && a.GradedAt == null, cancellationToken))
        {
            throw new InvalidOperationException("Dieser Test ist noch zugewiesen und nicht abgeschlossen. "
                + "Setze ihn auf inaktiv, damit er nicht mehr vergeben wird.");
        }

        db.BewerbungTests.Remove(test); // soft-delete
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<TestEditModel?> GetEditModelAsync(string testId, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireStaffing(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var test = await db.BewerbungTests.AsNoTracking().FirstOrDefaultAsync(t => t.Id == testId, cancellationToken);
        if (test is null)
        {
            return null;
        }
        var questions = await db.BewerbungTestQuestions.AsNoTracking()
            .Where(q => q.TestId == testId).OrderBy(q => q.Sorting).ToListAsync(cancellationToken);
        var questionIds = questions.Select(q => q.Id).ToList();
        var options = await db.BewerbungTestOptions.AsNoTracking()
            .Where(o => questionIds.Contains(o.QuestionId)).OrderBy(o => o.Sorting).ToListAsync(cancellationToken);

        var edits = questions
            .Select(q => new TestQuestionEdit(q, options.Where(o => o.QuestionId == q.Id).ToList()))
            .ToList();
        var rules = await db.BewerbungTestDrawRules.AsNoTracking()
            .Where(r => r.TestId == testId).OrderBy(r => r.Sorting).ToListAsync(cancellationToken);
        return new TestEditModel(test, edits, rules);
    }

    public async Task SaveDrawRulesAsync(string testId, IReadOnlyList<DrawRuleInput> rules, ClaimsPrincipal actor,
        CancellationToken cancellationToken = default)
    {
        Permission.RequireStaffingWrite(actor);
        // empty category: all questions
        var clean = rules
            .Select(r => new DrawRuleInput((r.Category ?? string.Empty).Trim(), r.Count))
            .ToList();
        if (clean.Any(r => r.Category.Length > MaxCategoryLength))
        {
            throw new InvalidOperationException($"Eine Kategorie hat höchstens {MaxCategoryLength} Zeichen.");
        }
        if (clean.Any(r => r.Count is < 1 or > TestQuestionDraw.MaxPerRule))
        {
            throw new InvalidOperationException($"Je Regel werden 1 bis {TestQuestionDraw.MaxPerRule} Fragen gezogen.");
        }
        if (clean.Select(r => TestQuestionDraw.Normalize(r.Category)).Distinct(StringComparer.Ordinal).Count() != clean.Count)
        {
            throw new InvalidOperationException("Jede Kategorie darf nur eine Regel haben, die Auswahl aus allen Fragen nur eine.");
        }
        if (clean.Count > MaxDrawRules)
        {
            throw new InvalidOperationException($"Höchstens {MaxDrawRules} Regeln je Test.");
        }

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var test = await db.BewerbungTests.AsNoTracking().FirstOrDefaultAsync(t => t.Id == testId, cancellationToken)
            ?? throw new InvalidOperationException("Test nicht gefunden.");
        // applicants get everything
        if (clean.Count > 0 && test.Usage != TestUsage.Intern)
        {
            throw new InvalidOperationException("Ein Fragenpool geht nur bei Tests, die ausschließlich intern verwendet werden.");
        }
        await RequireNoLiveAttemptAsync(db, testId, cancellationToken);

        var existing = await db.BewerbungTestDrawRules.Where(r => r.TestId == testId).ToListAsync(cancellationToken);
        db.BewerbungTestDrawRules.RemoveRange(existing);
        for (var i = 0; i < clean.Count; i++)
        {
            db.BewerbungTestDrawRules.Add(new BewerbungTestDrawRule
            {
                TestId = testId,
                Category = clean[i].Category,
                DrawCount = clean[i].Count,
                Sorting = i + 1,
            });
        }
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<string> SaveQuestionAsync(string testId, string? questionId, TestQuestionInput input,
        ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireStaffingWrite(actor);
        var prompt = Trim(input.Prompt) ?? throw new InvalidOperationException("Bitte einen Fragetext eingeben.");
        var category = Trim(input.Category);
        var section = Trim(input.Section);
        if (category is { Length: > MaxCategoryLength } || section is { Length: > MaxCategoryLength })
        {
            throw new InvalidOperationException($"Kategorie und Bereich haben höchstens {MaxCategoryLength} Zeichen.");
        }
        var options = input.Options
            .Select(o => (o.Id, Label: Trim(o.Label), o.IsCorrect))
            .Where(o => o.Label is not null)
            .ToList();
        if (options.Any(o => o.Label!.Length > MaxOptionLength))
        {
            throw new InvalidOperationException($"Eine Antwort hat höchstens {MaxOptionLength} Zeichen.");
        }
        if (options.Count > MaxOptions)
        {
            throw new InvalidOperationException($"Höchstens {MaxOptions} Antworten je Frage.");
        }

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (!await db.BewerbungTests.AnyAsync(t => t.Id == testId, cancellationToken))
        {
            throw new InvalidOperationException("Test nicht gefunden.");
        }
        await RequireNoLiveAttemptAsync(db, testId, cancellationToken);

        BewerbungTestQuestion question;
        if (questionId is null)
        {
            var max = await db.BewerbungTestQuestions.Where(q => q.TestId == testId)
                .MaxAsync(q => (int?)q.Sorting, cancellationToken) ?? 0;
            question = new BewerbungTestQuestion { TestId = testId, Type = input.Type, Sorting = max + 1 };
            db.BewerbungTestQuestions.Add(question);
        }
        else
        {
            question = await db.BewerbungTestQuestions
                .FirstOrDefaultAsync(q => q.Id == questionId && q.TestId == testId, cancellationToken)
                ?? throw new InvalidOperationException("Frage nicht gefunden.");
        }

        // type stays fixed
        var choice = question.Type == TestQuestionType.MultipleChoice;
        if (choice && options.Count < 2)
        {
            throw new InvalidOperationException("Eine Auswahlfrage braucht mindestens zwei Antworten.");
        }
        question.Prompt = prompt;
        question.Required = input.Required;
        question.Points = Math.Clamp(input.Points, 0, MaxPoints);
        question.CorrectYesNo = question.Type == TestQuestionType.YesNo ? input.CorrectYesNo : null;
        question.Keywords = question.Type == TestQuestionType.FreeText ? Trim(input.Keywords) : null;
        question.MinKeywordHits = question.Type == TestQuestionType.FreeText && input.MinKeywordHits is > 0
            ? input.MinKeywordHits : null;
        question.KeepOptionOrder = choice && input.KeepOptionOrder;
        question.AllowMultiple = choice && input.AllowMultiple;
        question.PartialCredit = choice && input.AllowMultiple && input.PartialCredit;
        question.Category = category;
        question.Section = section;

        List<BewerbungTestOption> existing = questionId is null
            ? []
            : await db.BewerbungTestOptions.Where(o => o.QuestionId == question.Id).ToListAsync(cancellationToken);
        var byId = existing.ToDictionary(o => o.Id, StringComparer.Ordinal);
        var kept = new HashSet<string>(StringComparer.Ordinal);
        if (choice)
        {
            for (var i = 0; i < options.Count; i++)
            {
                var (id, label, isCorrect) = options[i];
                // foreign ids: new
                if (id is not null && byId.TryGetValue(id, out var row) && kept.Add(id))
                {
                    row.Label = label!;
                    row.IsCorrect = isCorrect;
                    row.Sorting = i + 1;
                    continue;
                }
                db.BewerbungTestOptions.Add(new BewerbungTestOption
                {
                    QuestionId = question.Id,
                    Label = label!,
                    IsCorrect = isCorrect,
                    Sorting = i + 1,
                });
            }
        }
        db.BewerbungTestOptions.RemoveRange(existing.Where(o => !kept.Contains(o.Id)));
        await db.SaveChangesAsync(cancellationToken);
        return question.Id;
    }

    public async Task MoveQuestionAsync(string questionId, int direction, ClaimsPrincipal actor,
        CancellationToken cancellationToken = default)
    {
        Permission.RequireStaffingWrite(actor);
        var step = Math.Sign(direction);
        if (step == 0)
        {
            return;
        }
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var testId = await db.BewerbungTestQuestions.AsNoTracking()
            .Where(q => q.Id == questionId).Select(q => q.TestId).FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException("Frage nicht gefunden.");
        await RequireNoLiveAttemptAsync(db, testId, cancellationToken);
        var all = await OrderedQuestionsAsync(db, testId, cancellationToken);
        var index = all.FindIndex(q => q.Id == questionId);
        var target = index + step;
        if (index < 0 || target < 0 || target >= all.Count)
        {
            return;
        }
        (all[index], all[target]) = (all[target], all[index]);
        Renumber(all);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<string> DuplicateQuestionAsync(string questionId, ClaimsPrincipal actor,
        CancellationToken cancellationToken = default)
    {
        Permission.RequireStaffingWrite(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var source = await db.BewerbungTestQuestions.AsNoTracking()
            .FirstOrDefaultAsync(q => q.Id == questionId, cancellationToken)
            ?? throw new InvalidOperationException("Frage nicht gefunden.");
        await RequireNoLiveAttemptAsync(db, source.TestId, cancellationToken);
        var options = await db.BewerbungTestOptions.AsNoTracking()
            .Where(o => o.QuestionId == questionId).OrderBy(o => o.Sorting).ToListAsync(cancellationToken);

        var copy = new BewerbungTestQuestion
        {
            TestId = source.TestId,
            Type = source.Type,
            Prompt = source.Prompt,
            Required = source.Required,
            Points = source.Points,
            CorrectYesNo = source.CorrectYesNo,
            Keywords = source.Keywords,
            MinKeywordHits = source.MinKeywordHits,
            KeepOptionOrder = source.KeepOptionOrder,
            AllowMultiple = source.AllowMultiple,
            PartialCredit = source.PartialCredit,
            Category = source.Category,
            Section = source.Section,
        };
        var all = await OrderedQuestionsAsync(db, source.TestId, cancellationToken);
        all.Insert(all.FindIndex(q => q.Id == questionId) + 1, copy);
        db.BewerbungTestQuestions.Add(copy);
        Renumber(all);
        for (var i = 0; i < options.Count; i++)
        {
            db.BewerbungTestOptions.Add(new BewerbungTestOption
            {
                QuestionId = copy.Id,
                Label = options[i].Label,
                IsCorrect = options[i].IsCorrect,
                Sorting = i + 1,
            });
        }
        await db.SaveChangesAsync(cancellationToken);
        return copy.Id;
    }

    /// <summary>Tracked questions of a test in display order.</summary>
    private static Task<List<BewerbungTestQuestion>> OrderedQuestionsAsync(AppDbContext db, string testId,
        CancellationToken cancellationToken)
        => db.BewerbungTestQuestions.Where(q => q.TestId == testId)
            .OrderBy(q => q.Sorting).ThenBy(q => q.CreatedAt).ThenBy(q => q.Id)
            .ToListAsync(cancellationToken);

    private static void Renumber(List<BewerbungTestQuestion> questions)
    {
        for (var i = 0; i < questions.Count; i++)
        {
            if (questions[i].Sorting != i + 1)
            {
                questions[i].Sorting = i + 1;
            }
        }
    }

    public async Task<BewerbungTestQuestion> AddQuestionAsync(string testId, TestQuestionType type, string prompt, bool required, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireStaffing(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await RequireNoLiveAttemptAsync(db, testId, cancellationToken);
        var max = await db.BewerbungTestQuestions.Where(q => q.TestId == testId)
            .MaxAsync(q => (int?)q.Sorting, cancellationToken) ?? 0;
        var question = new BewerbungTestQuestion
        {
            TestId = testId,
            Type = type,
            Prompt = (prompt ?? string.Empty).Trim(),
            Required = required,
            Sorting = max + 1,
        };
        db.BewerbungTestQuestions.Add(question);
        await db.SaveChangesAsync(cancellationToken);
        return question;
    }

    public async Task UpdateQuestionAsync(string questionId, string prompt, bool required, int points, bool? correctYesNo, string? keywords, int? minKeywordHits, bool keepOptionOrder, bool allowMultiple, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireStaffing(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var question = await db.BewerbungTestQuestions.FirstOrDefaultAsync(q => q.Id == questionId, cancellationToken)
            ?? throw new InvalidOperationException("Frage nicht gefunden.");
        await RequireNoLiveAttemptAsync(db, question.TestId, cancellationToken);
        question.Prompt = (prompt ?? string.Empty).Trim();
        question.Required = required;
        question.Points = Math.Max(0, points);
        question.CorrectYesNo = question.Type == TestQuestionType.YesNo ? correctYesNo : null;
        question.Keywords = question.Type == TestQuestionType.FreeText ? Trim(keywords) : null;
        question.MinKeywordHits = question.Type == TestQuestionType.FreeText && minKeywordHits is > 0 ? minKeywordHits : null;
        question.KeepOptionOrder = question.Type == TestQuestionType.MultipleChoice && keepOptionOrder;
        question.AllowMultiple = question.Type == TestQuestionType.MultipleChoice && allowMultiple;
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteQuestionAsync(string questionId, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireStaffing(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var question = await db.BewerbungTestQuestions.FirstOrDefaultAsync(q => q.Id == questionId, cancellationToken);
        if (question is null)
        {
            return;
        }
        await RequireNoLiveAttemptAsync(db, question.TestId, cancellationToken);
        db.BewerbungTestQuestions.Remove(question);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<BewerbungTestOption> AddOptionAsync(string questionId, string label, bool isCorrect, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireStaffing(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await RequireNoLiveAttemptForQuestionAsync(db, questionId, cancellationToken);
        var max = await db.BewerbungTestOptions.Where(o => o.QuestionId == questionId)
            .MaxAsync(o => (int?)o.Sorting, cancellationToken) ?? 0;
        var option = new BewerbungTestOption
        {
            QuestionId = questionId,
            Label = (label ?? string.Empty).Trim(),
            IsCorrect = isCorrect,
            Sorting = max + 1,
        };
        db.BewerbungTestOptions.Add(option);
        await db.SaveChangesAsync(cancellationToken);
        return option;
    }

    public async Task UpdateOptionAsync(string optionId, string label, bool isCorrect, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireStaffing(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var option = await db.BewerbungTestOptions.FirstOrDefaultAsync(o => o.Id == optionId, cancellationToken)
            ?? throw new InvalidOperationException("Antwortoption nicht gefunden.");
        await RequireNoLiveAttemptForQuestionAsync(db, option.QuestionId, cancellationToken);
        option.Label = (label ?? string.Empty).Trim();
        option.IsCorrect = isCorrect;
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteOptionAsync(string optionId, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireStaffing(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var option = await db.BewerbungTestOptions.FirstOrDefaultAsync(o => o.Id == optionId, cancellationToken);
        if (option is null)
        {
            return;
        }
        await RequireNoLiveAttemptForQuestionAsync(db, option.QuestionId, cancellationToken);
        db.BewerbungTestOptions.Remove(option);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<List<BewerbungTestAssignment>> GetAssignmentsAsync(string bewerbungId, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireStaffing(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (await OwnApplication.IsAsync(db, bewerbungId, actor, cancellationToken))
        {
            return [];
        }
        var rows = await db.BewerbungTestAssignments.AsNoTracking()
            .Where(a => a.BewerbungId == bewerbungId)
            .OrderBy(a => a.CreatedAt).ThenBy(a => a.Id)
            .ToListAsync(cancellationToken);
        await AttachTestsAsync(db, rows, cancellationToken);
        return rows;
    }

    public async Task<Dictionary<string, List<BewerbungTestAssignment>>> GetAssignmentsByApplicationAsync(ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireStaffing(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var me = actor.GetAgentId();
        var rows = await db.BewerbungTestAssignments.AsNoTracking()
            .Where(a => a.Bewerbung == null || a.Bewerbung.ApplicantUserId != me)
            .ToListAsync(cancellationToken);
        await AttachTestsAsync(db, rows, cancellationToken);
        return rows.GroupBy(a => a.BewerbungId)
            .ToDictionary(g => g.Key, g => g.OrderBy(a => a.CreatedAt).ThenBy(a => a.Id).ToList());
    }

    /// <summary>Hangs each attempt's test on it, deleted ones included, so old attempts keep their title.</summary>
    /// <remarks>Not an Include: the soft-delete filter on a required navigation would drop the attempt itself.</remarks>
    private static async Task AttachTestsAsync(AppDbContext db, List<BewerbungTestAssignment> rows,
        CancellationToken cancellationToken)
    {
        var ids = rows.Select(a => a.TestId).Distinct().ToList();
        if (ids.Count == 0)
        {
            return;
        }
        var tests = await db.BewerbungTests.AsNoTracking().IgnoreQueryFilters()
            .Where(t => ids.Contains(t.Id))
            .ToDictionaryAsync(t => t.Id, cancellationToken);
        foreach (var row in rows)
        {
            row.Test = tests.GetValueOrDefault(row.TestId);
        }
    }

    public async Task AssignAsync(string bewerbungId, string testId, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireStaffing(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        var bewerbung = await db.Bewerbungen.FirstOrDefaultAsync(b => b.Id == bewerbungId, cancellationToken)
            ?? throw new InvalidOperationException("Bewerbung nicht gefunden.");
        OwnApplication.Refuse(bewerbung.ApplicantUserId, actor);
        if (await db.BewerbungTestAssignments
                .AnyAsync(a => a.BewerbungId == bewerbungId && a.TestId == testId, cancellationToken))
        {
            throw new InvalidOperationException("Dieser Test ist der Bewerbung bereits zugewiesen.");
        }
        if (!await db.BewerbungTests.AnyAsync(t => t.Id == testId && t.Usage != TestUsage.Intern, cancellationToken))
        {
            throw new InvalidOperationException("Test nicht gefunden oder nur für interne Tests freigegeben.");
        }

        var assignment = new BewerbungTestAssignment
        {
            BewerbungId = bewerbungId,
            TestId = testId,
            AssignedByName = actor.GetCodename(),
        };
        db.BewerbungTestAssignments.Add(assignment);

        // entering the test phase
        if (bewerbung.Status is BewerbungStatus.Eingereicht or BewerbungStatus.InSicherheitspruefung)
        {
            bewerbung.Status = BewerbungStatus.ImTest;
        }
        await db.SaveChangesAsync(cancellationToken);
        broadcaster.Report(bewerbungId);

        try
        {
            await notifications.NotifyAsync(bewerbung.ApplicantUserId, NotificationType.Recruiting,
                "Ihnen wurde ein Test zugewiesen.", $"/portal/test/{assignment.Id}", cancellationToken);
            await applicantMessages.NotifyAsync(bewerbung.ApplicantUserId, ApplicantDmEvent.TestAssigned, cancellationToken);
        }
        catch { /* best effort */ }
    }

    public async Task<TestEvaluation?> GetEvaluationAsync(string assignmentId, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireStaffing(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        var assignment = await db.BewerbungTestAssignments.AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == assignmentId, cancellationToken);
        // an open attempt has draft answers in those rows: reading them would let HRB watch the applicant type,
        // and would let a grade be frozen mid-attempt
        return assignment is { CompletedAt: not null }
            && !await OwnApplication.IsAsync(db, assignment.BewerbungId, actor, cancellationToken)
            ? await BuildEvaluationAsync(db, assignment, cancellationToken)
            : null;
    }

    /// <summary>The evaluation itself; both grading transitions read it through the same path the panel does.</summary>
    private static async Task<TestEvaluation> BuildEvaluationAsync(
        AppDbContext db, BewerbungTestAssignment assignment, CancellationToken cancellationToken)
    {
        var template = await TestEngine.LoadTemplateAsync(db, assignment.TestId, cancellationToken);
        var answers = await db.BewerbungTestAnswers.AsNoTracking()
            .Where(a => a.AssignmentId == assignment.Id).ToListAsync(cancellationToken);
        return TestEngine.Evaluate(template, answers, assignment);
    }

    public async Task SetAwardedPointsAsync(string assignmentId, string questionId, int? points,
        ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireStaffing(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        var assignment = await db.BewerbungTestAssignments.FirstOrDefaultAsync(a => a.Id == assignmentId, cancellationToken)
            ?? throw new InvalidOperationException("Testzuweisung nicht gefunden.");
        await OwnApplication.RefuseAsync(db, assignment.BewerbungId, actor, cancellationToken);
        if (assignment.GradedAt is not null)
        {
            throw new InvalidOperationException("Die Korrektur ist abgeschlossen. Bitte sie zuerst wieder öffnen.");
        }
        var question = await db.BewerbungTestQuestions.AsNoTracking()
            .FirstOrDefaultAsync(q => q.Id == questionId && q.TestId == assignment.TestId, cancellationToken)
            ?? throw new InvalidOperationException("Frage gehört nicht zu diesem Test.");

        // keyed on the question, not on an answer row: a question added after the applicant submitted has none.
        // Picked the same way the evaluation picks, so a duplicate row cannot make the grader edit the row the
        // evaluation ignores.
        var rows = await db.BewerbungTestAnswers
            .Where(a => a.AssignmentId == assignmentId && a.QuestionId == questionId)
            .ToListAsync(cancellationToken);
        TestEngine.PickAnswers(rows).TryGetValue(questionId, out var answer);
        if (answer is null)
        {
            answer = new BewerbungTestAnswer { AssignmentId = assignmentId, QuestionId = questionId };
            db.BewerbungTestAnswers.Add(answer);
        }
        answer.ManualPoints = points is null ? null : Math.Clamp(points.Value, 0, question.Points);
        // "Auto" clears the old verdict too, otherwise a row graded before points existed would keep overriding
        if (points is null)
        {
            answer.ManualCorrect = null;
        }
        await db.SaveChangesAsync(cancellationToken);

        broadcaster.Report(assignment.BewerbungId);
    }

    public async Task CompleteGradingAsync(string assignmentId, ClaimsPrincipal actor,
        CancellationToken cancellationToken = default)
    {
        Permission.RequireStaffing(actor);
        var evaluation = await GetEvaluationInternalAsync(assignmentId, cancellationToken)
            ?? throw new InvalidOperationException("Kein Test zugewiesen.");
        if (evaluation.Assignment.CompletedAt is null)
        {
            throw new InvalidOperationException("Der Bewerber hat den Test noch nicht abgegeben.");
        }
        if (evaluation.Report.OpenCount > 0)
        {
            throw new InvalidOperationException(
                $"Noch {evaluation.Report.OpenCount} {(evaluation.Report.OpenCount == 1 ? "Frage" : "Fragen")} ohne Wertung. Bitte zuerst alle bewerten.");
        }

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var assignment = await db.BewerbungTestAssignments
            .FirstOrDefaultAsync(a => a.Id == evaluation.Assignment.Id, cancellationToken)
            ?? throw new InvalidOperationException("Testzuweisung nicht gefunden.");
        await OwnApplication.RefuseAsync(db, assignment.BewerbungId, actor, cancellationToken);
        assignment.GradedAt = DateTime.UtcNow;
        assignment.GradedByName = actor.GetCodename();
        assignment.FinalPoints = evaluation.Report.TotalPoints;
        assignment.FinalMaxPoints = evaluation.Report.MaxPoints;
        assignment.FinalPassPercent = evaluation.Report.PassPercent;
        await db.SaveChangesAsync(cancellationToken);

        var bewerbungId = assignment.BewerbungId;
        broadcaster.Report(bewerbungId);

        try
        {
            var recipient = await db.Bewerbungen.AsNoTracking()
                .Where(b => b.Id == bewerbungId).Select(b => b.AssignedAgentId).FirstOrDefaultAsync(cancellationToken);
            if (!string.IsNullOrEmpty(recipient))
            {
                await notifications.NotifyAsync(recipient, NotificationType.Recruiting,
                    "Test korrigiert", $"/bewerbungen/{bewerbungId}", cancellationToken);
            }
        }
        catch { /* best effort */ }
    }

    public async Task ReopenGradingAsync(string assignmentId, ClaimsPrincipal actor,
        CancellationToken cancellationToken = default)
    {
        Permission.RequireStaffing(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var assignment = await db.BewerbungTestAssignments
            .FirstOrDefaultAsync(a => a.Id == assignmentId, cancellationToken)
            ?? throw new InvalidOperationException("Testzuweisung nicht gefunden.");
        await OwnApplication.RefuseAsync(db, assignment.BewerbungId, actor, cancellationToken);
        if (assignment.GradedAt is null)
        {
            return;
        }
        // the frozen figures go with it: leaving them would show a stale result next to live per-question points
        assignment.GradedAt = null;
        assignment.GradedByName = null;
        assignment.FinalPoints = null;
        assignment.FinalMaxPoints = null;
        assignment.FinalPassPercent = null;
        await db.SaveChangesAsync(cancellationToken);

        broadcaster.Report(assignment.BewerbungId);
    }

    public async Task<List<BlindSubmission>> GetBlindQueueAsync(ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireStaffing(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        var me = actor.GetAgentId();
        var rows = await db.BewerbungTestAssignments.AsNoTracking()
            .Where(a => a.CompletedAt != null && a.GradedAt == null && a.Bewerbung != null && a.Bewerbung.ApplicantUserId != me)
            .Select(a => new
            {
                a.Id,
                a.CompletedAt,
                a.TimedOut,
                a.AttemptCount,
                Status = a.Bewerbung!.Status,
                Title = a.Test != null ? a.Test.Title : "Test",
            })
            .ToListAsync(cancellationToken);
        // a decided application needs no grade anymore
        return rows.Where(r => !BewerbungStatusDisplay.IsTerminal(r.Status))
            .OrderBy(r => r.CompletedAt)
            .Select(r => new BlindSubmission(r.Id, BlindGrading.CodeFor(r.Id), r.Title, r.CompletedAt!.Value,
                r.TimedOut, r.AttemptCount))
            .ToList();
    }

    public async Task<BewerbungTestAssignment?> GetAssignmentByIdAsync(string assignmentId, ClaimsPrincipal actor, CancellationToken cancellationToken = default)
    {
        Permission.RequireStaffing(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var me = actor.GetAgentId();
        return await db.BewerbungTestAssignments.AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == assignmentId && (a.Bewerbung == null || a.Bewerbung.ApplicantUserId != me), cancellationToken);
    }

    /// <summary>Evaluation plus its assignment, for the two grading transitions; the guard is the caller's.</summary>
    private async Task<(BewerbungTestAssignment Assignment, TestEvaluation Report)?> GetEvaluationInternalAsync(
        string assignmentId, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var assignment = await db.BewerbungTestAssignments.AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == assignmentId, cancellationToken);
        if (assignment is null)
        {
            return null;
        }
        var report = await BuildEvaluationAsync(db, assignment, cancellationToken);
        return (assignment, report);
    }

    public async Task<List<TestStatusView>> GetTestStatusesForApplicantAsync(ClaimsPrincipal applicant, CancellationToken cancellationToken = default)
    {
        Permission.RequireApplicant(applicant);
        var userId = applicant.GetAgentId();
        if (string.IsNullOrEmpty(userId))
        {
            return [];
        }
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        var (bewerbung, assignments) = await FindOwnAssignmentsAsync(db, userId, cancellationToken);
        if (bewerbung is null || assignments.Count == 0)
        {
            return [];
        }
        var testIds = assignments.Select(a => a.TestId).Distinct().ToList();
        var tests = await db.BewerbungTests.AsNoTracking()
            .Where(x => testIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, cancellationToken);
        // never stamps anything: the status page reads this, and reading a status must not start the clock
        return assignments
            .Where(a => tests.ContainsKey(a.TestId))
            .Select(a =>
            {
                var test = tests[a.TestId];
                return new TestStatusView(a.Id, test.Title, test.Description,
                    a.CompletedAt is not null, a.StartedAt, a.DeadlineAt,
                    a.TimedOut, TestDeadline.AllowedMinutes(a, test.TimeLimitMinutes));
            })
            .ToList();
    }

    public async Task<TestView?> GetAssignedForApplicantAsync(string assignmentId, ClaimsPrincipal applicant, CancellationToken cancellationToken = default)
    {
        Permission.RequireApplicant(applicant);
        var now = DateTime.UtcNow;
        var userId = applicant.GetAgentId();
        if (string.IsNullOrEmpty(userId))
        {
            return null;
        }
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        var (bewerbung, assignments) = await FindOwnAssignmentsAsync(db, userId, cancellationToken);
        // only an attempt of the newest own application; someone else's id simply finds nothing
        var assignment = assignments.FirstOrDefault(a => a.Id == assignmentId);
        if (bewerbung is null || assignment is null)
        {
            return null;
        }
        var test = await db.BewerbungTests.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == assignment.TestId, cancellationToken);
        if (test is null)
        {
            return null;
        }

        var decided = BewerbungStatusDisplay.IsTerminal(bewerbung.Status);
        if (assignment is { StartedAt: null, CompletedAt: null } && !decided)
        {
            var minutes = TestDeadline.Clamp(test.TimeLimitMinutes);
            // the base is frozen, a grant made before the first open is added on top of it
            var deadline = minutes is null ? null : TestDeadline.For(now, minutes + assignment.ExtraMinutes);
            // claim first, and only the version just read: the prerender pass, the interactive pass, a second
            // tab and F5 all race here, and the clock must be stamped exactly once
            var claimed = await db.BewerbungTestAssignments
                .Where(a => a.Id == assignment.Id && a.StartedAt == null)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(a => a.StartedAt, now)
                    .SetProperty(a => a.TimeLimitMinutes, minutes)
                    .SetProperty(a => a.DeadlineAt, deadline), cancellationToken);
            if (claimed == 1)
            {
                // ExecuteUpdate bypasses the interceptors, so this row is written by hand. RequireApplicant
                // already carries the write check: an applicant is never read-only supervision, partner or demo.
                db.AuditLogs.Add(ManualAudit.Row(nameof(BewerbungTestAssignment), assignment.Id,
                    AuditAction.Modified, applicant,
                    ManualAudit.Change("Bearbeitungszeit gestartet", null, minutes)));
                await db.SaveChangesAsync(cancellationToken);
                broadcaster.Report(bewerbung.Id);
            }
            // re-read either way: the loser must serve the winning deadline, not its own
            assignment = await db.BewerbungTestAssignments.AsNoTracking()
                .FirstAsync(a => a.Id == assignment.Id, cancellationToken);
        }
        else if (assignment.CompletedAt is null && !decided && TestDeadline.IsExpired(assignment.DeadlineAt, now))
        {
            // the read path closes it itself rather than trusting the sweep: a closed browser plus a dead
            // worker must not hand the questionnaire back out with the clock already at zero
            await CloseExpiredAsync(db, assignment, bewerbung, now, cancellationToken);
            assignment = await db.BewerbungTestAssignments.AsNoTracking()
                .FirstAsync(a => a.Id == assignment.Id, cancellationToken);
        }

        // a decided application gets a closed view rather than a questionnaire that only fails on submit
        var completed = assignment.CompletedAt is not null || decided;
        var questions = completed
            ? (IReadOnlyList<TestQuestionView>)Array.Empty<TestQuestionView>()
            : await BuildQuestionViewsAsync(db, assignment, cancellationToken);

        return new TestView(assignment.Id, assignment.AttemptCount, bewerbung.CaseNumber, test.Title, test.Description,
            completed, assignment.DeadlineAt, assignment.TimedOut,
            TestDeadline.AllowedMinutes(assignment, test.TimeLimitMinutes), questions);
    }

    public async Task<TestDraftResult> SaveDraftAsync(string assignmentId, int attemptNumber,
        IReadOnlyList<TestAnswerInput> answers, ClaimsPrincipal applicant, CancellationToken cancellationToken = default)
    {
        Permission.RequireApplicant(applicant);
        var now = DateTime.UtcNow;
        var userId = applicant.GetAgentId();
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        var (assignment, bewerbung) = await LoadOwnAttemptAsync(db, assignmentId, userId, cancellationToken);
        // a stale circuit must not rewrite what the clock already handed in and HRB may already be grading
        if (assignment.CompletedAt is not null)
        {
            return new TestDraftResult(TestDraftOutcome.Closed, assignment.DeadlineAt);
        }
        // the circuit still holds an older attempt: HRB released the test again, and answers typed for the
        // previous attempt must not be written into the fresh one
        if (assignment.AttemptCount != attemptNumber)
        {
            return new TestDraftResult(TestDraftOutcome.Closed, null);
        }
        if (TestDeadline.IsExpired(assignment.DeadlineAt, now))
        {
            // this payload is the last input of the applicant, arriving as the clock ran out - the countdown
            // flushes at zero precisely to save it, so it is written before the attempt is closed
            if (!TestDeadline.GraceOver(assignment.DeadlineAt, now))
            {
                await UpsertAnswersAsync(db, assignment, answers, requireMandatory: false, cancellationToken);
                await db.SaveChangesAsync(cancellationToken);
            }
            await CloseExpiredAsync(db, assignment, bewerbung, now, cancellationToken);
            return new TestDraftResult(TestDraftOutcome.Closed, assignment.DeadlineAt);
        }

        await UpsertAnswersAsync(db, assignment, answers, requireMandatory: false, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        // no broadcast: a draft is not news, and one every few seconds would reload every open HRB panel
        return new TestDraftResult(TestDraftOutcome.Saved, assignment.DeadlineAt);
    }

    public async Task<TestSubmitOutcome> SubmitAnswersAsync(string assignmentId, int attemptNumber,
        IReadOnlyList<TestAnswerInput> answers, ClaimsPrincipal applicant, CancellationToken cancellationToken = default)
    {
        Permission.RequireApplicant(applicant);
        var now = DateTime.UtcNow;
        var userId = applicant.GetAgentId();
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        var (assignment, bewerbung) = await LoadOwnAttemptAsync(db, assignmentId, userId, cancellationToken);

        if (assignment.CompletedAt is not null)
        {
            // the sweep or another tab got there microseconds earlier; these are still the last keystrokes of
            // the owner of this attempt, and nobody has started grading
            if (assignment.TimedOut && assignment.GradedAt is null
                && !TestDeadline.GraceOver(assignment.DeadlineAt, now))
            {
                await UpsertAnswersAsync(db, assignment, answers, requireMandatory: false, cancellationToken);
                await db.SaveChangesAsync(cancellationToken);
                return TestSubmitOutcome.ClosedByTimeout;
            }
            throw new InvalidOperationException("Dieser Test wurde bereits abgeschlossen.");
        }
        // answers typed for an older attempt must not land in the fresh one
        if (assignment.AttemptCount != attemptNumber)
        {
            throw new InvalidOperationException("Dieser Test wurde neu freigegeben. Bitte laden Sie die Seite neu.");
        }

        // past the deadline the answers still count - the decision was auto-submit, not discard - and the
        // attempt carries the marker so the grading panel can see why it is thin
        var expired = TestDeadline.IsExpired(assignment.DeadlineAt, now);
        // the mandatory check is a safety net for the applicant, not a gate: in the closing seconds the
        // countdown may already have fired, and refusing a blank then throws away everything that was filled in
        var closing = TestDeadline.IsClosing(assignment.DeadlineAt, now);

        await UpsertAnswersAsync(db, assignment, answers, requireMandatory: !closing, cancellationToken);
        // answers first, then the claim: unlike a reminder bell these rows are idempotent, and they must
        // survive even when another writer closed the attempt in between
        await db.SaveChangesAsync(cancellationToken);

        if (!await TestAttemptClose.ClaimAsync(db, assignment.Id, now, expired,
                onlyWhenOverdue: false, cancellationToken))
        {
            return TestSubmitOutcome.ClosedByTimeout;
        }
        db.AuditLogs.Add(ManualAudit.Row(nameof(BewerbungTestAssignment), assignment.Id,
            AuditAction.Modified, applicant, ManualAudit.Change("Test abgegeben", null, now)));
        await db.SaveChangesAsync(cancellationToken);
        broadcaster.Report(bewerbung.Id);

        try
        {
            var recipient = bewerbung.AssignedAgentId;
            if (!string.IsNullOrEmpty(recipient))
            {
                await notifications.NotifyAsync(recipient, NotificationType.Recruiting,
                    $"Test abgeschlossen ({bewerbung.CaseNumber})", $"/bewerbungen/{bewerbung.Id}", cancellationToken);
            }
        }
        catch { /* best effort */ }
        return TestSubmitOutcome.Submitted;
    }

    public async Task ExtendAttemptAsync(string assignmentId, int minutes, ClaimsPrincipal actor,
        CancellationToken cancellationToken = default)
    {
        Permission.RequireTestAttemptWrite(actor);
        var now = DateTime.UtcNow;
        var granted = TestDeadline.Clamp(minutes)
            ?? throw new InvalidOperationException("Bitte gib die zusätzliche Zeit in Minuten an.");
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        var assignment = await db.BewerbungTestAssignments
            .FirstOrDefaultAsync(a => a.Id == assignmentId, cancellationToken)
            ?? throw new InvalidOperationException("Testzuweisung nicht gefunden.");
        var bewerbungId = assignment.BewerbungId;
        var bewerbung = await db.Bewerbungen.AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == bewerbungId, cancellationToken)
            ?? throw new InvalidOperationException("Bewerbung nicht gefunden.");
        OwnApplication.Refuse(bewerbung.ApplicantUserId, actor);
        if (BewerbungStatusDisplay.IsTerminal(bewerbung.Status))
        {
            throw new InvalidOperationException("Über diese Bewerbung ist bereits entschieden.");
        }
        if (assignment.GradedAt is not null)
        {
            throw new InvalidOperationException("Die Korrektur ist abgeschlossen. Bitte sie zuerst wieder öffnen.");
        }
        // an attempt handed in on time is finished; granting time would silently reopen it and let the
        // applicant edit answers they had already submitted. Only the clock may reopen what the clock closed.
        if (assignment is { CompletedAt: not null, TimedOut: false })
        {
            throw new InvalidOperationException(
                "Der Bewerber hat den Test regulär abgegeben. Nutze „Test neu freigeben“, wenn er einen "
                + "neuen Versuch bekommen soll.");
        }
        var testMinutes = await db.BewerbungTests.AsNoTracking()
            .Where(x => x.Id == assignment.TestId).Select(x => x.TimeLimitMinutes)
            .FirstOrDefaultAsync(cancellationToken);
        if (TestDeadline.AllowedMinutes(assignment, testMinutes) is null)
        {
            throw new InvalidOperationException(
                "Für diesen Test ist keine Bearbeitungszeit hinterlegt, es gibt also keine Frist zu verlängern.");
        }
        // started without a clock: the test only got its minutes afterwards, so there is no deadline to push
        // and adding minutes here would report success while granting nothing
        if (assignment is { StartedAt: not null, DeadlineAt: null })
        {
            throw new InvalidOperationException(
                "Dieser Versuch läuft ohne Bearbeitungszeit. Nutze „Test neu freigeben“, damit die neue Zeit greift.");
        }

        // only the grant column grows; the base stays frozen so the two never add up twice
        assignment.ExtraMinutes += granted;
        if (assignment.DeadlineAt is { } due)
        {
            // measured from now when the old deadline is long gone, otherwise the grant buys no time at all
            assignment.DeadlineAt = (due > now ? due : now).AddMinutes(granted);
            // the grant reopens the attempt: the flag describes the outcome, and time was given
            assignment.CompletedAt = null;
            assignment.TimedOut = false;
        }
        await db.SaveChangesAsync(cancellationToken);

        // a partial grade goes stale the moment the applicant edits an answer again
        await db.BewerbungTestAnswers
            .Where(a => a.AssignmentId == assignment.Id)
            .ExecuteUpdateAsync(s => s
                .SetProperty(a => a.ManualCorrect, (bool?)null)
                .SetProperty(a => a.ManualPoints, (int?)null), cancellationToken);
        db.AuditLogs.Add(ManualAudit.Row(nameof(BewerbungTestAssignment), assignment.Id,
            AuditAction.Modified, actor, ManualAudit.Change("Zusatzminuten", null, granted)));
        await db.SaveChangesAsync(cancellationToken);

        broadcaster.Report(bewerbungId);
        try
        {
            await notifications.NotifyAsync(bewerbung.ApplicantUserId, NotificationType.Recruiting,
                "Ihre Bearbeitungszeit wurde verlängert.", $"/portal/test/{assignment.Id}", cancellationToken);
        }
        catch { /* best effort */ }
    }

    public async Task ResetAttemptAsync(string assignmentId, string? testId, string? reason, ClaimsPrincipal actor,
        CancellationToken cancellationToken = default)
    {
        Permission.RequireTestAttemptWrite(actor);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        var assignment = await db.BewerbungTestAssignments
            .FirstOrDefaultAsync(a => a.Id == assignmentId, cancellationToken)
            ?? throw new InvalidOperationException("Testzuweisung nicht gefunden.");
        var bewerbungId = assignment.BewerbungId;
        var bewerbung = await db.Bewerbungen.FirstOrDefaultAsync(b => b.Id == bewerbungId, cancellationToken)
            ?? throw new InvalidOperationException("Bewerbung nicht gefunden.");
        OwnApplication.Refuse(bewerbung.ApplicantUserId, actor);
        if (BewerbungStatusDisplay.IsTerminal(bewerbung.Status))
        {
            throw new InvalidOperationException("Über diese Bewerbung ist bereits entschieden.");
        }
        var target = testId ?? assignment.TestId;
        if (!await db.BewerbungTests.AnyAsync(t => t.Id == target && t.IsActive && t.Usage != TestUsage.Intern,
                cancellationToken))
        {
            throw new InvalidOperationException("Der Test ist nicht mehr aktiv oder wurde gelöscht.");
        }
        if (target != assignment.TestId && await db.BewerbungTestAssignments
                .AnyAsync(a => a.BewerbungId == bewerbungId && a.TestId == target, cancellationToken))
        {
            throw new InvalidOperationException("Dieser Test ist der Bewerbung bereits zugewiesen.");
        }

        // soft-deleted, not overwritten: the interceptor keeps the old values in the audit log, so the
        // previous attempt stays readable. A hard delete would destroy exactly that.
        var answers = await db.BewerbungTestAnswers
            .Where(a => a.AssignmentId == assignment.Id).ToListAsync(cancellationToken);
        db.BewerbungTestAnswers.RemoveRange(answers);

        // in place on this one row: the unique index on BewerbungId and TestId is still held by a soft-deleted
        // row, and the global filter would hide it from the pre-check, so delete-and-recreate fails with a raw 1062
        assignment.TestId = target;
        assignment.StartedAt = null;
        assignment.DeadlineAt = null;
        assignment.TimeLimitMinutes = null;
        assignment.ExtraMinutes = 0;
        assignment.TimedOut = false;
        assignment.CompletedAt = null;
        assignment.AttemptCount += 1;
        // the frozen figures go with it, same reason as reopening a grading
        assignment.GradedAt = null;
        assignment.GradedByName = null;
        assignment.FinalPoints = null;
        assignment.FinalMaxPoints = null;
        assignment.FinalPassPercent = null;

        // entering the test phase, the same nudge the assignment makes
        if (bewerbung.Status is BewerbungStatus.Eingereicht or BewerbungStatus.InSicherheitspruefung)
        {
            bewerbung.Status = BewerbungStatus.ImTest;
        }
        // the interceptor logs the cleared fields, but not WHY: that is the whole point of asking for it
        if (Trim(reason) is { } note)
        {
            db.AuditLogs.Add(ManualAudit.Row(nameof(BewerbungTestAssignment), assignment.Id,
                AuditAction.Modified, actor, ManualAudit.Change("Neu freigegeben", null, note)));
        }
        await db.SaveChangesAsync(cancellationToken);

        broadcaster.Report(bewerbungId);
        try
        {
            await notifications.NotifyAsync(bewerbung.ApplicantUserId, NotificationType.Recruiting,
                "Ihr Test wurde neu freigegeben.", $"/portal/test/{assignment.Id}", cancellationToken);
            await applicantMessages.NotifyAsync(bewerbung.ApplicantUserId, ApplicantDmEvent.TestAssigned, cancellationToken);
        }
        catch { /* best effort */ }
    }

    /// <summary>The newest own application and its assignments, oldest first; read-only, stamps nothing.</summary>
    private static async Task<(Bewerbung? Bewerbung, List<BewerbungTestAssignment> Assignments)> FindOwnAssignmentsAsync(
        AppDbContext db, string userId, CancellationToken cancellationToken)
    {
        var bewerbung = await db.Bewerbungen.AsNoTracking()
            .Where(b => b.ApplicantUserId == userId)
            .OrderByDescending(b => b.SubmittedAt)
            .FirstOrDefaultAsync(cancellationToken);
        if (bewerbung is null)
        {
            return (null, []);
        }
        var assignments = await db.BewerbungTestAssignments.AsNoTracking()
            .Where(a => a.BewerbungId == bewerbung.Id)
            .OrderBy(a => a.CreatedAt).ThenBy(a => a.Id)
            .ToListAsync(cancellationToken);
        return (bewerbung, assignments);
    }

    /// <summary>Loads a tracked attempt and proves it belongs to this applicant and is still decidable.</summary>
    /// <remarks>Bundled so a new applicant write path cannot forget one of the three checks. Answers arriving
    /// after the decision change nothing and read as if it were still open.</remarks>
    private static async Task<(BewerbungTestAssignment Assignment, Bewerbung Bewerbung)> LoadOwnAttemptAsync(
        AppDbContext db, string assignmentId, string? userId, CancellationToken cancellationToken)
    {
        var assignment = await db.BewerbungTestAssignments
            .FirstOrDefaultAsync(a => a.Id == assignmentId, cancellationToken)
            ?? throw new InvalidOperationException("Testzuweisung nicht gefunden.");
        var bewerbung = await db.Bewerbungen
            .FirstOrDefaultAsync(b => b.Id == assignment.BewerbungId, cancellationToken)
            ?? throw new InvalidOperationException("Bewerbung nicht gefunden.");
        if (bewerbung.ApplicantUserId != userId)
        {
            throw new UnauthorizedAccessException("Das ist nicht Ihr Test.");
        }
        if (BewerbungStatusDisplay.IsTerminal(bewerbung.Status))
        {
            throw new InvalidOperationException("Über diese Bewerbung ist bereits entschieden.");
        }
        return (assignment, bewerbung);
    }

    /// <summary>The questionnaire with the saved draft folded in; the guard is the caller's.</summary>
    private static async Task<IReadOnlyList<TestQuestionView>> BuildQuestionViewsAsync(
        AppDbContext db, BewerbungTestAssignment assignment, CancellationToken cancellationToken)
    {
        var template = await TestEngine.LoadTemplateAsync(db, assignment.TestId, cancellationToken);
        var draft = await db.BewerbungTestAnswers.AsNoTracking()
            .Where(a => a.AssignmentId == assignment.Id)
            // only the applicant input crosses; the two grading columns on the same row stay in the house
            .Select(a => new BewerbungTestAnswer
            {
                Id = a.Id,
                CreatedAt = a.CreatedAt,
                QuestionId = a.QuestionId,
                SelectedOptionId = a.SelectedOptionId,
                SelectedOptionIds = a.SelectedOptionIds,
                FreeTextAnswer = a.FreeTextAnswer,
            })
            .ToListAsync(cancellationToken);

        // seeded on the attempt as well as the assignment: a reset keeps the row, so without the counter the
        // second attempt would show the identical shuffle
        return TestEngine.BuildQuestionViews(template, draft, $"{assignment.Id}:{assignment.AttemptCount}");
    }

    /// <summary>Hands in the draft as it stands and stamps the marker; true when this caller won the claim.</summary>
    private async Task<bool> CloseExpiredAsync(AppDbContext db, BewerbungTestAssignment assignment,
        Bewerbung bewerbung, DateTime now, CancellationToken cancellationToken)
    {
        // claim first, and only while the row really is overdue: an extension or a reset landing in between
        // sets CompletedAt back to null and would re-arm a plain claim
        if (!await TestAttemptClose.ClaimAsync(db, assignment.Id, now, timedOut: true,
                onlyWhenOverdue: true, cancellationToken))
        {
            return false;
        }
        // the draft rows ARE the submission: nothing is rewritten, only the untouched questions get the
        // empty row the evaluation keys on
        await TestAttemptClose.FillMissingAnswersAsync(db, assignment, cancellationToken);
        db.AuditLogs.Add(ManualAudit.SystemRow(nameof(BewerbungTestAssignment), assignment.Id,
            AuditAction.Modified, ManualAudit.Change("Zeit abgelaufen", null, now)));
        await db.SaveChangesAsync(cancellationToken);
        broadcaster.Report(bewerbung.Id);

        try
        {
            // wrapped so a failed bell cannot roll the stamp back
            if (!string.IsNullOrEmpty(bewerbung.AssignedAgentId))
            {
                await notifications.NotifyAsync(bewerbung.AssignedAgentId, NotificationType.Recruiting,
                    $"Testzeit abgelaufen ({bewerbung.CaseNumber})", $"/bewerbungen/{bewerbung.Id}", cancellationToken);
            }
            await notifications.NotifyAsync(bewerbung.ApplicantUserId, NotificationType.Recruiting,
                "Ihre Bearbeitungszeit ist abgelaufen.", "/portal/status", cancellationToken);
            await applicantMessages.NotifyAsync(bewerbung.ApplicantUserId, ApplicantDmEvent.TestExpired, cancellationToken);
        }
        catch { /* best effort */ }
        return true;
    }

    /// <summary>Writes one answer row per question, creating what is missing; the guard is the caller's.</summary>
    /// <remarks>The validation rules live in <see cref="TestEngine.ApplyAnswers{T}"/>.</remarks>
    private static async Task UpsertAnswersAsync(AppDbContext db, BewerbungTestAssignment assignment,
        IReadOnlyList<TestAnswerInput> answers, bool requireMandatory, CancellationToken cancellationToken)
    {
        var (questions, optionIds) = await TestEngine.LoadShapeAsync(db, assignment.TestId, cancellationToken);
        var existing = await db.BewerbungTestAnswers
            .Where(a => a.AssignmentId == assignment.Id).ToListAsync(cancellationToken);
        TestEngine.ApplyAnswers(questions, optionIds, existing, answers, requireMandatory, questionId =>
        {
            var fresh = new BewerbungTestAnswer { AssignmentId = assignment.Id, QuestionId = questionId };
            db.BewerbungTestAnswers.Add(fresh);
            return fresh;
        });
    }

    /// <summary>Refuse a structural edit while a timed attempt on that test is running.</summary>
    /// <remarks>
    /// Otherwise an applicant is graded on a question they never saw, or an option they already ticked
    /// disappears. Deliberately bounded by the deadline: an attempt without a limit is never live here,
    /// because a started but never submitted one would block the questions forever.
    /// </remarks>
    private static async Task RequireNoLiveAttemptAsync(AppDbContext db, string testId,
        CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var live = await db.BewerbungTestAssignments.AsNoTracking()
            .AnyAsync(a => a.TestId == testId && a.StartedAt != null && a.CompletedAt == null
                && a.DeadlineAt != null && a.DeadlineAt > now, cancellationToken)
            // an agent mid-attempt is graded on the same questions
            || await db.AgentTestAssignments.AsNoTracking()
                .AnyAsync(a => a.TestId == testId && a.StartedAt != null && a.CompletedAt == null
                    && a.DeadlineAt != null && a.DeadlineAt > now, cancellationToken);
        if (live)
        {
            throw new InvalidOperationException(
                "Jemand bearbeitet diesen Test gerade. Fragen und Antwortoptionen sind bis zum Ablauf "
                + "der Bearbeitungszeit gesperrt; Titel, Bestehensgrenze und Bearbeitungszeit gehen weiter.");
        }
    }

    /// <summary>Same guard, reached from a question or option id.</summary>
    private static async Task RequireNoLiveAttemptForQuestionAsync(AppDbContext db, string questionId,
        CancellationToken cancellationToken)
    {
        var testId = await db.BewerbungTestQuestions.AsNoTracking()
            .Where(q => q.Id == questionId).Select(q => q.TestId).FirstOrDefaultAsync(cancellationToken);
        if (!string.IsNullOrEmpty(testId))
        {
            await RequireNoLiveAttemptAsync(db, testId, cancellationToken);
        }
    }

    private static string? Trim(string? value) => TestEngine.Trim(value);
}
