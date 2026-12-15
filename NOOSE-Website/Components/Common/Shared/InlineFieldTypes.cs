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
public sealed record InlineSaveOutcome(bool Saved, string? Current = null, bool Cancelled = false)
{
    public static InlineSaveOutcome Ok { get; } = new(true);

    /// <summary>The agent backed out, e.g. of a reason dialog.</summary>
    public static InlineSaveOutcome Aborted { get; } = new(false, Cancelled: true);
}
