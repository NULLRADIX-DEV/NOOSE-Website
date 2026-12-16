namespace NOOSE_Website.Services;

/// <summary>Process-wide counter that retires every cached partner release set when one of its inputs changes.</summary>
/// <remarks>Bump after the write is committed, never before: a read in between would cache the old state under the new value.</remarks>
public sealed class PartnerReleaseGeneration
{
    private long _value;

    public long Value => Interlocked.Read(ref _value);

    public void Bump() => Interlocked.Increment(ref _value);
}
