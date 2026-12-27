using System.Globalization;
using NOOSE_Website.Data.Entities.Recruiting;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.People;
using NOOSE_Website.Models.Scenes;

namespace NOOSE_Website.Models.Recruiting;

/// <summary>The one gate to an applicant's personal data on the record: words, facts and pictures.</summary>
public sealed class ApplicationPicture
{
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    private readonly Bewerbung _b;

    private ApplicationPicture(Bewerbung application)
    {
        _b = application;
        Look = PersonLook.Parse(application.Look);
    }

    /// <summary>Null for someone who may not read applications.</summary>
    public static ApplicationPicture? For(Bewerbung? application, ApplicationViewer viewer)
        => application is null || !viewer.Staff ? null : new ApplicationPicture(application);

    public PersonLook? Look { get; }

    public string Name => _b.Name;

    public string FirstName => FirstOf(_b.Name);

    public string Alias => $"{(_b.Kind == BewerbungKind.Muendlich ? "Mündliche" : "Schriftliche")} Bewerbung, {_b.CaseNumber}";

    /// <summary>First sentence of the experience, else of the cover letter.</summary>
    public string? Summary => ListWording.Summary(_b.PriorExperience) ?? ListWording.Summary(_b.CoverLetter);

    public Scene Portrait => Scenes.Scenes.Portrait(Look);

    /// <summary>The path of the procedure; an oral application has no test.</summary>
    public Scene Path
    {
        get
        {
            var oral = _b.Kind == BewerbungKind.Muendlich;
            var at = ApplicationSteps.Index(_b.Status);
            var steps = ApplicationSteps.Words.Where((_, i) => !(oral && i == 2)).ToList();
            if (oral && at > 2)
            {
                at--;
            }
            var ended = BewerbungStatusDisplay.IsTerminal(_b.Status);
            var sides = new[] { "neben o", "neben r", "neben o", oral ? "neben o" : "neben u", "neben o" };
            return Scenes.Scenes.Process(steps
                .Select((step, i) => new SceneLabel(sides[i], i == at && ended ? ApplicationSteps.Word(_b.Status) : step))
                .ToList(), at);
        }
    }

    /// <summary>The six facts of the overview.</summary>
    public IReadOnlyList<FactView> Facts(IReadOnlyList<BewerbungTestAssignment> attempts, ApplicationRatingView? rating, DateTime now)
        => FactSelection.Take(
        [
            new("Schritt", ApplicationSteps.Word(_b.Status), _b.Status == BewerbungStatus.Abgelehnt),
            new("Bearbeitung", string.IsNullOrWhiteSpace(_b.AssignedAgentName) ? "Niemand" : _b.AssignedAgentName),
            new("Eingang", ListWording.Day(_b.SubmittedAt, now)),
            new("Sicherheit", Security, _b.SecurityCheckPassed == false),
            new("Test", TestWord(_b.Kind, attempts, now)),
            new("Bewertung", RatingWord(rating)),
        ]);

    public string Security => _b.SecurityCheckPassed switch { true => "Bestanden", false => "Nicht bestanden", null => "Noch offen" };

    /// <summary>Every attempt in words.</summary>
    public static string TestWord(BewerbungKind kind, IReadOnlyList<BewerbungTestAssignment>? attempts, DateTime now)
        => kind == BewerbungKind.Muendlich ? "Entfällt"
            : attempts is not { Count: > 0 } ? "Noch offen"
            : string.Join(", ", attempts.Select(a => ApplicationOverview.TestLabel(a, now).Replace(" · ", ", ")));

    /// <summary>The average once revealed, else only that there are ratings.</summary>
    public static string RatingWord(ApplicationRatingView? rating)
    {
        if (rating is null || rating.RaterCount == 0)
        {
            return "Noch offen";
        }
        return rating.Revealed && rating.Summary?.Total is { } total
            ? $"{total.ToString("0.0", German)} von {RatingMax}"
            : "Erst nach deiner eigenen";
    }

    private const int RatingMax = Services.RatingRules.Max;

    private static string FirstOf(string name)
        => name.Split(' ', StringSplitOptions.RemoveEmptyEntries) is [var first, ..] ? first : name;
}
