namespace NOOSE_Website.Services;

/// <summary>The latest evaluation blocks a promotion; Board and admins may repeat it with a reason.</summary>
public sealed class EvaluationBlockException(string reason) : InvalidOperationException($"Beförderung gesperrt: {reason}")
{
    /// <summary>Why it is blocked, a full sentence.</summary>
    public string Reason { get; } = reason;
}
