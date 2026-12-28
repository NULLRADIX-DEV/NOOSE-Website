using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Models.Taskforces;

/// <summary>The fields an editor of a taskforce may collide on.</summary>
public enum TaskforceField
{
    Name,
    Scope,
    Agencies,
    Secrecy,
    Purpose,
    Remarks,
}

/// <summary>The taskforce form as the shared editor frame takes it; the level is the secrecy switch.</summary>
public sealed class TaskforceEditorInput : TaskforceInput, IClearanceInput
{
    public DocumentClassification? SecrecyLevel { get; set; }

    public IReadOnlyList<string>? SapAgentIds { get; set; }
}

/// <summary>Compares the form with its state at load and with what is stored now.</summary>
public static class TaskforceEditRules
{
    public static IReadOnlyList<TaskforceField> All { get; } = Enum.GetValues<TaskforceField>();

    public static string Label(TaskforceField field) => field switch
    {
        TaskforceField.Name => "Name",
        TaskforceField.Scope => "Geltungsbereich",
        TaskforceField.Agencies => "Partnerbehörden",
        TaskforceField.Secrecy => "Verschlusssache",
        TaskforceField.Purpose => "Sinn / Zweck",
        _ => "Bemerkungen",
    };

    public static string Of(TaskforceField field, TaskforceInput input) => field switch
    {
        TaskforceField.Name => input.Name.Trim(),
        TaskforceField.Scope => input.Scope.ToString(),
        TaskforceField.Agencies => string.Join(',', input.PartnerAgencies.Distinct().Order()),
        TaskforceField.Secrecy => input.IsClassified ? "ja" : "nein",
        TaskforceField.Purpose => Text(input.Purpose),
        _ => Text(input.Remarks),
    };

    public static bool IsDirty(TaskforceInput input, TaskforceInput loaded) => All.Any(f => Changed(f, input, loaded));

    /// <summary>Fields this form and someone else changed to different values.</summary>
    public static IReadOnlyList<FieldConflict<TaskforceField>> Conflicts(TaskforceInput input, TaskforceInput loaded,
        TaskforceInput stored)
        => All.Where(f => Changed(f, input, loaded) && Changed(f, stored, loaded) && Changed(f, input, stored))
            .Select(f => new FieldConflict<TaskforceField>(f, Of(f, stored)))
            .ToList();

    /// <summary>Untouched fields take the fresh value, own edits stay.</summary>
    public static void Rebase(TaskforceInput input, TaskforceInput loaded, TaskforceInput fresh)
    {
        foreach (var field in All.Where(f => !Changed(f, input, loaded)))
        {
            Take(field, input, fresh);
        }
    }

    /// <summary>A copy of the form.</summary>
    public static TaskforceEditorInput Copy(TaskforceInput source)
    {
        var copy = new TaskforceEditorInput { SecrecyReason = source.SecrecyReason };
        foreach (var field in All)
        {
            Take(field, copy, source);
        }
        return copy;
    }

    private static bool Changed(TaskforceField field, TaskforceInput a, TaskforceInput b)
        => !string.Equals(Of(field, a), Of(field, b), StringComparison.Ordinal);

    // line endings differ between browser and store
    private static string Text(string? text) => (text ?? string.Empty).ReplaceLineEndings("\n").Trim();

    private static void Take(TaskforceField field, TaskforceInput target, TaskforceInput source)
    {
        switch (field)
        {
            case TaskforceField.Name:
                target.Name = source.Name;
                break;
            case TaskforceField.Scope:
                target.Scope = source.Scope;
                break;
            case TaskforceField.Agencies:
                target.PartnerAgencies = [.. source.PartnerAgencies];
                break;
            case TaskforceField.Secrecy:
                target.IsClassified = source.IsClassified;
                break;
            case TaskforceField.Purpose:
                target.Purpose = source.Purpose;
                break;
            default:
                target.Remarks = source.Remarks;
                break;
        }
    }
}
