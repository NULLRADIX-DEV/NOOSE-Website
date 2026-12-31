using NOOSE_Website.Models.Recruiting;

namespace NOOSE_Website.Services.Recruiting;

/// <summary>The film that opens on the first visit to the career page.</summary>
public static class CareerFilm
{
    public const string WidePath = "video/fib-karriere-quer.mp4";
    public const string TallPath = "video/fib-karriere-hoch.mp4";
    public const string WideStillPath = "video/fib-karriere-quer.webp";
    public const string TallStillPath = "video/fib-karriere-hoch.webp";

    /// <summary>Advertises only while a visitor could apply for something.</summary>
    public static bool Plays(IEnumerable<PublicJobPosting> open)
        => open.Any(p => JobPostingRules.Admits(p.Audience, agent: false));
}
