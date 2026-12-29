using NOOSE_Website.Data.Entities.Recruiting;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Recruiting;

/// <summary>Rows, facts and the picture of job postings, inside and outside.</summary>
public static class JobPostingRows
{
    public const string ListRoute = "/bewerbungen?tab=stellen";
    public const string NewRoute = "/bewerbungen/stellen/neu";

    public static string EditRoute(string id) => $"/bewerbungen/stellen/{id}";

    public static string PublicRoute(string slug) => $"/karriere/{slug}";

    /// <summary>The way to a job: its own steps, the first one lit.</summary>
    public static Scene Course(IReadOnlyList<string> steps)
        => steps.Count < 2 ? Scenes.Scenes.Figure("schild")
            : Scenes.Scenes.Process(steps.Take(JobPostingRules.MaxSteps)
                .Select((s, i) => new SceneLabel(i % 2 == 0 ? "neben o" : "neben u", s)).ToList(), 0);

    /// <summary>One open job on the career page: where it leads and what it draws.</summary>
    public static EntryView Open(PublicJobPosting p) => new(p.Title, Href: PublicRoute(p.Slug), Scene: Course(p.Steps));

    /// <summary>What decides at first sight whether a job fits.</summary>
    public static IReadOnlyList<FactView> Brief(PublicJobPosting p, DateTime today) =>
    [
        new("Art", p.IsNew ? $"{JobPostingRules.Name(p.Kind)}, neu" : JobPostingRules.Name(p.Kind)),
        new("Für wen", JobPostingRules.Name(p.Audience)),
        new("Frist", JobPostingRules.DeadlineWord(p.Deadline, today)),
    ];

    public static IReadOnlyList<FactView> Facts(PublicJobPosting p) =>
    [
        new("Für wen", JobPostingRules.Name(p.Audience)),
        new("Frist", p.Deadline is { } last ? $"{last:dd.MM.yyyy}" : "Keine"),
        new("Dauer", p.Duration),
        new("Vergütung", p.Pay),
        new("Standort", p.Location),
        new("Einheit", p.Unit),
    ];

    /// <summary>One posting in the upkeep.</summary>
    public static EntryView Kept(JobPosting p, int applications, DateTime today)
        => new(p.Title, Expired(p, today) ? "Abgelaufen" : JobPostingRules.Name(p.Status), Meant(p.Kind, p.Audience),
            $"{JobPostingRules.DeadlineWord(p.Deadline, today)}, {applications switch { 0 => "noch keine Bewerbung", 1 => "1 Bewerbung", _ => $"{applications} Bewerbungen" }}",
            EditRoute(p.Id), Scene: Course(JobPostingRules.Lines(p.Steps)));

    /// <summary>One sentence: whether visitors see it.</summary>
    public static string Stand(JobPosting p, DateTime today) => p.Status switch
    {
        JobPostingStatus.Published when Expired(p, today) => "Die Frist ist abgelaufen, öffentlich steht sie nicht mehr.",
        JobPostingStatus.Published => "Ausgeschrieben. Änderungen stehen sofort auf der Karriereseite.",
        JobPostingStatus.Closed => "Geschlossen, öffentlich steht sie nicht mehr.",
        _ => "Noch ein Entwurf, öffentlich nicht zu sehen.",
    };

    private static bool Expired(JobPosting p, DateTime today) => p.Status == JobPostingStatus.Published && !JobPostingRules.IsOpen(p, today);

    private static string Meant(JobPostingKind kind, JobAudience audience) => $"{JobPostingRules.Name(kind)}, für {JobPostingRules.Meant(audience)}";
}
