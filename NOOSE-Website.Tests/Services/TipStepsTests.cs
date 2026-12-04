using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Public;

namespace NOOSE_Website.Tests.Services;

public class TipStepsTests
{
    private static ProcedureStepState[] States(TipStatus status, bool hasHandler)
        => TipSteps.For(status, hasHandler).Select(s => s.State).ToArray();

    [Fact]
    public void A_new_tip_without_handler_waits_for_takeover()
        => Assert.Equal(
            [ProcedureStepState.Done, ProcedureStepState.Current, ProcedureStepState.Open, ProcedureStepState.Open],
            States(TipStatus.Neu, hasHandler: false));

    [Theory]
    [InlineData(TipStatus.Neu)]
    [InlineData(TipStatus.InPruefung)]
    [InlineData(TipStatus.Rueckfrage)]
    public void A_taken_over_open_tip_is_in_the_check(TipStatus status)
        => Assert.Equal(
            [ProcedureStepState.Done, ProcedureStepState.Done, ProcedureStepState.Current, ProcedureStepState.Open],
            States(status, hasHandler: true));

    [Fact]
    public void A_query_names_the_check_step()
        => Assert.Equal("Rückfrage", TipSteps.For(TipStatus.Rueckfrage, true)[2].Label);

    [Theory]
    [InlineData(TipStatus.Bestaetigt, ProcedureStepState.Done)]
    [InlineData(TipStatus.FuehrteZurErgreifung, ProcedureStepState.Done)]
    [InlineData(TipStatus.Verworfen, ProcedureStepState.Stopped)]
    public void A_decided_tip_ends_with_its_status(TipStatus status, ProcedureStepState last)
    {
        var steps = TipSteps.For(status, hasHandler: false);
        Assert.All(steps.SkipLast(1), s => Assert.Equal(ProcedureStepState.Done, s.State));
        Assert.Equal(last, steps[^1].State);
        Assert.Equal(TipStatusDisplay.Name(status), steps[^1].Label);
    }

    [Fact]
    public void At_most_one_step_is_current()
    {
        foreach (var status in Enum.GetValues<TipStatus>())
        {
            foreach (var handler in new[] { true, false })
            {
                Assert.True(TipSteps.For(status, handler).Count(s => s.State == ProcedureStepState.Current) <= 1);
            }
        }
    }

    [Fact]
    public void Next_step_asks_for_takeover_first_and_ends_with_the_decision()
    {
        Assert.Contains("übernehmen", TipSteps.NextStep(TipStatus.InPruefung, hasHandler: false));
        Assert.Contains("warten", TipSteps.NextStep(TipStatus.Rueckfrage, hasHandler: true));
        Assert.Null(TipSteps.NextStep(TipStatus.Verworfen, hasHandler: true));
        Assert.Null(TipSteps.NextStep(TipStatus.Bestaetigt, hasHandler: false));
    }
}
