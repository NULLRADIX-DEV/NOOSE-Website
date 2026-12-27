using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Models.Operations;

/// <summary>Checks of the operation editor, without any rights of its own.</summary>
public static class OperationEditorRules
{
    public const string TitleMissing = "Ohne Titel geht es nicht.";

    /// <summary>What keeps the form from being saved; null when nothing does.</summary>
    public static string? TitleProblem(OperationInput input)
        => string.IsNullOrWhiteSpace(input.Title) ? TitleMissing : null;

    /// <summary>True while leaving would lose something typed.</summary>
    public static bool IsDirty(OperationInput input, OperationInput start)
        => input.Classification != start.Classification
            || OperationFieldFormat.All
                // the level is only a change once it was chosen
                .Where(f => f != OperationField.SecrecyLevel || start.SecrecyLevel is not null)
                .Any(f => OperationFieldFormat.Of(f, input) != OperationFieldFormat.Of(f, start));
}
