namespace NOOSE_Website.Models.Abstractions;

/// <summary>A stored photo that carries marks beside its untouched file.</summary>
public interface IMarkedPhoto
{
    string Id { get; }

    /// <summary>Marks as JSON; read through PhotoMarkSet.Parse.</summary>
    string? PhotoMarks { get; set; }
}
