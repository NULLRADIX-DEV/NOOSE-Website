using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Recruiting;

namespace NOOSE_Website.Models.Tests;

/// <summary>One possible answer as the page offers it.</summary>
public sealed record TestChoice(string Key, string Label, bool Picked);

/// <summary>The answers of a running attempt; it knows nothing but what the taker typed.</summary>
public sealed class TestPaper
{
    private const string Yes = "Ja";
    private const string No = "Nein";

    private readonly Dictionary<string, HashSet<string>> _picked = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _written = new(StringComparer.Ordinal);

    /// <summary>Starts from the saved draft.</summary>
    public TestPaper(IReadOnlyList<TestQuestionView> questions)
    {
        Questions = questions;
        foreach (var q in questions)
        {
            if (q.Type != TestQuestionType.MultipleChoice)
            {
                if (q.SavedFreeText is { Length: > 0 } saved)
                {
                    _written[q.QuestionId] = saved;
                }
                continue;
            }
            var options = q.AllowMultiple ? q.SavedOptionIds : q.SavedOptionIds.Take(1);
            if (options.ToHashSet(StringComparer.Ordinal) is { Count: > 0 } set)
            {
                _picked[q.QuestionId] = set;
            }
        }
    }

    public IReadOnlyList<TestQuestionView> Questions { get; }

    public int Count => Questions.Count;

    /// <summary>Whether input changed since the last save.</summary>
    public bool Dirty { get; private set; }

    public void MarkClean() => Dirty = false;

    public void MarkDirty() => Dirty = true;

    public bool IsAnswered(int index)
    {
        var q = Questions[index];
        return q.Type == TestQuestionType.MultipleChoice
            ? _picked.TryGetValue(q.QuestionId, out var set) && set.Count > 0
            : !string.IsNullOrWhiteSpace(_written.GetValueOrDefault(q.QuestionId));
    }

    public int Answered => Enumerable.Range(0, Count).Count(IsAnswered);

    /// <summary>Places of the required questions without an answer.</summary>
    public IReadOnlyList<int> OpenRequired => Enumerable.Range(0, Count).Where(i => Questions[i].Required && !IsAnswered(i)).ToList();

    /// <summary>What can be picked; nothing for a question answered in words.</summary>
    public IReadOnlyList<TestChoice> Choices(TestQuestionView q) => q.Type switch
    {
        TestQuestionType.MultipleChoice => q.Options
            .Select(o => new TestChoice(o.OptionId, o.Label, _picked.TryGetValue(q.QuestionId, out var set) && set.Contains(o.OptionId)))
            .ToList(),
        TestQuestionType.YesNo => new[] { Yes, No }.Select(w => new TestChoice(w, w, _written.GetValueOrDefault(q.QuestionId) == w)).ToList(),
        _ => [],
    };

    /// <summary>Picks an answer; only a question with several takes one back.</summary>
    public void Pick(TestQuestionView q, string key, bool on)
    {
        if (q.Type == TestQuestionType.YesNo)
        {
            if (on && key is Yes or No)
            {
                Write(q, key);
            }
            return;
        }
        if (q.Type != TestQuestionType.MultipleChoice || q.Options.All(o => o.OptionId != key))
        {
            return;
        }
        if (!q.AllowMultiple)
        {
            if (!on)
            {
                return;
            }
            _picked[q.QuestionId] = [key];
        }
        else
        {
            if (!_picked.TryGetValue(q.QuestionId, out var set))
            {
                _picked[q.QuestionId] = set = new HashSet<string>(StringComparer.Ordinal);
            }
            if (on)
            {
                set.Add(key);
            }
            else
            {
                set.Remove(key);
            }
        }
        Dirty = true;
    }

    public string? Written(TestQuestionView q) => _written.GetValueOrDefault(q.QuestionId);

    public void Write(TestQuestionView q, string? text)
    {
        _written[q.QuestionId] = text ?? string.Empty;
        Dirty = true;
    }

    /// <summary>The answers in the shape the service accepts.</summary>
    public List<TestAnswerInput> Collect()
        => Questions.Select(q => q.Type == TestQuestionType.MultipleChoice
                ? new TestAnswerInput
                {
                    QuestionId = q.QuestionId,
                    SelectedOptionIds = _picked.TryGetValue(q.QuestionId, out var set) ? set.ToList() : [],
                }
                : new TestAnswerInput { QuestionId = q.QuestionId, FreeText = _written.GetValueOrDefault(q.QuestionId) })
            .ToList();
}
