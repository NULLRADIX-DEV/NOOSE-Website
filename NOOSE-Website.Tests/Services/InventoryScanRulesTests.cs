using NOOSE_Website.Models.Evidence;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Services;

/// <summary>Tiles become items in code, and the shown totals decide whether the sum can be trusted.</summary>
public sealed class InventoryScanRulesTests
{
    private const string SampleTiles = """
        { "name": "Ramune", "katalogname": null, "menge": 50, "gewicht_kg": 15 },
        { "name": "Ramune", "katalogname": null, "menge": 50, "gewicht_kg": 15 },
        { "name": "Mizuki Ramen", "katalogname": null, "menge": 35, "gewicht_kg": 14 },
        { "name": "Ramune", "katalogname": null, "menge": 25, "gewicht_kg": 7.5 },
        { "name": "Onigiri", "katalogname": null, "menge": 50, "gewicht_kg": 15 },
        { "name": "Onigiri", "katalogname": null, "menge": 50.0, "gewicht_kg": 15.0 },
        { "name": "Onigiri", "katalogname": null, "menge": 27, "gewicht_kg": 8.1 },
        { "name": "Dango", "katalogname": null, "menge": 17, "gewicht_kg": 5.1 },
        { "name": "Mizuki Ramen", "katalogname": null, "menge": 50, "gewicht_kg": 20 },
        { "name": "Mizuki Ramen", "katalogname": null, "menge": 75, "gewicht_kg": 30 }
        """;

    private static string Tile(string name, string quantity, string catalogName = "null", string weight = "null")
        => $$"""{ "name": "{{name}}", "katalogname": {{catalogName}}, "menge": {{quantity}}, "gewicht_kg": {{weight}} }""";

    private static string Inventory(string tiles, string count = "null", string weight = "null",
        string title = "\"KOFFERRAUM (TRNS PRT)\"", string cash = "0", string blackMoney = "0")
        => $$"""
            { "titel": {{title}}, "gesamtzahl": {{count}}, "gesamtgewicht_kg": {{weight}},
              "bargeld": {{cash}}, "schwarzgeld": {{blackMoney}}, "kacheln": [ {{tiles}} ] }
            """;

    private static string Answer(params string[] inventories)
        => "{ \"inventare\": [ " + string.Join(", ", inventories) + " ] }";

    private static InventoryScanResult Evaluate(string json, int images = 1, params InventoryCatalogItem[] catalog)
        => InventoryScanRules.Evaluate(json, catalog, images);

    private static ScannedInventory Single(string inventory, int images = 1, params InventoryCatalogItem[] catalog)
        => Assert.Single(Evaluate(Answer(inventory), images, catalog).Inventories);

    [Fact]
    public void SampleTrunk_AddsUpAcrossColours()
    {
        var trunk = Single(Inventory(SampleTiles, "429", "144.7"));

        Assert.Equal(
            new ScannedItem[] { new("Mizuki Ramen", null, 160), new("Onigiri", null, 127), new("Ramune", null, 125), new("Dango", null, 17) },
            trunk.Items.ToArray());
        Assert.Equal(429, trunk.Total);
        Assert.Equal(144.7m, trunk.ReadWeight);
        Assert.Equal(429, trunk.ShownCount);
        Assert.Equal(144.7m, trunk.ShownWeight);
        Assert.Equal("KOFFERRAUM (TRNS PRT)", trunk.Title);
        Assert.Equal("TRNS PRT", trunk.LicensePlate);
        Assert.Empty(trunk.Warnings);
        Assert.True(trunk.Verified);
    }

    [Fact]
    public void WrongSum_Warns()
    {
        // misread tile
        var tiles = SampleTiles.Replace("\"menge\": 50.0", "\"menge\": 5");

        var trunk = Single(Inventory(tiles, "429", "144.7"));

        Assert.False(trunk.Verified);
        Assert.Equal("Summe passt nicht: 384 gelesen, 429 angezeigt.", Assert.Single(trunk.Warnings));
    }

    [Fact]
    public void WrongSum_NamesBothNumbersInGermanNotation()
    {
        var trunk = Single(Inventory(Tile("Dango", "1200"), "12500"));

        Assert.Equal("Summe passt nicht: 1.200 gelesen, 12.500 angezeigt.", Assert.Single(trunk.Warnings));
    }

    [Theory]
    [InlineData("10.1", true)]
    [InlineData("9.9", true)]
    [InlineData("10.11", false)]
    [InlineData("1234.5", false)]
    public void ShownWeight_HasToMatchWithinRounding(string shown, bool verified)
    {
        var trunk = Single(Inventory(Tile("Dango", "20", weight: "10"), "20", shown));

        Assert.Equal(verified, trunk.Verified);
        Assert.Equal(verified, trunk.Warnings.Count == 0);
    }

    [Fact]
    public void WrongWeight_NamesBothNumbersInGermanNotation()
    {
        var trunk = Single(Inventory(Tile("Dango", "20", weight: "7.5"), "20", "1234.5"));

        Assert.Equal("Gewicht passt nicht: 7,5 kg gelesen, 1.234,5 kg angezeigt.", Assert.Single(trunk.Warnings));
    }

    [Fact]
    public void ShownWeight_WithoutTileWeights_IsNotCompared()
        => Assert.True(Single(Inventory(Tile("Dango", "20"), "20", "50")).Verified);

    [Fact]
    public void ShownWeight_IsNotCompared_WhenOneTileHasNone()
    {
        var tiles = Tile("Dango", "17", weight: "5.1") + "," + Tile("Ramune", "3");

        var trunk = Single(Inventory(tiles, "20", "50"));

        Assert.Empty(trunk.Warnings);
        Assert.True(trunk.Verified);
    }

    [Fact]
    public void NoShownTotal_IsNotVerified()
    {
        var trunk = Single(Inventory(Tile("Dango", "17")));

        Assert.False(trunk.Verified);
        Assert.Contains("ohne Kontrollsumme", Assert.Single(trunk.Warnings));
    }

    [Fact]
    public void SeveralImages_WithoutTotal_WarnAboutOverlap()
    {
        Assert.Contains(Single(Inventory(Tile("Dango", "17")), images: 2).Warnings, w => w.Contains("doppelt"));
        Assert.DoesNotContain(Single(Inventory(Tile("Dango", "17"), "17"), images: 2).Warnings, w => w.Contains("doppelt"));
    }

    [Fact]
    public void CatalogName_CountsOnlyWhenItExists()
    {
        var tiles = Tile("Ramune Flasche", "5", "\"Ramune\"") + "," + Tile("Dango Spieß", "3", "\"Dango\"");

        var items = Single(Inventory(tiles), 1, new InventoryCatalogItem("r", "Ramune")).Items;

        Assert.Equal(new ScannedItem[] { new("Ramune", "r", 5, "Ramune Flasche"), new("Dango Spieß", null, 3) }, items.ToArray());
    }

    [Fact]
    public void ReadName_WinsOverAWrongCatalogName()
    {
        var trunk = Single(Inventory(Tile("onigiri", "50", "\"Ramune\""), "50"), 1,
            new InventoryCatalogItem("r", "Ramune"), new InventoryCatalogItem("o", "Onigiri"));

        Assert.Equal(new ScannedItem("Onigiri", "o", 50), Assert.Single(trunk.Items));
        Assert.True(trunk.Verified);
    }

    [Fact]
    public void DifferentReadNames_AreKeptOnTheItem()
    {
        var tiles = string.Join(",", Tile("Ramune Flasche", "5", "\"Ramune\""), Tile("Ramune", "1"),
            Tile("ramune flasche", "2", "\"Ramune\""), Tile("Ramune Dose", "3", "\"Ramune\""));

        var trunk = Single(Inventory(tiles, "11"), 1, new InventoryCatalogItem("r", "Ramune"));

        Assert.Equal(new ScannedItem("Ramune", "r", 11, "Ramune Flasche, Ramune Dose"), Assert.Single(trunk.Items));
        Assert.True(trunk.Verified);
    }

    [Fact]
    public void ReadName_FindsTheCatalogEntry_WithoutACatalogName()
    {
        var item = Assert.Single(Single(Inventory(Tile(" RAMUNE ", "5")), 1, new InventoryCatalogItem("r", "Ramune")).Items);

        Assert.Equal(new ScannedItem("Ramune", "r", 5), item);
    }

    [Fact]
    public void CatalogEntriesDifferingInCase_TheExactSpellingWins()
    {
        var tiles = Tile("x", "5", "\"RAMUNE\"") + "," + Tile("Ramune", "3");

        var items = Single(Inventory(tiles), 1,
            new InventoryCatalogItem("small", "Ramune"), new InventoryCatalogItem("big", "RAMUNE")).Items;

        Assert.Equal(new ScannedItem[] { new("RAMUNE", "big", 5, "x"), new("Ramune", "small", 3) }, items.ToArray());
    }

    [Fact]
    public void SameName_IgnoresCaseAndOuterSpaces()
    {
        var item = Assert.Single(Single(Inventory(Tile("ramune ", "5") + "," + Tile("Ramune", "7"))).Items);

        Assert.Equal(new ScannedItem("ramune", null, 12), item);
    }

    [Fact]
    public void EqualQuantities_AreOrderedByName()
    {
        var items = Single(Inventory(Tile("Zange", "5") + "," + Tile("Äpfel", "5") + "," + Tile("Dango", "9"))).Items;

        Assert.Equal(new[] { "Dango", "Äpfel", "Zange" }, items.Select(i => i.Name).ToArray());
    }

    [Fact]
    public void TwoInventories_StaySeparate()
    {
        var result = Evaluate(Answer(
            Inventory(Tile("Dango", "17"), "17"),
            Inventory(Tile("Dango", "3"), "4", title: "\"Inventar\"")));

        Assert.Equal(new[] { 17, 3 }, result.Inventories.Select(i => i.Total).ToArray());
        Assert.Equal(new[] { "TRNS PRT", null }, result.Inventories.Select(i => i.LicensePlate).ToArray());
        Assert.Equal(new[] { true, false }, result.Inventories.Select(i => i.Verified).ToArray());
    }

    [Fact]
    public void SameInventoryTwice_WarnsOnBoth()
    {
        var result = Evaluate(Answer(
            Inventory(Tile("Dango", "17"), "17"),
            Inventory(Tile("Dango", "17"), "17"),
            Inventory(Tile("Dango", "17"), "17", title: "\"Inventar\""),
            Inventory(Tile("Dango", "16"), "16")));

        Assert.Equal(new[] { false, false, true, true }, result.Inventories.Select(i => i.Verified).ToArray());
        Assert.All(result.Inventories.Take(2), i => Assert.Equal(
            "Dieses Inventar kommt doppelt vor, übernimm es nur einmal.", Assert.Single(i.Warnings)));
    }

    [Fact]
    public void ShownCountWithoutTiles_KeepsTheInventory()
    {
        var trunk = Single(Inventory("", "429"));

        Assert.Empty(trunk.Items);
        Assert.Equal("Summe passt nicht: 0 gelesen, 429 angezeigt.", Assert.Single(trunk.Warnings));
        Assert.False(trunk.Verified);
    }

    [Fact]
    public void UnreadableOrOutOfRange_IsReported_NotGuessed()
    {
        var tiles = string.Join(",", Tile("A", "null"), Tile("B", "0"), Tile("C", "1000001"), Tile("Dango", "17"));

        var trunk = Single(Inventory(tiles, "17"));

        Assert.Equal(new ScannedItem("Dango", null, 17), Assert.Single(trunk.Items));
        Assert.Equal(3, trunk.Unreadable);
        Assert.False(trunk.Verified);
        Assert.StartsWith("3 Kacheln", Assert.Single(trunk.Warnings));
    }

    [Theory]
    [InlineData("", "5")]
    [InlineData("Dango", "7.5")]
    [InlineData("Dango", "-3")]
    [InlineData("Dango", "1e400")]
    public void NamelessOrBrokenQuantity_IsUnreadable(string name, string quantity)
    {
        var trunk = Single(Inventory(Tile(name, quantity)));

        Assert.Empty(trunk.Items);
        Assert.Equal(1, trunk.Unreadable);
    }

    [Fact]
    public void LongNames_AreCutToTheColumn()
    {
        var trunk = Single(Inventory(Tile(new string('a', 250), "5"), title: $"\"Auto ({new string('B', 50)})\""));

        Assert.Equal(200, Assert.Single(trunk.Items).Name.Length);
        Assert.Equal(32, trunk.LicensePlate!.Length);
    }

    [Fact]
    public void MoneyAlone_KeepsTheInventory()
    {
        var result = Evaluate(Answer(Inventory("", cash: "12500", blackMoney: "null"), Inventory("")));

        var inventory = Assert.Single(result.Inventories);
        Assert.Equal(12_500, inventory.Cash);
        Assert.Equal(0, inventory.BlackMoney);
        Assert.Empty(inventory.Items);
    }

    [Fact]
    public void NothingOnThePicture_IsRefused()
    {
        Assert.Equal(InventoryScanRules.NothingFound,
            Assert.Throws<InvalidOperationException>(() => Evaluate(Answer())).Message);
        Assert.Equal(InventoryScanRules.NothingFound,
            Assert.Throws<InvalidOperationException>(() => Evaluate(Answer(Inventory(""), Inventory("", "0")))).Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Das kann ich nicht.")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("{ \"inventare\": null }")]
    [InlineData("{ \"inventare\": [ 5 ] }")]
    [InlineData("{ \"inventare\": [ { \"kacheln\": [ ")]
    public void UnusableAnswer_IsRefused(string json)
        => Assert.Equal("Screenshot konnte nicht gelesen werden, bitte von Hand eintragen.",
            Assert.Throws<InvalidOperationException>(() => Evaluate(json)).Message);

    [Theory]
    [InlineData("KOFFERRAUM (TRNS PRT)", "TRNS PRT")]
    [InlineData("Inventar", null)]
    [InlineData("Kofferraum ()", null)]
    [InlineData("Kofferraum (TRNS", null)]
    [InlineData(null, null)]
    public void Plate_ComesFromTheBrackets(string? title, string? plate)
        => Assert.Equal(plate, InventoryScanRules.PlateFrom(title));

    [Theory]
    [InlineData("trns prt", "TRNSPRT")]
    [InlineData(" TR-NS PRT ", "TRNSPRT")]
    [InlineData(null, "")]
    public void PlateKey_IgnoresCaseSpacesAndHyphens(string? plate, string key)
        => Assert.Equal(key, InventoryScanRules.PlateKey(plate));
}
