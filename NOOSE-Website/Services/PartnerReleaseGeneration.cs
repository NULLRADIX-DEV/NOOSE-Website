namespace NOOSE_Website.Services;

/// <summary>Process-wide counter that retires every cached partner release set when one of its inputs changes.</summary>
public sealed class PartnerReleaseGeneration
{
    private long _value;

    public long Value => Interlocked.Read(ref _value);

    public void Bump() => Interlocked.Increment(ref _value);
}
