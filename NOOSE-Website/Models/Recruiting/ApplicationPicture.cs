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

    /// <summary>Kind of the application, for the line under the name.</summary>
    public string KindWord => (_b.IsInternal ? "Interne Bewerbung" : _b.Kind == BewerbungKind.Muendlich ? "Mündliche Bewerbung" : "Schriftliche Bewerbung")
        + (_b.PostingTitle is { } job ? $" auf „{job}“" : string.Empty);

    private const int LetterLimit = 420;

    /// <summary>The short letter: who applies for what and when, plus the first of their own words.</summary>
    public Scene Letter
    {
        get
        {
            var oral = _b.Kind == BewerbungKind.Muendlich;
            var meta = $"Bewerbung {(_b.PostingTitle is { } job ? $"auf „{job}“" : "als Agent")}, eingereicht am {_b.SubmittedAt.ToLocalTime():dd.MM.yyyy}."
                + (_b.BirthDate is { } born ? $" Geboren am {born:dd.MM.yyyy}." : string.Empty);
            var words = Short(_b.CoverLetter) ?? Short(_b.PriorExperience)
                ?? (oral ? "Mündlich beworben, ohne Anschreiben." : "Ohne Anschreiben.");
            return Scenes.Scenes.Paper(oral ? "Angaben" : "Anschreiben", _b.Name, meta, words, false,
                ApplicationSections.Address(_b.Id, oral ? ApplicationSections.Details : ApplicationSections.Letter));
        }
    }

    /// <summary>The start of a letter without its greeting, cut after a sentence or a word.</summary>
    public static string? Short(string? letter)
    {
        var lines = (letter ?? string.Empty).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .SkipWhile(l => l.Length < 80 && (l.EndsWith(',') || l.EndsWith('!'))).ToList();
        var text = string.Join('\n', lines);
        if (text.Length == 0)
        {
            return string.IsNullOrWhiteSpace(letter) ? null : letter.Trim();
        }
        if (text.Length <= LetterLimit)
        {
            return text;
        }
        var head = text[..LetterLimit];
        var sentence = head.LastIndexOfAny(['.', '!', '?']);
        if (sentence > LetterLimit / 2)
        {
            return $"{head[..(sentence + 1)]} …";
        }
        var word = head.LastIndexOf(' ');
        return $"{(word > 0 ? head[..word] : head[..(char.IsHighSurrogate(head[^1]) ? head.Length - 1 : head.Length)])} …";
    }

    public string Security => _b.SecurityCheckPassed switch { true => "Bestanden", false => "Nicht bestanden", null => "Noch offen" };

    /// <summary>Every attempt in words.</summary>
    public static string TestWord(BewerbungKind kind, IReadOnlyList<BewerbungTestAssignment>? attempts, DateTime now)
        => kind == BewerbungKind.Muendlich ? "Entfällt"
            : attempts is not { Count: > 0 } ? "Noch offen"
            : string.Join(", ", attempts.Select(a => ApplicationOverview.TestLabel(a, now)));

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
