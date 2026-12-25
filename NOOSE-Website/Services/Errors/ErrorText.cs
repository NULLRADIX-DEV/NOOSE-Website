using System.Text;
using System.Text.RegularExpressions;

namespace NOOSE_Website.Services.Errors;

/// <summary>Error texts without names and values, as they may be stored.</summary>
public static partial class ErrorText
{
    /// <summary>Stands in for a message our own code worded.</summary>
    public const string OwnTextOmitted = "(eigener Hinweistext, nicht gespeichert)";

    private const int MaxDescribed = 5;
    private const string Separator = " → ";
    private const string Mask = "…";

    /// <summary>A text on one line with quoted values, addresses, ids and long numbers masked.</summary>
    public static string Clean(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return "";
        }
        // order matters
        text = Whitespace().Replace(text, " ").Trim();
        text = Url().Replace(text, Mask);
        text = Email().Replace(text, Mask);
        text = DoubleQuoted().Replace(text, "\"…\"");
        text = TypographicQuoted().Replace(text, "„…“");
        text = DatabaseValue().Replace(text, "'…'");
        text = SingleQuoted().Replace(text, "'…'");
        text = Id().Replace(text, Mask);
        return LongNumber().Replace(text, Mask);
    }

    /// <summary>Cleaned messages from the outer to the inner error.</summary>
    public static string Describe(Exception ex)
    {
        var parts = new List<string>();
        foreach (var current in Walk(ex))
        {
            // repeats the inner ones
            if (current is AggregateException)
            {
                continue;
            }
            var part = ErrorRules.HasOwnText(current) ? OwnTextOmitted : Clean(current.Message);
            if (part.Length == 0)
            {
                continue;
            }
            parts.Add(part);
            if (parts.Count == MaxDescribed)
            {
                break;
            }
        }
        return Cut(string.Join(Separator, parts));
    }

    /// <summary>Types and stack traces from the outer to the inner error, without any message.</summary>
    public static string Trace(Exception ex)
    {
        var trace = new StringBuilder();
        foreach (var current in Walk(ex))
        {
            trace.Append(current.GetType().FullName ?? current.GetType().Name).Append('\n');
            if (current.StackTrace is { } stack)
            {
                trace.Append(stack).Append('\n');
            }
            if (trace.Length >= ErrorRules.MaxTraceLength)
            {
                break;
            }
        }
        if (trace.Length > ErrorRules.MaxTraceLength)
        {
            trace.Length = ErrorRules.MaxTraceLength;
        }
        return trace.ToString();
    }

    // depth first, outer first
    private static IEnumerable<Exception> Walk(Exception ex)
    {
        var open = new Stack<Exception>();
        open.Push(ex);
        while (open.TryPop(out var current))
        {
            yield return current;
            if (current is AggregateException aggregate)
            {
                for (var i = aggregate.InnerExceptions.Count - 1; i >= 0; i--)
                {
                    open.Push(aggregate.InnerExceptions[i]);
                }
            }
            else if (current.InnerException is { } inner)
            {
                open.Push(inner);
            }
        }
    }

    private static string Cut(string text)
    {
        if (text.Length <= ErrorRules.MaxTextLength)
        {
            return text;
        }
        var length = ErrorRules.MaxTextLength - Mask.Length;
        // keep pairs whole
        if (char.IsHighSurrogate(text[length - 1]))
        {
            length--;
        }
        return text[..length] + Mask;
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    // keeps closing quotes
    [GeneratedRegex(@"https?://[^\s""'“”«»‘’]+")]
    private static partial Regex Url();

    [GeneratedRegex(@"[\w.+-]+@[\w-]+(\.[\w-]+)+")]
    private static partial Regex Email();

    [GeneratedRegex("""
        "[^"]*("|$)
        """)]
    private static partial Regex DoubleQuoted();

    // ’ is apostrophe
    [GeneratedRegex(@"‚[^‘]*(‘|$)|([„“”‚‘«»]|(?<!\p{L})’)([^„“”‚‘’«»]|(?<=\p{L})’(?=\p{L}))*([„“”‚‘«»]|(?<!\p{L})’|’(?!\p{L})|$)")]
    private static partial Regex TypographicQuoted();

    // values hold apostrophes
    [GeneratedRegex(@"(?<=\bentry )'.*'(?= for key )|(?<=\bvalue:? )'.*'(?= for column )|(?<=\bTruncated incorrect \w+ value: )'.*'$")]
    private static partial Regex DatabaseValue();

    // apostrophes inside words
    [GeneratedRegex(@"(?<![\p{L}\p{N}])'.*?('(?![\p{L}\p{N}])|$)")]
    private static partial Regex SingleQuoted();

    [GeneratedRegex(@"\b[0-9a-fA-F]{8}-?([0-9a-fA-F]{4}-?){3}[0-9a-fA-F]{12}\b")]
    private static partial Regex Id();

    [GeneratedRegex(@"\d{4,}")]
    private static partial Regex LongNumber();
}
