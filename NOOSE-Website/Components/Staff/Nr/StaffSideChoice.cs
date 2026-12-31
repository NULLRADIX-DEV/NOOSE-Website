using Microsoft.AspNetCore.Components;

namespace NOOSE_Website.Components.Staff.Nr;

/// <summary>One choice in the side list of a personnel page.</summary>
/// <param name="Choice">Key of the chosen option.</param>
/// <param name="Pick">Receives the key of the option clicked.</param>
public sealed record StaffSideChoice(string Title, IReadOnlyList<(string Key, string Label)> Options, string? Choice, EventCallback<string> Pick);
