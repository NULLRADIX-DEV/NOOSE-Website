using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;
using S = NOOSE_Website.Models.Enums.BewerbungStatus;

namespace NOOSE_Website.Tests.Services;

/// <summary>Status transitions, reopen targets and applicant steps per application kind.</summary>
public class BewerbungFlowTests
{
    private static readonly S[] All = Enum.GetValues<S>();

    // pre-oral table
    private static readonly HashSet<(S, S)> Written =
    [
        (S.Eingereicht, S.InSicherheitspruefung),
        (S.InSicherheitspruefung, S.ImTest),
        (S.InSicherheitspruefung, S.ImVorstellungsgespraech),
        (S.ImTest, S.ImVorstellungsgespraech),
        (S.ImVorstellungsgespraech, S.Angenommen),
    ];

    private static readonly HashSet<(S, S)> Oral =
    [
        (S.Eingereicht, S.ImVorstellungsgespraech),
        (S.ImVorstellungsgespraech, S.InSicherheitspruefung),
        (S.InSicherheitspruefung, S.Angenommen),
    ];

    private static bool Expected(HashSet<(S, S)> forward, S current, S target)
    {
        if ((current, target) is (S.Angenommen, S.Abgelehnt) or (S.Abgelehnt, S.Angenommen))
        {
            return true;
        }
        if (BewerbungStatusDisplay.IsTerminal(current))
        {
            return false;
        }
        return target is S.Abgelehnt or S.Geschlossen || forward.Contains((current, target));
    }

    [Fact]
    public void Written_transitions_are_unchanged()
    {
        foreach (var current in All)
        {
            foreach (var target in All)
            {
                Assert.True(Expected(Written, current, target) == BewerbungFlow.IsTransitionAllowed(BewerbungKind.Schriftlich, current, target, null),
                    $"{current} -> {target}");
            }
        }
    }

    [Fact]
    public void Oral_transitions_skip_the_test_and_put_the_interview_first()
    {
        foreach (var current in All)
        {
            foreach (var target in All)
            {
                Assert.True(Expected(Oral, current, target) == BewerbungFlow.IsTransitionAllowed(BewerbungKind.Muendlich, current, target, true),
                    $"{current} -> {target}");
            }
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData(false)]
    public void Oral_accept_needs_passed_security(bool? passed)
    {
        Assert.False(BewerbungFlow.IsTransitionAllowed(BewerbungKind.Muendlich, S.InSicherheitspruefung, S.Angenommen, passed));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(false)]
    public void Oral_reconsidering_a_rejection_needs_passed_security(bool? passed)
    {
        Assert.False(BewerbungFlow.IsTransitionAllowed(BewerbungKind.Muendlich, S.Abgelehnt, S.Angenommen, passed));
        Assert.True(BewerbungFlow.IsTransitionAllowed(BewerbungKind.Schriftlich, S.Abgelehnt, S.Angenommen, passed));
    }

    [Fact]
    public void Reopen_targets_per_kind()
    {
        Assert.Equal([S.Eingereicht, S.InSicherheitspruefung, S.ImTest, S.ImVorstellungsgespraech],
            BewerbungFlow.ReopenTargets(BewerbungKind.Schriftlich));
        Assert.Equal([S.Eingereicht, S.ImVorstellungsgespraech, S.InSicherheitspruefung],
            BewerbungFlow.ReopenTargets(BewerbungKind.Muendlich));
    }

    [Fact]
    public void Security_resets_when_reopening_before_the_check()
    {
        Assert.True(BewerbungFlow.ResetsSecurity(BewerbungKind.Schriftlich, S.InSicherheitspruefung));
        Assert.False(BewerbungFlow.ResetsSecurity(BewerbungKind.Schriftlich, S.ImVorstellungsgespraech));
        Assert.True(BewerbungFlow.ResetsSecurity(BewerbungKind.Muendlich, S.ImVorstellungsgespraech));
    }

    [Fact]
    public void Only_written_creates_the_check_on_assign()
    {
        Assert.True(BewerbungFlow.CreatesCheckOnAssign(BewerbungKind.Schriftlich));
        Assert.False(BewerbungFlow.CreatesCheckOnAssign(BewerbungKind.Muendlich));
    }

    [Fact]
    public void Applicant_steps_order_per_kind()
    {
        Assert.Equal([S.Eingereicht, S.InSicherheitspruefung, S.ImTest, S.Angenommen],
            BewerbungStatusDisplay.ApplicantSteps(BewerbungKind.Schriftlich));
        Assert.Equal([S.Eingereicht, S.ImTest, S.InSicherheitspruefung, S.Angenommen],
            BewerbungStatusDisplay.ApplicantSteps(BewerbungKind.Muendlich));
    }

    [Fact]
    public void Oral_template_wins_when_set()
    {
        var config = new RecruitingAutomationConfig(true, "written", true, "oral");

        Assert.Equal("oral", config.TemplateFor(BewerbungKind.Muendlich));
        Assert.Equal("written", config.TemplateFor(BewerbungKind.Schriftlich));
        Assert.Equal("written", (config with { OralTemplateId = null }).TemplateFor(BewerbungKind.Muendlich));
    }
}
