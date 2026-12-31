namespace NOOSE_Website.Components.Setup.Nr;

/// <summary>Where one kind of message goes in Discord.</summary>
/// <param name="Role">Role that is pinged, for the kinds that ping one.</param>
/// <param name="Threshold">Only for the threat board.</param>
public sealed record DiscordChannelInput(string? Webhook, string? Role, int Threshold);
