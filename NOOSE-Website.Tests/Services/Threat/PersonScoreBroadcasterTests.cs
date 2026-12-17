using NOOSE_Website.Infrastructure.Threat;

namespace NOOSE_Website.Tests.Services.Threat;

/// <summary>A failing subscriber neither stops the report nor the other subscribers.</summary>
public sealed class PersonScoreBroadcasterTests
{
    [Fact]
    public void Report_reaches_every_subscriber_when_one_throws()
    {
        var broadcaster = new PersonScoreBroadcaster();
        var heard = new List<string>();
        broadcaster.Changed += id => heard.Add("first " + id);
        broadcaster.Changed += _ => throw new InvalidOperationException("closed circuit");
        broadcaster.Changed += id => heard.Add("third " + id);

        broadcaster.Report("p1");

        Assert.Equal(["first p1", "third p1"], heard);
    }
}
