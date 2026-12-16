using NOOSE_Website.Infrastructure.Threat;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>Test queue that calculates in <c>Enqueue</c>, blocking the caller on purpose.</summary>
public sealed class InlineThreatScoreQueue(IThreatScoreService threat) : IThreatScoreQueue
{
    public void Enqueue(string personId) => threat.NewCalculatePersonScoreAsync(personId).GetAwaiter().GetResult();
}
