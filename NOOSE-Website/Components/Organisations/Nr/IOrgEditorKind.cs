using System.Security.Claims;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Organisations;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Services;

namespace NOOSE_Website.Components.Organisations.Nr;

/// <summary>What the fields of one organisation editor get from the frame.</summary>
public sealed record OrgEditorState<TInput>(TInput Input, string DraftScope, Scene Scene, bool IsEdit, ClearanceDraft Clearance);

/// <summary>What the editor frame asks a faction, person group or party editor.</summary>
public interface IOrgEditorKind<TInput, TField>
    where TInput : class, IOrgInput
    where TField : struct, Enum
{
    string EntityType { get; }

    /// <summary>"Fraktion" and the like.</summary>
    string Noun { get; }

    string ListAddress { get; }

    /// <summary>First part of the draft keys of the long texts.</summary>
    string DraftPrefix { get; }

    IReadOnlyList<SectionDefinition<OrgSectionContext>> Sections { get; }

    TInput New();

    /// <summary>The stored record as the form and as its state at load; null when the viewer may not open it.</summary>
    Task<(TInput Input, TInput Loaded)?> LoadAsync(string id, ViewerScope scope);

    /// <summary>The form is about to show these values.</summary>
    void Opened(TInput input);

    bool IsDirty(TInput input, TInput loaded);

    Task<FieldPatchResult<TField>> SaveAsync(string id, TInput input, TInput loaded, ClaimsPrincipal actor);

    /// <summary>Creates the record; its id and file number.</summary>
    Task<(string Id, string CaseNumber)> CreateAsync(TInput input, ClaimsPrincipal actor);

    string FieldLabel(TField field);

    /// <summary>Untouched fields take the fresh value, own edits stay.</summary>
    void Rebase(TInput input, TInput loaded, TInput fresh);
}
