using NOOSE_Website.Components.Common.Shared;

namespace NOOSE_Website.Tests.Models;

/// <summary>The flag that keeps a running first open (and its log row) from being cancelled by a later load.</summary>
public sealed class RecordOpeningGateTests
{
    [Fact]
    public void Version_change_during_open_defers_to_the_open()
    {
        var gate = new RecordOpeningGate();
        gate.StartOpen();

        Assert.False(gate.ShouldLoad(versionChanged: true));
    }

    [Fact]
    public void Version_change_without_open_loads()
    {
        var gate = new RecordOpeningGate();

        Assert.True(gate.ShouldLoad(versionChanged: true));
        Assert.False(gate.ShouldLoad(versionChanged: false));
    }

    [Fact]
    public void Foreign_load_clears_the_gate()
    {
        var gate = new RecordOpeningGate();
        gate.StartOpen();

        gate.Supersede();

        Assert.True(gate.ShouldLoad(versionChanged: true));
    }

    [Fact]
    public void Finished_open_clears_the_gate_and_reports_it_current()
    {
        var gate = new RecordOpeningGate();
        gate.StartOpen();

        Assert.True(gate.Finished(CancellationToken.None));
        Assert.True(gate.ShouldLoad(versionChanged: true));
    }

    [Fact]
    public void Stale_failure_keeps_newer_gate()
    {
        var gate = new RecordOpeningGate();
        gate.StartOpen();
        using var stale = new CancellationTokenSource();
        stale.Cancel();
        // a newer open started meanwhile
        gate.StartOpen();

        Assert.False(gate.Finished(stale.Token));
        Assert.False(gate.ShouldLoad(versionChanged: true));
    }
}
