using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Services;

/// <summary>The procedure bar on the application page.</summary>
public class BewerbungStepsTests
{
    [Fact]
    public void Written_order_runs_check_test_interview()
    {
        Assert.Equal(
            [BewerbungStatus.Eingereicht, BewerbungStatus.InSicherheitspruefung, BewerbungStatus.ImTest,
             BewerbungStatus.ImVorstellungsgespraech, BewerbungStatus.Angenommen],
            BewerbungSteps.Order(BewerbungKind.Schriftlich));
    }

    [Fact]
    public void Oral_order_has_the_check_before_the_interview()
    {
        Assert.Equal(
            [BewerbungStatus.Eingereicht, BewerbungStatus.InSicherheitspruefung, BewerbungStatus.ImVorstellungsgespraech,
             BewerbungStatus.Angenommen],
            BewerbungSteps.Order(BewerbungKind.Muendlich));
    }

    [Fact]
    public void Every_open_stage_of_both_kinds_is_on_the_bar()
    {
        foreach (var kind in Enum.GetValues<BewerbungKind>())
        {
            foreach (var status in BewerbungFlow.ReopenTargets(kind))
            {
                Assert.Contains(status, BewerbungSteps.Order(kind));
            }
        }
    }

    [Fact]
    public void Earlier_stages_are_done_and_later_ones_open()
    {
        var steps = BewerbungSteps.For(BewerbungKind.Schriftlich, BewerbungStatus.ImTest);

        Assert.Equal(
            [ProcedureStepState.Done, ProcedureStepState.Done, ProcedureStepState.Current, ProcedureStepState.Open,
             ProcedureStepState.Open],
            steps.Select(s => s.State));
    }

    [Fact]
    public void Accepted_marks_every_step_done_and_names_the_result()
    {
        var steps = BewerbungSteps.For(BewerbungKind.Muendlich, BewerbungStatus.Angenommen);

        Assert.All(steps, s => Assert.Equal(ProcedureStepState.Done, s.State));
        Assert.Equal("Angenommen", steps[^1].Label);
    }

    [Theory]
    [InlineData(BewerbungStatus.Abgelehnt, "Abgelehnt")]
    [InlineData(BewerbungStatus.Geschlossen, "Geschlossen")]
    public void A_stopped_application_ends_in_its_result(BewerbungStatus status, string label)
    {
        var steps = BewerbungSteps.For(BewerbungKind.Schriftlich, status);

        Assert.Equal(ProcedureStepState.Stopped, steps[^1].State);
        Assert.Equal(label, steps[^1].Label);
        Assert.All(steps.SkipLast(1), s => Assert.Equal(ProcedureStepState.Open, s.State));
    }

    [Fact]
    public void Exactly_one_step_is_current_while_open()
    {
        foreach (var kind in Enum.GetValues<BewerbungKind>())
        {
            foreach (var status in BewerbungFlow.ReopenTargets(kind))
            {
                Assert.Single(BewerbungSteps.For(kind, status), s => s.State == ProcedureStepState.Current);
            }
        }
    }

    [Fact]
    public void Next_step_follows_the_kind_and_ends_with_the_decision()
    {
        Assert.Contains("Sicherheitsüberprüfung", BewerbungSteps.NextStep(BewerbungKind.Muendlich, BewerbungStatus.Eingereicht, null));
        Assert.Contains("Sicherheitsüberprüfung", BewerbungSteps.NextStep(BewerbungKind.Schriftlich, BewerbungStatus.Eingereicht, null));
        Assert.Contains("Vorstellungsgespräch", BewerbungSteps.NextStep(BewerbungKind.Muendlich, BewerbungStatus.InSicherheitspruefung, true));
        Assert.Contains("Sicherheitsüberprüfung", BewerbungSteps.NextStep(BewerbungKind.Muendlich, BewerbungStatus.ImVorstellungsgespraech, null));
        Assert.Contains("annehmen", BewerbungSteps.NextStep(BewerbungKind.Muendlich, BewerbungStatus.ImVorstellungsgespraech, true));
        Assert.Null(BewerbungSteps.NextStep(BewerbungKind.Schriftlich, BewerbungStatus.Angenommen, true));
        Assert.Null(BewerbungSteps.NextStep(BewerbungKind.Schriftlich, BewerbungStatus.Abgelehnt, null));
    }
}
