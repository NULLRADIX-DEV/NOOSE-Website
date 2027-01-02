using System.Text.Json;
using NOOSE_Website.Data.Entities.Recruiting;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Recruiting;

namespace NOOSE_Website.Services;

/// <summary>When a posting is open, for whom, and what its fields may hold.</summary>
public static class JobPostingRules
{
    public const int MaxTitle = 120;
    public const int MaxSummary = 300;
    public const int MaxFact = 80;
    public const int MaxLines = 30;
    public const int MaxLine = 500;
    public const int MaxAlternatives = 6;

    // the picture holds no more
    public const int MaxSteps = 6;
    public const int MaxStep = 32;

    public const int NewDays = 7;
    private const int CountdownDays = 14;
    private const string Or = "oder ";

    public static readonly IReadOnlyList<JobPostingKind> Kinds = Enum.GetValues<JobPostingKind>();

    public static readonly IReadOnlyList<JobAudience> Audiences = [JobAudience.External, JobAudience.Former, JobAudience.Agents];

    private const JobAudience Everyone = JobAudience.External | JobAudience.Former | JobAudience.Agents;

    public static string Name(JobPostingKind kind) => kind switch
    {
        JobPostingKind.Training => "Ausbildung",
        JobPostingKind.Rehire => "Wiedereinstellung",
        JobPostingKind.Leadership => "Führungsposition",
        _ => "Stelle",
    };

    public static string Name(JobPostingStatus status) => status switch
    {
        JobPostingStatus.Published => "Ausgeschrieben",
        JobPostingStatus.Closed => "Geschlossen",
        _ => "Entwurf",
    };

    /// <summary>One group, or several joined, as it stands behind "für".</summary>
    public static string Meant(JobAudience audience)
    {
        if (audience == Everyone)
        {
            return "alle";
        }
        var names = Audiences.Where(a => audience.HasFlag(a)).Select(a => a switch
        {
            JobAudience.External => "Bewerber von außen",
            JobAudience.Former => "ehemalige Agenten",
            _ => "Agenten im Dienst",
        }).ToList();
        return names.Count == 0 ? "niemanden" : string.Join(" und ", names);
    }

    /// <summary>The same with a capital, as a value of its own.</summary>
    public static string Name(JobAudience audience) => Meant(audience) is var text ? char.ToUpperInvariant(text[0]) + text[1..] : text;

    /// <summary>Shown and open for applications; the deadline day still counts.</summary>
    public static bool IsOpen(JobPosting posting, DateTime today)
        => posting.Status == JobPostingStatus.Published && (posting.Deadline is not { } last || today.Date <= last.Date);

    /// <summary>Whether this side may apply; nobody can check who served before.</summary>
    public static bool Admits(JobAudience audience, bool agent)
        => agent ? audience.HasFlag(JobAudience.Agents) : (audience & (JobAudience.External | JobAudience.Former)) != 0;

    /// <summary>Why an application cannot move to this posting, or null; a past deadline is no obstacle.</summary>
    public static string? MoveProblem(JobPosting posting, string? currentId, bool agent)
    {
        if (posting.Id == currentId)
        {
            return "Die Bewerbung läuft schon auf diese Stelle.";
        }
        if (posting.Status != JobPostingStatus.Published)
        {
            return "Diese Stelle ist nicht ausgeschrieben.";
        }
        return Admits(posting.Audience, agent) ? null
            : agent ? "Diese Stelle ist für Bewerber von außen." : "Diese Stelle ist nur für Agenten im Dienst.";
    }

    public static string DeadlineWord(DateTime? deadline, DateTime today)
    {
        if (deadline is not { } last)
        {
            return "Ohne Frist";
        }
        return (last.Date - today.Date).Days switch
        {
            < 0 => "Abgelaufen",
            0 => "Nur noch heute",
            1 => "Noch 1 Tag",
            <= CountdownDays and var days => $"Noch {days} Tage",
            _ => $"Bis {last:dd.MM.yyyy}",
        };
    }

    public static bool IsNew(DateTime? publishedAtUtc, DateTime nowUtc)
        => publishedAtUtc is { } at && nowUtc - at < TimeSpan.FromDays(NewDays);

    /// <summary>Entries of a list field, one per line; bullets typed by hand are dropped.</summary>
    public static IReadOnlyList<string> Lines(string? text)
        => (text ?? string.Empty).Split('\n').Select(l => l.Trim().TrimStart('•', '-', '*').Trim()).Where(l => l.Length > 0).ToList();

    public static IReadOnlyList<CareerRequirement> Requirements(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }
        try
        {
            return (JsonSerializer.Deserialize<List<CareerRequirement>>(json) ?? [])
                .Where(r => !string.IsNullOrWhiteSpace(r.Text)).ToList();
        }
        catch (JsonException)
        {
            return [];
        }
    }

    /// <summary>The form's text into requirements.</summary>
    public static List<CareerRequirement> ReadRequirements(string? text)
    {
        var found = new List<CareerRequirement>();
        foreach (var line in Lines(text))
        {
            if (found.Count > 0 && line.StartsWith(Or, StringComparison.OrdinalIgnoreCase))
            {
                found[^1].Alternatives.Add(line[Or.Length..].Trim());
            }
            else
            {
                found.Add(new CareerRequirement { Text = line });
            }
        }
        return found;
    }

    /// <summary>Requirements back into the form's text.</summary>
    public static string WriteRequirements(IEnumerable<CareerRequirement> requirements)
        => string.Join('\n', requirements.SelectMany(r => (r.Alternatives ?? []).Select(a => Or + a).Prepend(r.Text)));

    /// <summary>What is wrong with the form, or null.</summary>
    public static string? Problem(JobPostingInput input)
    {
        if (string.IsNullOrWhiteSpace(input.Title))
        {
            return "Bitte einen Titel angeben.";
        }
        if (input.Title.Trim().Length > MaxTitle)
        {
            return $"Der Titel darf höchstens {MaxTitle} Zeichen haben.";
        }
        if (input.Summary?.Trim().Length > MaxSummary)
        {
            return $"Der Kurztext darf höchstens {MaxSummary} Zeichen haben.";
        }
        if (input.Audience == JobAudience.None)
        {
            return "Bitte wählen, für wen die Stelle ist.";
        }
        if (new[] { input.Unit, input.Location, input.Duration, input.Pay }.Any(f => f?.Trim().Length > MaxFact))
        {
            return $"Einheit, Standort, Dauer und Vergütung dürfen je höchstens {MaxFact} Zeichen haben.";
        }
        var steps = Lines(input.Steps);
        if (steps.Count > MaxSteps || steps.Any(s => s.Length > MaxStep))
        {
            return $"Das Auswahlverfahren hat höchstens {MaxSteps} Schritte mit je {MaxStep} Zeichen.";
        }
        var requirements = ReadRequirements(input.Requirements);
        if (requirements.Any(r => r.Alternatives.Count > MaxAlternatives))
        {
            return $"Eine Anforderung darf höchstens {MaxAlternatives} Alternativen haben.";
        }
        var lists = new[] { Lines(input.Tasks), Lines(input.Offer), Lines(input.Requirements) };
        if (Lines(input.Tasks).Count > MaxLines || Lines(input.Offer).Count > MaxLines || requirements.Count > MaxLines)
        {
            return $"Jede Liste darf höchstens {MaxLines} Punkte haben.";
        }
        return lists.Any(l => l.Any(x => x.Length > MaxLine)) ? $"Ein Punkt darf höchstens {MaxLine} Zeichen haben." : null;
    }

    public static PublicJobPosting Outward(JobPosting p, DateTime nowUtc)
        => new(p.Slug, p.Title, p.Summary, p.Kind, p.Audience, p.Unit, p.Location, p.Duration, p.Pay, p.Deadline,
            IsNew(p.PublishedAt, nowUtc), Lines(p.Tasks), Lines(p.Steps), Lines(p.Offer), Requirements(p.RequirementsJson));

    public static JobPostingInput Editable(JobPosting p) => new()
    {
        Title = p.Title,
        Summary = p.Summary,
        Kind = p.Kind,
        Audience = p.Audience,
        Unit = p.Unit,
        Location = p.Location,
        Duration = p.Duration,
        Pay = p.Pay,
        Deadline = p.Deadline,
        Tasks = p.Tasks,
        Steps = p.Steps,
        Offer = p.Offer,
        Requirements = WriteRequirements(Requirements(p.RequirementsJson)),
    };
}
