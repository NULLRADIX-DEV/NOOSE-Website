using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Models.Errors;

/// <summary>What the error list is narrowed to; held by the settings page.</summary>
public sealed class ErrorFilter
{
    public string? Search { get; set; }

    public ErrorStatus Status { get; set; } = ErrorStatus.Open;

    /// <summary>Whether the address was already taken over.</summary>
    public bool ReadFromUrl { get; set; }
}
