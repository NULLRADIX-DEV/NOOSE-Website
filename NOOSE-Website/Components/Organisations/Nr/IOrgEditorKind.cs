using NOOSE_Website.Components.Common.Nr;
using NOOSE_Website.Models.Organisations;

namespace NOOSE_Website.Components.Organisations.Nr;

/// <summary>What the editor frame asks a faction, person group or party editor.</summary>
public interface IOrgEditorKind<TInput, TField> : IRecordEditorKind<TInput, TField>
    where TInput : class, IOrgInput where TField : struct, Enum
{
    string IRecordEditorKind<TInput, TField>.NameOf(TInput input) => input.Name;

    void IRecordEditorKind<TInput, TField>.SetName(TInput input, string value) => input.Name = value;

    string? IRecordEditorKind<TInput, TField>.NameProblem(TInput input) => OrgEditorRules.NameProblem(input);
}
