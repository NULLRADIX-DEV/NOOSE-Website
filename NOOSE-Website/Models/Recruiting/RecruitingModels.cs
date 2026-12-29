using NOOSE_Website.Data.Entities.Recruiting;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Models.Recruiting;

/// <summary>Applicant form input for a new application.</summary>
public class BewerbungSubmitModel
{
    /// <summary>Address of the posting it answers.</summary>
    public string? PostingSlug { get; set; }

    public BewerbungKind Kind { get; set; }
    public string? AcademicDegree { get; set; }
    public string Name { get; set; } = string.Empty;
    public DateTime? BirthDate { get; set; }
    public string? Employer { get; set; }
    public string? PriorExperience { get; set; }
    public string? CoverLetter { get; set; }
    public bool? StreamConsent { get; set; }
    public List<ApplicationReference> References { get; set; } = [];
    public List<ReliabilityAnswer> Reliability { get; set; } = ReliabilityQuestions.NewAnswers();
}

/// <summary>Info about an application's linked Person file (threat score), for the HRB panel.</summary>
public record LinkedPersonInfo(
    string PersonId,
    string Name,
    string CaseNumber,
    int? ThreatScore,
    int? ThreatConfidence,
    DateTime? ScoreCalculatedAt,
    DocumentClassification SecrecyLevel);

/// <summary>An active recruitment ban or blacklist entry, for the HRB panel and the applicant gate.</summary>
public record BewerbungssperreInfo(
    string Id,
    string AgentId,
    string? DiscordId,
    string? ApplicantName,
    string? BewerbungId,
    bool IsBlacklist,
    DateTime? BannedUntil,
    string? Reason,
    DateTime CreatedAt,
    string? CreatedByName,
    string? CreatedById = null);

/// <summary>An applicant-facing view of an assigned test.</summary>
/// <remarks>Deliberately carries no points, no answer key and no verdict: the applicant must not learn
/// the outcome. CaseNumber is here only to watermark the questionnaire. The timing fields are the
/// applicant's own attempt clock and the saved answers are their own input echoed back — when the
/// deadline is written no answer exists yet, so it cannot be a function of correctness.</remarks>
/// <param name="DeadlineAt">End of their own processing time, UTC; null means this attempt has no limit.</param>
/// <param name="TimedOut">The clock closed the attempt rather than they did — they watched it run out.</param>
/// <param name="TimeLimitMinutes">Configured minutes, so the start gate can warn before the clock runs.</param>
/// <param name="AttemptNumber">Which attempt this is; the write paths refuse a payload from an older one.</param>
public record TestView(
    string AssignmentId,
    int AttemptNumber,
    string CaseNumber,
    string Title,
    string? Description,
    bool Completed,
    DateTime? DeadlineAt,
    bool TimedOut,
    int? TimeLimitMinutes,
    IReadOnlyList<TestQuestionView> Questions);

/// <param name="AllowMultiple">Shape of the form control, not a hint at the key: it is the author's own switch.</param>
/// <param name="SavedOptionIds">The applicant's own saved answer, echoed back so a reload loses nothing.</param>
/// <param name="SavedFreeText">Same for free text and yes/no; their input, never a key.</param>
public record TestQuestionView(
    string QuestionId,
    TestQuestionType Type,
    string Prompt,
    bool Required,
    bool AllowMultiple,
    IReadOnlyList<string> SavedOptionIds,
    string? SavedFreeText,
    IReadOnlyList<TestOptionView> Options);

public record TestOptionView(string OptionId, string Label);

/// <summary>Applicant-facing summary of an assigned test; deliberately carries no questions.</summary>
/// <remarks>Read by the status page and by the start gate, and it must never stamp the clock. The
/// questions travel only with GetAssignedForApplicantAsync, which is what starts the attempt.</remarks>
public record TestStatusView(
    string AssignmentId,
    string Title,
    string? Description,
    bool Completed,
    DateTime? StartedAt,
    DateTime? DeadlineAt,
    bool TimedOut,
    int? TimeLimitMinutes);

/// <summary>What one draft save learned; nothing is thrown for a race the applicant did not cause.</summary>
/// <remarks>Returning the deadline re-syncs a running countdown, so an extension granted by HRB reaches
/// it within one autosave interval and a drifted client is corrected without a push channel.</remarks>
public record TestDraftResult(TestDraftOutcome Outcome, DateTime? DeadlineAt);

/// <summary>Whether a draft save landed or the attempt was already closed underneath it.</summary>
public enum TestDraftOutcome
{
    Saved = 0,
    Closed = 1,
}

/// <summary>Whether the applicant's own submission closed the attempt, or the clock got there first.</summary>
public enum TestSubmitOutcome
{
    Submitted = 0,
    ClosedByTimeout = 1,
}

/// <summary>One applicant answer being submitted.</summary>
public class TestAnswerInput
{
    public string QuestionId { get; set; } = string.Empty;

    /// <summary>Every ticked option; a single-choice question sends exactly one.</summary>
    public IReadOnlyList<string> SelectedOptionIds { get; set; } = [];

    public string? FreeText { get; set; }
}

/// <summary>HRB evaluation view of a completed test.</summary>
/// <param name="GradedAt">Set once the grading was declared finished; the totals are then the frozen ones.</param>
public record TestEvaluation(
    string Title,
    DateTime? CompletedAt,
    int TotalPoints,
    int MaxPoints,
    int? PassPercent,
    DateTime? GradedAt,
    string? GradedByName,
    IReadOnlyList<TestEvaluationItem> Items)
{
    public int Percent => MaxPoints > 0 ? (int)Math.Round(100.0 * TotalPoints / MaxPoints) : 0;
    public bool? Passed => PassPercent is null ? null : Percent >= PassPercent.Value;

    /// <summary>Questions neither the machine nor the grader has decided; grading cannot be closed while any remain.</summary>
    public int OpenCount => Items.Count(i => !i.IsGraded);
}

/// <param name="QuestionId">The grade is keyed on the question, not on an answer row: a question added after the
/// applicant submitted has no row and would otherwise count against the maximum without ever being gradeable.</param>
public record TestEvaluationItem(
    string? AnswerId,
    string QuestionId,
    TestQuestionType Type,
    string Prompt,
    string? AnswerText,
    bool? AutoCorrect,
    bool? ManualCorrect,
    int? ManualPoints,
    bool? EffectiveCorrect,
    int Points,
    int AwardedPoints,
    string? CorrectAnswer,
    IReadOnlyList<string> MatchedKeywords,
    IReadOnlyList<string> MissedKeywords,
    IReadOnlyList<TestEvaluationOption>? Options = null,
    string? Category = null)
{
    /// <summary>Decided by the machine or by hand; an undecidable question stays open until someone awards points.</summary>
    /// <remarks>A question worth nothing has nothing to award, so a self-assessment item never blocks closing.</remarks>
    public bool IsGraded => Points == 0 || ManualPoints is not null || EffectiveCorrect is not null;
}

/// <summary>One option of a choice question as the grader sees it.</summary>
public record TestEvaluationOption(string Label, bool IsCorrect, bool Ticked);

/// <summary>HRB test-builder model: test, questions, options and draw rules.</summary>
public record TestEditModel(BewerbungTest Test, IReadOnlyList<TestQuestionEdit> Questions,
    IReadOnlyList<BewerbungTestDrawRule> DrawRules)
{
    /// <summary>A pool test hands each attempt only its drawn questions.</summary>
    public bool IsPool => DrawRules.Count > 0;
}

/// <summary>One row of the draw-rule editor; an empty category draws from every question.</summary>
public record DrawRuleInput(string Category, int Count);

/// <summary>One catalog row with the figures the list shows.</summary>
/// <param name="QuestionCount">Every question of the pool.</param>
/// <param name="MaxPoints">The most one attempt can bring, not the sum of the pool.</param>
/// <param name="DrawCount">Questions one attempt gets; null without a draw.</param>
public record TestCatalogRow(BewerbungTest Test, int QuestionCount, int MaxPoints, int? DrawCount)
{
    /// <summary>What the cheapest draw brings; the same as the most where the draw changes nothing.</summary>
    public int LeastPoints { get; init; } = MaxPoints;
}

/// <summary>A whole question as the editor dialog saves it.</summary>
public sealed class TestQuestionInput
{
    public TestQuestionType Type { get; set; } = TestQuestionType.MultipleChoice;
    public string Prompt { get; set; } = string.Empty;
    public bool Required { get; set; } = true;
    public int Points { get; set; } = 1;
    public bool? CorrectYesNo { get; set; }
    public string? Keywords { get; set; }
    public int? MinKeywordHits { get; set; }
    public bool KeepOptionOrder { get; set; }
    public bool AllowMultiple { get; set; }
    public bool PartialCredit { get; set; }
    public string? Category { get; set; }
    public string? Section { get; set; }
    public List<TestOptionInput> Options { get; set; } = [];

    /// <summary>Editable copy of a stored question.</summary>
    public static TestQuestionInput From(TestQuestionEdit edit) => new()
    {
        Type = edit.Question.Type,
        Prompt = edit.Question.Prompt,
        Required = edit.Question.Required,
        Points = edit.Question.Points,
        CorrectYesNo = edit.Question.CorrectYesNo,
        Keywords = edit.Question.Keywords,
        MinKeywordHits = edit.Question.MinKeywordHits,
        KeepOptionOrder = edit.Question.KeepOptionOrder,
        AllowMultiple = edit.Question.AllowMultiple,
        PartialCredit = edit.Question.PartialCredit,
        Category = edit.Question.Category,
        Section = edit.Question.Section,
        Options = edit.Options.Select(o => new TestOptionInput { Id = o.Id, Label = o.Label, IsCorrect = o.IsCorrect }).ToList(),
    };
}

/// <summary>One answer option; no id means new.</summary>
public sealed class TestOptionInput
{
    public string? Id { get; set; }
    public string Label { get; set; } = string.Empty;
    public bool IsCorrect { get; set; }
}

public record TestQuestionEdit(BewerbungTestQuestion Question, IReadOnlyList<BewerbungTestOption> Options);
