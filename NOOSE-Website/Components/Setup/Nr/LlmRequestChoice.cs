using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Components.Setup.Nr;

/// <summary>What the list of requests is narrowed to; null means every one.</summary>
public sealed record LlmRequestChoice(string? AgentId = null, LlmFeature? Feature = null, bool? Success = null, bool AnomalousOnly = false, DateTime? From = null, DateTime? To = null);
