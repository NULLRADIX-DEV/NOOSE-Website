namespace NOOSE_Website.Services;

/// <summary>A kind of contribution the leaderboard scores.</summary>
public enum ScoreKind
{
    Person,
    Organisation,
    DrugRoute,
    Case,
    Operation,
    Investigation,
    Interrogation,
    Evidence,
    InvestigationNote,
    Charge,
    InvestigationPerson,
    LogEntry,
    Activity,
    Document,
    InformantMeeting,
    Warrant,
    PersonDoc,
    Observation,
    OperationDuty,
    OperationLead,
    Link,
    Membership,
    Classification,
    SolvedCase,
    Photo,
}

/// <summary>Leaderboard column a contribution is counted in.</summary>
public enum ScoreColumn { Records, Reports, Operations, Docs, Observations, Links, Classifications, SolvedCases, Photos }

/// <summary>What one contribution of a kind is worth.</summary>
public sealed record ScoreWeight(ScoreColumn Column, int Base, int TextCap = 0, bool Html = false, int MinChars = 0);

/// <summary>The point weights and the text bonus behind the leaderboard.</summary>
public static class ScoringRules
{
    /// <summary>Characters per step of the square-root text bonus.</summary>
    public const int CharsPerStep = 25;

    /// <summary>Photos per agent and record that earn points.</summary>
    public const int PhotosPerRecord = 5;

    /// <summary>Weights per kind; the text cap is the most a long text adds.</summary>
    public static readonly IReadOnlyDictionary<ScoreKind, ScoreWeight> Weights = new Dictionary<ScoreKind, ScoreWeight>
    {
        [ScoreKind.Person] = new(ScoreColumn.Records, 3, TextCap: 4),
        [ScoreKind.Organisation] = new(ScoreColumn.Records, 5, TextCap: 6),
        [ScoreKind.DrugRoute] = new(ScoreColumn.Records, 5, TextCap: 6),
        [ScoreKind.Case] = new(ScoreColumn.Records, 5, TextCap: 10),
        [ScoreKind.Operation] = new(ScoreColumn.Records, 10, TextCap: 20),
        [ScoreKind.Investigation] = new(ScoreColumn.Records, 10, TextCap: 20, Html: true),
        [ScoreKind.Interrogation] = new(ScoreColumn.Reports, 6, TextCap: 15),
        [ScoreKind.Evidence] = new(ScoreColumn.Reports, 3, TextCap: 6),
        [ScoreKind.InvestigationNote] = new(ScoreColumn.Reports, 2, TextCap: 6, MinChars: 15),
        [ScoreKind.Charge] = new(ScoreColumn.Records, 2),
        [ScoreKind.InvestigationPerson] = new(ScoreColumn.Records, 1, TextCap: 3),
        [ScoreKind.LogEntry] = new(ScoreColumn.Reports, 2, TextCap: 6, MinChars: 15),
        [ScoreKind.Activity] = new(ScoreColumn.Reports, 3, TextCap: 15, Html: true),
        [ScoreKind.Document] = new(ScoreColumn.Reports, 4, TextCap: 20, Html: true),
        [ScoreKind.InformantMeeting] = new(ScoreColumn.Reports, 3, TextCap: 8),
        [ScoreKind.Warrant] = new(ScoreColumn.Reports, 3, TextCap: 6),
        [ScoreKind.PersonDoc] = new(ScoreColumn.Docs, 4, TextCap: 10),
        [ScoreKind.Observation] = new(ScoreColumn.Observations, 3, TextCap: 8),
        [ScoreKind.OperationDuty] = new(ScoreColumn.Operations, 3),
        [ScoreKind.OperationLead] = new(ScoreColumn.Operations, 5),
        [ScoreKind.Link] = new(ScoreColumn.Links, 1),
        [ScoreKind.Membership] = new(ScoreColumn.Links, 1),
        [ScoreKind.Classification] = new(ScoreColumn.Classifications, 3),
        [ScoreKind.SolvedCase] = new(ScoreColumn.SolvedCases, 10),
        [ScoreKind.Photo] = new(ScoreColumn.Photos, 2),
    };

    /// <summary>Base and text points for one contribution; a too-short entry earns nothing.</summary>
    public static (int Base, int Text) Score(ScoreKind kind, int chars)
    {
        var w = Weights[kind];
        // discount markup
        var written = w.Html ? chars / 2 : Math.Max(chars, 0);
        if (written < w.MinChars)
        {
            return (0, 0);
        }
        return (w.Base, TextBonus(written, w.TextCap));
    }

    /// <summary>Text points alone for a text of the given length.</summary>
    public static int Text(ScoreKind kind, int chars) => Score(kind, chars).Text;

    /// <summary>Square-root bonus for written characters, capped.</summary>
    public static int TextBonus(int chars, int cap)
        => cap <= 0 || chars < CharsPerStep ? 0 : Math.Min(cap, (int)Math.Sqrt(chars / (double)CharsPerStep));
}
