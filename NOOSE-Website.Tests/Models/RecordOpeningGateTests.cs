using NOOSE_Website.Components.Common.Shared;

namespace NOOSE_Website.Tests.Models;

/// <summary>The state that keeps a running first open (and its log row) from being cancelled, and content from showing without a row.</summary>
public sealed class RecordOpeningGateTests
{
    [Fact]
    public void Version_change_during_open_defers_to_the_open()
    {
        var gate = new RecordOpeningGate();
        gate.StartOpen();

        Assert.False(gate.NeedsOpen(idChanged: false));
        Assert.False(gate.ShouldLoad());
    }

    [Fact]
    public void Opened_id_loads_instead_of_opening_again()
    {
        var gate = new RecordOpeningGate();
        gate.StartOpen();
        gate.Finished(CancellationToken.None);
        gate.MarkOpened();

        Assert.False(gate.NeedsOpen(idChanged: false));
        Assert.True(gate.ShouldLoad());
    }

    [Fact]
    public void Id_that_was_never_opened_needs_an_open_even_for_a_version_change()
    {
        // an unknown ?fassung= writes no row: showing content later would go without one
        var gate = new RecordOpeningGate();
        gate.StartOpen();
        gate.Finished(CancellationToken.None);

        Assert.True(gate.NeedsOpen(idChanged: false));
    }

    [Fact]
    public void New_id_needs_an_open_and_forgets_the_old_row()
    {
        var gate = new RecordOpeningGate();
        gate.StartOpen();
        gate.Finished(CancellationToken.None);
        gate.MarkOpened();

        Assert.True(gate.NeedsOpen(idChanged: true));
        gate.StartOpen();
        gate.Finished(CancellationToken.None);

        Assert.True(gate.NeedsOpen(idChanged: false));
    }

    [Fact]
    public void Foreign_load_clears_the_running_flag()
    {
        var gate = new RecordOpeningGate();
        gate.StartOpen();

        gate.Supersede();

        Assert.True(gate.ShouldLoad());
    }

    [Fact]
    public void Finished_open_clears_the_gate_and_reports_it_current()
    {
        var gate = new RecordOpeningGate();
        gate.StartOpen();

        Assert.True(gate.Finished(CancellationToken.None));
        Assert.True(gate.ShouldLoad());
    }

    [Fact]
    public void Superseded_open_does_not_clear_the_newer_open()
    {
        var gate = new RecordOpeningGate();
        gate.StartOpen();
        using var stale = new CancellationTokenSource();
        stale.Cancel();
        // a newer open started meanwhile
        gate.StartOpen();

        Assert.False(gate.Finished(stale.Token));
        Assert.False(gate.ShouldLoad());
    }

    [Fact]
    public void Reload_started_under_an_older_open_is_stale()
    {
        var gate = new RecordOpeningGate();
        gate.StartOpen();
        gate.Finished(CancellationToken.None);
        gate.MarkOpened();
        var started = gate.Generation;

        Assert.True(gate.IsCurrent(started));
        // X -> Y -> X while a write was pending: two opens later the reload must not run
        gate.StartOpen();
        gate.Finished(CancellationToken.None);
        gate.StartOpen();

        Assert.False(gate.IsCurrent(started));
    }
}
