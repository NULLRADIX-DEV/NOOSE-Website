using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Personnel;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Services;

/// <summary>The end of a single grant as entered: nothing runs forever by accident.</summary>
public sealed class ClearanceEndInputTests
{
    private static readonly DateTime Now = new(2026, 12, 22, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Day = new(2026, 12, 24);
    private static readonly TimeSpan Evening = new(20, 0, 0);

    private static ClearanceHoldingView Running(DateTime? until) => new("RAP", "Einzelvergabe", until, "g1");

    [Fact]
    public void Without_an_end_only_when_chosen()
    {
        var unlimited = new ClearanceEndInput(true, null, null);
        Assert.Null(unlimited.Problem(Now));
        Assert.Null(unlimited.EndUtc);
        // leftover date ignored
        Assert.Null(new ClearanceEndInput(true, Day, Evening).EndUtc);

        Assert.NotNull(new ClearanceEndInput(false, null, Evening).Problem(Now));
    }

    [Fact]
    public void A_missing_or_unreadable_part_is_refused()
    {
        Assert.NotNull(new ClearanceEndInput(false, Day, null).Problem(Now));
        Assert.NotNull(new ClearanceEndInput(false, null, Evening, Unreadable: true).Problem(Now));
        Assert.NotNull(new ClearanceEndInput(false, Day, Evening, Unreadable: true).Problem(Now));
        Assert.Null(new ClearanceEndInput(false, Day, Evening, Unreadable: true).EndUtc);
    }

    [Fact]
    public void A_date_with_a_time_is_read_in_berlin()
    {
        var input = new ClearanceEndInput(false, Day, Evening);

        Assert.Null(input.Problem(Now));
        Assert.Equal(new DateTime(2026, 12, 24, 19, 0, 0, DateTimeKind.Utc), input.EndUtc);
    }

    [Fact]
    public void An_end_that_has_passed_is_refused()
    {
        Assert.Equal(ClearanceGrantRules.PastEnd, new ClearanceEndInput(false, Now.Date, new TimeSpan(13, 0, 0)).Problem(Now));
        Assert.Null(new ClearanceEndInput(false, Now.Date, new TimeSpan(13, 1, 0)).Problem(Now));
    }

    [Fact]
    public void The_dialog_starts_from_the_running_grant()
    {
        // date still open
        Assert.Equal(new ClearanceEndInput(false, null, ClearanceEndInput.DefaultTime), ClearanceEndInput.From(null));
        Assert.True(ClearanceEndInput.From(Running(null)).Unlimited);
        Assert.Equal(new ClearanceEndInput(false, Day, Evening),
            ClearanceEndInput.From(Running(new DateTime(2026, 12, 24, 19, 0, 0, DateTimeKind.Utc))));
    }

    [Fact]
    public void The_confirmation_names_the_end()
    {
        Assert.Equal("RAP vergeben bis 24.12.2026 20:00.", new ClearanceEndInput(false, Day, Evening).Saved(ClearanceProgram.Rap));
        Assert.Equal("AAP unbefristet vergeben.", new ClearanceEndInput(true, null, null).Saved(ClearanceProgram.Aap));
    }
}
