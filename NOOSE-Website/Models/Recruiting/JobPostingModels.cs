using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Models.Recruiting;

/// <summary>One open job as a visitor sees it.</summary>
/// <remarks>Outward: no id, no author, no state.</remarks>
public sealed record PublicJobPosting(string Slug, string Title, string? Summary, JobPostingKind Kind, JobAudience Audience,
    string? Unit, string? Location, string? Duration, string? Pay, DateTime? Deadline, bool IsNew,
    IReadOnlyList<string> Tasks, IReadOnlyList<string> Steps, IReadOnlyList<string> Offer,
    IReadOnlyList<CareerRequirement> Requirements);

/// <summary>The form of one posting; lists are text with one entry per line.</summary>
public sealed record JobPostingInput
{
    public string Title { get; set; } = string.Empty;
    public string? Summary { get; set; }
    public JobPostingKind Kind { get; set; }
    public JobAudience Audience { get; set; } = JobAudience.External;
    public string? Unit { get; set; }
    public string? Location { get; set; } = "Los Santos";
    public string? Duration { get; set; }
    public string? Pay { get; set; }
    public DateTime? Deadline { get; set; }
    public string? Tasks { get; set; }
    public string? Steps { get; set; } = "Bewerbung\nSicherheitsüberprüfung\nEignungstest\nGespräch\nEntscheidung";
    public string? Offer { get; set; }

    /// <summary>A line that starts with "oder" is an alternative to the one above.</summary>
    public string? Requirements { get; set; }
}
