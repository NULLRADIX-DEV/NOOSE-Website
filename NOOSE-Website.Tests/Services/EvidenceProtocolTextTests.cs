using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Evidence;
using NOOSE_Website.Models.Operations;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Services;

/// <summary>Wording of a protocol and who is offered the deposit.</summary>
public sealed class EvidenceProtocolTextTests
{
    private static List<ScannedItem> Items(int count)
        => Enumerable.Range(1, count).Select(i => new ScannedItem($"Item {i}", null, 1000)).ToList();

    private static EvidenceProtocolView View(int items = 1, bool personHidden = false, string? entryId = null, bool mayEdit = true)
        => new("p1", 1, EvidenceOrigin.Vehicle, "LSV 4711", null, null, null, null, personHidden, DateTime.UtcNow, null, null, 0, 0,
            Items(items), [], entryId, entryId is null ? null : "FIB-ASS-2026-0042", mayEdit, mayEdit);

    [Theory]
    [InlineData("LSV 4711", "Vapid Dominator", "LSV 4711, Vapid Dominator")]
    [InlineData("LSV 4711", " ", "LSV 4711")]
    [InlineData(null, "Vapid Dominator", "Vapid Dominator")]
    [InlineData(null, null, "—")]
    public void Vehicle_NamesWhatIsThere(string? plate, string? name, string expected)
        => Assert.Equal(expected, EvidenceProtocolText.Vehicle(plate, name));

    [Theory]
    [InlineData(0, null)]
    [InlineData(8, null)]
    [InlineData(9, "und 1 weitere")]
    [InlineData(20, "und 12 weitere")]
    public void TheFold_StartsAfterEight(int count, string? more)
        => Assert.Equal(more, EvidenceProtocolText.More(Items(count)));

    [Fact]
    public void Items_AreCountedAndListed()
    {
        var items = Items(3);

        Assert.Equal("3.000 Stück", EvidenceProtocolText.Total(items));
        Assert.Equal("1.000 Item 1, 1.000 Item 2", EvidenceProtocolText.Items(items, 2));
        Assert.EndsWith("1.000 Item 3", EvidenceProtocolText.Items(items), StringComparison.Ordinal);
        Assert.Null(EvidenceProtocolText.Total([]));
    }

    [Theory]
    [InlineData(0, 0, null)]
    [InlineData(1200, 0, "Bargeld 1.200 $")]
    [InlineData(0, 50, "Schwarzgeld 50 $")]
    [InlineData(1200, 50, "Bargeld 1.200 $, Schwarzgeld 50 $")]
    public void Money_IsNamedOnlyAboveZero(long cash, long blackMoney, string? expected)
        => Assert.Equal(expected, EvidenceProtocolText.MoneyLine(cash, blackMoney));

    [Fact]
    public void Secured_NamesTheAgentWhenKnown()
    {
        var at = new DateTime(2026, 1, 10, 18, 5, 0, DateTimeKind.Local).ToUniversalTime();

        Assert.Equal("10.01.2026, 18:05 Uhr von Wolf", EvidenceProtocolText.Secured(at, "Wolf"));
        Assert.Equal("10.01.2026, 18:05 Uhr", EvidenceProtocolText.Secured(at, null));
    }

    [Fact]
    public void Deposit_IsOfferedOnlyWhenItWouldWork()
    {
        Assert.True(EvidenceProtocolText.MayDeposit(View()));
        Assert.False(EvidenceProtocolText.NeedsAccessToDeposit(View()));

        Assert.False(EvidenceProtocolText.MayDeposit(View(personHidden: true)));
        Assert.True(EvidenceProtocolText.NeedsAccessToDeposit(View(personHidden: true)));

        // no reader hint
        foreach (var closed in new[] { View(items: 0), View(entryId: "e1"), View(mayEdit: false), View(personHidden: true, mayEdit: false) })
        {
            Assert.False(EvidenceProtocolText.MayDeposit(closed));
            Assert.False(EvidenceProtocolText.NeedsAccessToDeposit(closed));
        }
    }
}
