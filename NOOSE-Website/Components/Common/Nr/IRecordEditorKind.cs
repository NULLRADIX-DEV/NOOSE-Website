using System.Security.Claims;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Organisations;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Services;

namespace NOOSE_Website.Components.Common.Nr;

/// <summary>What the fields of one record editor get from the frame.</summary>
public sealed record RecordEditorState<TInput>(TInput Input, string DraftScope, Scene Scene, bool IsEdit, ClearanceDraft Clearance);

/// <summary>What the editor frame asks the editor of a record type.</summary>
public interface IRecordEditorKind<TInput, TField> where TInput : class, IClearanceInput where TField : struct, Enum
{
    string EntityType { get; }

    /// <summary>"Fraktion" and the like.</summary>
    string Noun { get; }

    /// <summary>"Neue Fraktion" and the like.</summary>
    string NewTitle => $"Neue {Noun}";

    /// <summary>The question of the empty form.</summary>
    string NewQuestion => $"Wie heißt die {Noun}?";

    string ListAddress { get; }

    /// <summary>First part of the draft keys of the long texts.</summary>
    string DraftPrefix { get; }

    IReadOnlyList<SectionDefinition<OrgSectionContext>> Sections { get; }

    string NameLabel => "Name";

    /// <summary>False for a record whose secrecy is a field of its own.</summary>
    bool HasClearance => true;

    /// <summary>What the stage draws beside the form.</summary>
    Scene Picture => Scenes.Figure("gruppe");

    string NameOf(TInput input);

    void SetName(TInput input, string value);

    /// <summary>What is wrong with the name; null when it may be saved.</summary>
    string? NameProblem(TInput input);

    /// <summary>What is wrong with a list; null when it may be saved.</summary>
    string? ListProblem(TInput input, TInput loaded) => null;

    TInput New();

    /// <summary>Fills a new form from the address; runs for the state at load too.</summary>
    Task PrepareAsync(TInput input, ViewerScope scope) => Task.CompletedTask;

    /// <summary>Another value starts the empty form over.</summary>
    string NewKey => string.Empty;

    /// <summary>Where "Abbrechen" of the empty form leads; null for the list.</summary>
    string? NewCancelAddress => null;

    /// <summary>The stored record as the form and as its state at load; null when the viewer may not open it.</summary>
    Task<(TInput Input, TInput Loaded)?> LoadAsync(string id, ViewerScope scope);

    /// <summary>The form is about to show these values.</summary>
    void Opened(TInput input);

    bool IsDirty(TInput input, TInput loaded);

    /// <summary>A last question before a change is saved; false stops it.</summary>
    Task<bool> ConfirmSaveAsync(TInput input, TInput loaded) => Task.FromResult(true);

    Task<FieldPatchResult<TField>> SaveAsync(string id, TInput input, TInput loaded, ClaimsPrincipal actor);

    /// <summary>Creates the record; its id and file number.</summary>
    Task<(string Id, string CaseNumber)> CreateAsync(TInput input, ClaimsPrincipal actor);

    /// <summary>The record a refused save points at.</summary>
    string? AddressOf(Exception problem) => null;

    string FieldLabel(TField field);

    /// <summary>Untouched fields take the fresh value, own edits stay.</summary>
    void Rebase(TInput input, TInput loaded, TInput fresh);
}
