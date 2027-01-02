namespace NOOSE_Website.Models.Recruiting;

/// <summary>Length limits of the short text fields in the application form.</summary>
public static class ApplicationFields
{
    public const int MaxDegreeLength = 64;
    public const int MaxNameLength = 200;
    public const int MaxEmployerLength = 200;

    /// <summary>The first field that is too long, or null.</summary>
    public static string? Validate(BewerbungSubmitModel model)
        => TooLong("Der akademische Grad", model.AcademicDegree, MaxDegreeLength)
            ?? TooLong("Der Name", model.Name, MaxNameLength)
            ?? TooLong("Der Arbeitgeber", model.Employer, MaxEmployerLength);

    private static string? TooLong(string field, string? value, int max)
        => value?.Trim().Length > max ? $"{field} darf höchstens {max} Zeichen haben." : null;
}
