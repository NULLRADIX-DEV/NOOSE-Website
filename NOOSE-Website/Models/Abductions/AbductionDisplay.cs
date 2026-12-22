using NOOSE_Website.Data.Entities.Abductions;

namespace NOOSE_Website.Models.Abductions;

/// <summary>An abduction with resolved names; a hidden perpetrator has a label but no route.</summary>
public record AbductionDisplay(
    AgentAbduction Abduction,
    string VictimCodename,
    string? PerpetratorName,
    string? PerpetratorRoute,
    int CompromisedActiveCount,
    bool PerpetratorHidden = false);
