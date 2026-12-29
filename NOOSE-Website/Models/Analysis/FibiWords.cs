using NOOSE_Website.Models.Llm;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Navigation.Shell;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Analysis;

/// <summary>What the pages of FIBI say around the model's own words.</summary>
public static class FibiWords
{
    public const string Address = "/ki-assistent";
    public const string QuotaTab = "kontingent";

    /// <summary>Openers of the record chat; answerable whatever the database holds.</summary>
    public static readonly IReadOnlyList<string> Openers =
    [
        "Was steht diese Woche an?",
        "Wer ist zur Fahndung ausgeschrieben?",
        "Wie lege ich eine Fahndung an?",
    ];

    /// <summary>Openers of the law chat a partner agency sees.</summary>
    public static readonly IReadOnlyList<string> LegalOpeners =
    [
        "Welche Gesetzbücher gibt es?",
        "Was gilt bei Körperverletzung?",
        "Welche Strafe steht auf Geiselnahme?",
    ];

    /// <summary>Chat and quota, the two pages of FIBI.</summary>
    public static IReadOnlyList<SideBlock> Pages(bool quota) =>
    [
        new(null, [new SideLink("Fragen", Address, null, !quota), new SideLink("Mein Kontingent", $"{Address}?tab={QuotaTab}", null, quota)]),
    ];

    /// <summary>Next questions, read off the records the last answer touched; no model is asked.</summary>
    public static IReadOnlyList<string> FollowUps(NooseiChatMessage? last, bool legal)
        => last is not { FromUser: false } ? []
            : last.Sources.Take(2)
                .SelectMany(source => legal
                    ? new[] { $"Wie hängt {source.Name} mit anderen Paragrafen zusammen?" }
                    : [$"Welche Verbindungen hat {source.Name}?", $"Was ist bei {source.Name} zuletzt passiert?"])
                .Take(3)
                .ToList();

    /// <summary>What an answer took: its steps and its price in tokens; null when neither is known.</summary>
    /// <param name="gifted">It ran on the gift, nothing was charged.</param>
    public static string? Effort(NooseiChatMessage answer, bool gifted)
    {
        var steps = answer.Tools.Sum(t => t.Count);
        var parts = new List<string>();
        if (steps > 0)
        {
            parts.Add(NumberWords.Start(NumberWords.Count(steps, "ein Schritt", "Schritte")));
        }
        if (gifted)
        {
            parts.Add("geschenkt");
        }
        else if (answer.QuotaTokens is > 0 and var tokens)
        {
            parts.Add($"{NumberWords.Digits(tokens)} Token");
        }
        return parts.Count == 0 ? null : NumberWords.Start(string.Join(", ", parts));
    }

    /// <summary>One used tool with how often it ran.</summary>
    public static string Step(NooseiToolUse tool)
    {
        if (tool.Count <= 1)
        {
            return tool.Label;
        }
        var times = NumberWords.Of(tool.Count);
        return $"{tool.Label}, {times}{(char.IsDigit(times[0]) ? "-mal" : "mal")}";
    }

    private const int StepSeconds = 4;
    private const int ThinkSeconds = 9;

    private const string ReadStart = "FIBI hat ";
    private const string ReadEnd = " gelesen.";

    /// <summary>What FIBI is at, as far as its last step tells; no news for a while means it writes.</summary>
    /// <param name="step">The last line of the step list.</param>
    /// <param name="quiet">Seconds since that step.</param>
    public static FibiPhase Phase(string step, int quiet)
    {
        if (quiet >= ThinkSeconds)
        {
            return FibiPhase.Writing;
        }
        if (quiet >= StepSeconds || step.StartsWith("FIBI arbeitet", StringComparison.Ordinal))
        {
            return FibiPhase.Thinking;
        }
        return step.Contains(" liest ", StringComparison.Ordinal) || ReadName(step) is not null ? FibiPhase.Reading
            : step.Contains(" bereitet ", StringComparison.Ordinal) ? FibiPhase.Writing
            : FibiPhase.Searching;
    }

    /// <summary>Records the steps name as read, the newest first.</summary>
    public static IReadOnlyList<string> Read(IReadOnlyList<string> steps) => steps.Select(ReadName).OfType<string>().Reverse().Distinct(StringComparer.Ordinal).ToList();

    private static string? ReadName(string step)
        => step.StartsWith(ReadStart, StringComparison.Ordinal) && step.EndsWith(ReadEnd, StringComparison.Ordinal) && step.Length > ReadStart.Length + ReadEnd.Length
            ? step[ReadStart.Length..^ReadEnd.Length]
            : null;

    /// <summary>What the reader has to know about an answer, sentence by sentence.</summary>
    public static IReadOnlyList<string> Caveats(NooseiChatMessage answer)
        => new[]
        {
            answer.Truncated ? "Die Antwort wurde gekürzt." : null,
            answer.Degraded ? "FIBI hatte dabei keinen Zugriff auf die Akten." : null,
            // unproven, not nonexistent
            string.IsNullOrWhiteSpace(answer.UnsupportedNote) ? null : answer.UnsupportedNote.Replace(" — ", ", "),
        }.OfType<string>().ToList();

    /// <summary>Why nothing can be asked right now and what helps; null while asking is possible.</summary>
    public static string? Closed(bool mayAsk, bool configured, LlmQuotaStatus? quota, bool partner = false)
    {
        if (!mayAsk)
        {
            return partner
                ? "In Ihrer Rolle antwortet FIBI nicht. Frühere Unterhaltungen können Sie lesen."
                : "In deiner Rolle antwortet FIBI nicht. Frühere Unterhaltungen kannst du lesen.";
        }
        if (!configured)
        {
            return "FIBI ist nicht eingerichtet. Ein Admin muss Endpoint, Modell und Schlüssel hinterlegen.";
        }
        if (quota is { IsBlocked: true })
        {
            var fresh = quota.NextResetLocal is { } reset ? $" Neues gibt es ab {Day(reset)}." : null;
            return partner
                ? $"Ihr Kontingent ist aufgebraucht.{fresh} Brauchen Sie vorher mehr, fragen Sie bei Atze nach."
                : $"Dein Kontingent ist aufgebraucht.{fresh} Brauchst du vorher mehr, frag bei Atze nach.";
        }
        return quota is { IsDayBlocked: true }
            ? $"Für heute sind {(partner ? "Ihre" : "deine")} {NumberWords.Digits(quota.DailyLimit)} Token verbraucht, morgen früh geht es weiter. Diese Woche bleiben {(partner ? "Ihnen" : "dir")} noch {NumberWords.Digits(quota.Remaining)}."
            : null;
    }

    /// <summary>What is left, for the line under the field.</summary>
    public static string Left(LlmQuotaStatus quota)
        => $"{(quota.UsedShare >= 0.9 ? "Nur noch" : "Noch")} {NumberWords.Digits(Math.Max(0, quota.Remaining))} Token übrig";

    /// <summary>"Montag, 04.01.2027".</summary>
    public static string Day(DateTime local) => local.ToString("dddd, dd.MM.yyyy", NumberWords.German);

    /// <summary>What became of a proposal.</summary>
    public static string State(NooseiProposal proposal)
    {
        var when = proposal.DecidedAt is { } at ? $" am {MonthWords.Moment(at)}" : null;
        return proposal.State switch
        {
            NooseiProposalState.Executed => $"Übernommen{when}",
            NooseiProposalState.Dismissed => $"Verworfen{when}",
            _ => "Vorschlag",
        };
    }
}
