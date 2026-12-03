using System.Text;
using System.Text.RegularExpressions;

namespace NOOSE_Website.Services;

/// <summary>An answer option read from pasted catalog text.</summary>
public sealed record ParsedOption(string Label, bool IsCorrect);

/// <summary>A question read from pasted catalog text.</summary>
/// <param name="Line">1-based line of the question number, for warnings.</param>
public sealed record ParsedQuestion(int Line, string Prompt, IReadOnlyList<ParsedOption> Options)
{
    public int CorrectCount => Options.Count(o => o.IsCorrect);

    /// <summary>Several flagged answers make a tick-box question.</summary>
    public bool AllowMultiple => CorrectCount > 1;

    /// <summary>One point per flagged answer; partial credit stays whole.</summary>
    public int Points => Math.Max(1, CorrectCount);

    /// <summary>Has a prompt, two options and a flagged answer.</summary>
    public bool Importable => Prompt.Length > 0 && Options.Count >= 2 && CorrectCount > 0
        && Options.All(o => o.Label.Length is > 0 and <= TestCatalogParser.MaxOptionLength);
}

/// <summary>Everything a paste produced, warnings included.</summary>
public sealed record ParsedCatalog(IReadOnlyList<ParsedQuestion> Questions, IReadOnlyList<string> Warnings)
{
    public IReadOnlyList<ParsedQuestion> Importable => Questions.Where(q => q.Importable).ToList();
}

/// <summary>Reads catalog text: "1." question, "a." option, "- Richtig" flag.</summary>
public static partial class TestCatalogParser
{
    public const int MaxOptionLength = 500;
    public const int MaxQuestions = 1000;

    [GeneratedRegex(@"^\s*(\d{1,3})[.)]\s+(.*)$")]
    private static partial Regex QuestionStart();

    [GeneratedRegex(@"^\s*([a-z])[.)]\s+(.*)$")]
    private static partial Regex OptionStart();

    [GeneratedRegex(@"\s*[-–—]\s*Richtig\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex CorrectMarker();

    public static ParsedCatalog Parse(string? text)
    {
        var questions = new List<ParsedQuestion>();
        var warnings = new List<string>();
        if (string.IsNullOrWhiteSpace(text))
        {
            return new ParsedCatalog(questions, warnings);
        }

        var lines = Clean(text).Split('\n');
        int? line = null;
        var prompt = new StringBuilder();
        var options = new List<StringBuilder>();
        var blankSinceLast = false;

        void Flush()
        {
            if (line is not { } at)
            {
                return;
            }
            var parsed = options.Select(o => ToOption(o.ToString())).ToList();
            var question = new ParsedQuestion(at, Collapse(prompt.ToString()), parsed);
            line = null;
            prompt.Clear();
            options.Clear();
            if (questions.Count >= MaxQuestions)
            {
                return;
            }
            questions.Add(question);
            if (question.Options.Count < 2)
            {
                warnings.Add($"Zeile {at}: weniger als zwei Antworten, wird übersprungen.");
            }
            else if (question.CorrectCount == 0)
            {
                warnings.Add($"Zeile {at}: keine Antwort als richtig markiert, wird übersprungen.");
            }
            else if (question.Options.Any(o => o.Label.Length > MaxOptionLength))
            {
                warnings.Add($"Zeile {at}: eine Antwort ist länger als {MaxOptionLength} Zeichen, wird übersprungen.");
            }
        }

        for (var i = 0; i < lines.Length; i++)
        {
            var raw = lines[i];
            if (string.IsNullOrWhiteSpace(raw))
            {
                blankSinceLast = true;
                continue;
            }
            if (QuestionStart().Match(raw) is { Success: true } q)
            {
                Flush();
                line = i + 1;
                prompt.Append(q.Groups[2].Value);
            }
            else if (line is not null && OptionStart().Match(raw) is { Success: true } o)
            {
                options.Add(new StringBuilder(o.Groups[2].Value));
            }
            else if (line is null)
            {
                warnings.Add($"Zeile {i + 1}: steht vor der ersten Frage, wird ignoriert.");
            }
            else if (options.Count == 0)
            {
                prompt.Append(' ').Append(raw.Trim());
            }
            else if (blankSinceLast)
            {
                // likely a heading
                warnings.Add($"Zeile {i + 1}: keiner Antwort zuzuordnen, wird ignoriert.");
            }
            else
            {
                options[^1].Append(' ').Append(raw.Trim());
            }
            blankSinceLast = false;
        }
        Flush();
        if (questions.Count >= MaxQuestions)
        {
            warnings.Add($"Mehr als {MaxQuestions} Fragen, der Rest wird ignoriert.");
        }
        return new ParsedCatalog(questions, warnings);
    }

    private static ParsedOption ToOption(string label)
    {
        var text = Collapse(label);
        var marker = CorrectMarker().Match(text);
        return marker.Success
            ? new ParsedOption(text[..marker.Index].TrimEnd(), true)
            : new ParsedOption(text, false);
    }

    private static string Clean(string text) => text
        .Replace("\r\n", "\n").Replace('\r', '\n')
        .Replace("\u200b", "").Replace("\u200c", "").Replace("\u200d", "").Replace("\ufeff", "")
        .Replace('\u00a0', ' ').Replace('\t', ' ');

    private static string Collapse(string value) => string.Join(' ',
        value.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
}
