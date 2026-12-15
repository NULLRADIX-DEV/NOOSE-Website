namespace NOOSE_Website.Components.Common.Shared;

/// <summary>Input kind of an in-place field.</summary>
public enum InlineFieldKind
{
    Text,
    Multiline,
    Select,
    DateTime,
}

/// <summary>Result of one in-place save; <see cref="Current"/> is the other agent's value on a conflict.</summary>
public sealed record InlineSaveOutcome(bool Saved, string? Current = null)
{
    public static InlineSaveOutcome Ok { get; } = new(true);
}
