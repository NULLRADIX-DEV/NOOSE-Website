using NOOSE_Website.Models.Evidence;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Services;

/// <summary>Tiles become items in code, and the shown totals decide whether the sum can be trusted.</summary>
public sealed class InventoryScanRulesTests
{
    private const string SamePlate = "Dieses Kennzeichen kommt mehrfach vor, übernimm nur den aktuellen Stand.";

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

        Assert.Equal(new[] { false, false, true, false }, result.Inventories.Select(i => i.Verified).ToArray());
        Assert.All(result.Inventories.Take(2), i => Assert.Equal(
            "Dieses Inventar kommt doppelt vor, übernimm es nur einmal.", Assert.Single(i.Warnings)));
        Assert.Equal(SamePlate, Assert.Single(result.Inventories[3].Warnings));
    }

    [Fact]
    public void SameTrunkAtTwoTimes_IsNeverPreselected()
    {
        var found = Evaluate(Answer(
            Inventory(Tile("Dango", "17"), "17"),
            Inventory(Tile("Dango", "20"), "20", title: "\"Kofferraum (trns-prt)\""),
            Inventory(Tile("Dango", "5"), "5", title: "\"Kofferraum (LS 1)\"")), images: 3).Inventories;

        Assert.All(found.Take(2), i =>
        {
            Assert.Equal(SamePlate, Assert.Single(i.Warnings));
            Assert.False(i.Verified);
        });
        Assert.Empty(found[2].Warnings);
        Assert.Equal(new[] { 2 }, InventoryScanRules.Preselect(found, single: false).ToArray());
    }

    [Fact]
    public void TrunkAndGloveBoxOfOneCar_AreBothFine()
    {
        var found = Evaluate(Answer(
            Inventory(Tile("Dango", "17"), "17"),
            Inventory(Tile("Dango", "2"), "2", title: "\"HANDSCHUHFACH (TRNS PRT)\""))).Inventories;

        Assert.All(found, i => Assert.True(i.Verified));
        Assert.Equal(new[] { 0, 1 }, InventoryScanRules.Preselect(found, single: false).ToArray());
    }

    [Fact]
    public void NameInBrackets_IsNeitherAPlateNorPreselected()
    {
        var found = Evaluate(Answer(
            Inventory(Tile("Dango", "17"), "17", title: "\"Inventar (Max Muster)\""),
            Inventory(Tile("Dango", "20"), "20", title: "\"Inventar (Max Muster)\""))).Inventories;

        Assert.All(found, i =>
        {
            Assert.Null(i.LicensePlate);
            Assert.Empty(i.Warnings);
        });
        Assert.Empty(InventoryScanRules.Preselect(found, single: false));
    }

    [Fact]
    public void InventoriesWithoutAPlate_AreNotTheSameVehicle()
    {
        var found = Evaluate(Answer(
            Inventory(Tile("Dango", "17"), "17", title: "\"Inventar\""),
            Inventory(Tile("Dango", "20"), "20", title: "\"Inventar\""))).Inventories;

        Assert.All(found, i => Assert.True(i.Verified));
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
        var trunk = Single(Inventory(Tile(new string('a', 250), "5"), title: $"\"Kofferraum ({new string('B', 50)})\""));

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
    [InlineData(" handschuhfach (LS 1)", "LS 1")]
    [InlineData("Inventar", null)]
    [InlineData("Inventar (Max Muster)", null)]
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

    private static ScannedInventory Found(bool verified, string? plate = null, long cash = 0, long blackMoney = 0, params ScannedItem[] items)
    {
        var total = items.Sum(i => i.Quantity);
        return new ScannedInventory(null, plate, items, verified ? total : total + 1, null, 0m, cash, blackMoney, 0,
            verified ? [] : ["Summe passt nicht."]);
    }

    private static EvidenceLineInput Line(string name, int quantity, string? itemId = null, string? category = null)
        => new() { ItemName = name, Quantity = quantity, ItemId = itemId, NewItemCategory = category };

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(false, true)]
    public void SingleResult_IsPreselected(bool verified, bool single)
        => Assert.Equal(new[] { 0 }, InventoryScanRules.Preselect([Found(verified)], single).ToArray());

    [Fact]
    public void SeveralResults_OnlyCheckedTrunksArePreselected()
    {
        ScannedInventory[] found = [Found(true), Found(false, "LS 2"), Found(true, "TRNS PRT"), Found(true, "LS 1")];

        Assert.Equal(new[] { 2, 3 }, InventoryScanRules.Preselect(found, single: false).ToArray());
        Assert.Empty(InventoryScanRules.Preselect(found, single: true));

        // same plate, other spelling
        found[1] = Found(true, "trns-prt");
        Assert.Equal(new[] { 3 }, InventoryScanRules.Preselect(found, single: false).ToArray());
    }

    [Fact]
    public void Remaining_KeepsUntakenContent_InOrder()
    {
        var item = new ScannedItem("Dango", null, 1);
        ScannedInventory[] found =
            [Found(false, "LS 1", items: [item]), Found(true, "LS 2", items: [item]), Found(false), Found(true, cash: 5)];

        var rest = InventoryScanRules.Remaining(found, [1], single: false);

        Assert.Equal(2, rest.Count);
        Assert.Same(found[0], rest[0]);
        Assert.Same(found[3], rest[1]);

        // positions count anew
        Assert.Same(found[0], Assert.Single(InventoryScanRules.Remaining(rest, [1], single: false)));
    }

    [Fact]
    public void Remaining_IsEmpty_OnceEverythingWithContentIsTaken()
    {
        var item = new ScannedItem("Dango", null, 1);
        ScannedInventory[] found = [Found(true, items: [item]), Found(false), Found(true, items: [item])];

        Assert.Empty(InventoryScanRules.Remaining(found, [0, 2], single: false));
        Assert.Empty(InventoryScanRules.Remaining(found, [0], single: true));
    }

    [Theory]
    [InlineData(1, "1 Inventar ist noch nicht übernommen.")]
    [InlineData(2, "2 Inventare sind noch nicht übernommen.")]
    public void RemainingText_CountsTheInventories(int count, string expected)
        => Assert.Equal(expected, InventoryScanRules.RemainingText(count));

    [Fact]
    public void StoredImages_StartWithTheUnreadOnes()
    {
        var images = Enumerable.Range(0, 8).Select(i => (Key: $"b{i}", AlreadyRead: i is 0 or 2)).ToList();

        Assert.Equal(new[] { "b1", "b3", "b4", "b5", "b6" }, InventoryScanRules.ChooseImages([], [], images).ToArray());
    }

    [Fact]
    public void StoredImages_KeepTheChoice_WhenTheListChanges()
    {
        // b1 deselected, b9 gone, b3 new
        var chosen = InventoryScanRules.ChooseImages(["b9", "b2"], ["b1", "b2", "b9"], [("b1", false), ("b2", true), ("b3", false)]);

        Assert.Equal(new[] { "b2", "b3" }, chosen.ToArray());
    }

    [Fact]
    public void CountText_NamesBothNumbers()
    {
        var item = new ScannedItem("Dango", null, 1429);

        Assert.Equal("1.429 gelesen, 1.429 angezeigt", InventoryScanRules.CountText(Found(true, items: [item])));
        Assert.Equal("1.429 gelesen, 1.430 angezeigt", InventoryScanRules.CountText(Found(false, items: [item])));
        Assert.Equal("1.429 gelesen", InventoryScanRules.CountText(Found(true, items: [item]) with { ShownCount = null }));
    }

    [Theory]
    [InlineData(0L, 0L, null)]
    [InlineData(12500L, 0L, "Im Bild: 12.500 $ Bargeld.")]
    [InlineData(0L, 300L, "Im Bild: 300 $ Schwarzgeld.")]
    [InlineData(12500L, 300L, "Im Bild: 12.500 $ Bargeld und 300 $ Schwarzgeld.")]
    public void MoneyText_NamesOnlyWhatIsThere(long cash, long blackMoney, string? expected)
        => Assert.Equal(expected, InventoryScanRules.MoneyText(Found(true, cash: cash, blackMoney: blackMoney)));

    [Fact]
    public void Content_IsItemsOrMoney()
    {
        Assert.False(InventoryScanRules.HasContent(Found(false)));
        Assert.True(InventoryScanRules.HasContent(Found(true, blackMoney: 1)));
        Assert.True(InventoryScanRules.HasContent(Found(true, items: [new ScannedItem("Dango", null, 1)])));
    }

    [Fact]
    public void ErrorText_ShowsOnlyOwnSentences()
    {
        Assert.Equal("Aufgebraucht.", InventoryScanRules.ErrorText(new InvalidOperationException("Aufgebraucht.")));
        Assert.Equal("Kein Recht.", InventoryScanRules.ErrorText(new UnauthorizedAccessException("Kein Recht.")));
        Assert.Equal(InventoryScanRules.Unusable, InventoryScanRules.ErrorText(new ObjectDisposedException("db")));
        Assert.Equal(InventoryScanRules.Unusable, InventoryScanRules.ErrorText(new HttpRequestException("socket")));
        Assert.Equal(InventoryScanRules.Unusable, InventoryScanRules.ErrorText(
            new InvalidOperationException("transient failure", new TimeoutException())));
        Assert.Equal(InventoryScanRules.Unusable, InventoryScanRules.ErrorText(new OperationCanceledException()));
    }

    [Fact]
    public void Merge_AddsToTheSameLineObject()
    {
        var ramune = Line(" ramune ", 5, "r");
        var dango = Line("Dango", 2, category: "Essen");

        var lines = InventoryScanRules.Merge([ramune, dango],
            [new ScannedItem("Ramune", "r", 125), new ScannedItem("dango", null, 17), new ScannedItem("Onigiri", "o", 127)], replace: false);

        Assert.Equal(3, lines.Count);
        Assert.Same(ramune, lines[0]);
        Assert.Same(dango, lines[1]);
        Assert.Equal((130, "r"), (ramune.Quantity, ramune.ItemId));
        Assert.Equal((19, "Essen"), (dango.Quantity, dango.NewItemCategory));
        Assert.Null(dango.ItemId);
        Assert.Equal(("Onigiri", "o", 127), (lines[2].ItemName, lines[2].ItemId, lines[2].Quantity));
    }

    [Fact]
    public void Merge_Replacing_DropsTheOldLines()
    {
        var old = Line("Ramune", 5, "r");

        var line = Assert.Single(InventoryScanRules.Merge([old, Line("Dango", 2)], [new ScannedItem("Ramune", "r", 125)], replace: true));

        Assert.NotSame(old, line);
        Assert.Equal(("Ramune", 125), (line.ItemName, line.Quantity));
        Assert.Equal(5, old.Quantity);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Merge_DropsTheEmptyStartLine(bool replace)
    {
        var lines = InventoryScanRules.Merge([Line(" ", 1)], [new ScannedItem("Dango", null, 17), new ScannedItem("Ramune", "r", 3)], replace);

        Assert.Equal(new[] { "Dango", "Ramune" }, lines.Select(l => l.ItemName).ToArray());
    }

    [Fact]
    public void Merge_SumsTheSameItemOfTwoInventories()
    {
        var line = Assert.Single(InventoryScanRules.Merge([], [new ScannedItem("Dango", null, 17), new ScannedItem("DANGO", null, 3)], replace: false));

        Assert.Equal(("Dango", 20), (line.ItemName, line.Quantity));
    }

    [Fact]
    public void Merge_KeepsDifferentCatalogItemsApart()
    {
        var lines = InventoryScanRules.Merge([Line("Ramune", 5, "small")], [new ScannedItem("RAMUNE", "big", 3)], replace: false);

        Assert.Equal(new[] { 5, 3 }, lines.Select(l => l.Quantity).ToArray());
    }

    [Fact]
    public void Merge_RefusesATooLargeSum_AndChangesNothing()
    {
        var ramune = Line("Ramune", 5);
        var dango = Line("Dango", InventoryScanRules.MaxQuantity - 1);

        var error = Assert.Throws<InvalidOperationException>(() => InventoryScanRules.Merge([ramune, dango],
            [new ScannedItem("Ramune", null, 3), new ScannedItem("Dango", null, 2)], replace: false));

        Assert.Equal("Die Menge von „Dango“ wird zu groß. Mehr als 1.000.000 gehen nicht.", error.Message);
        Assert.True(InventoryScanRules.IsRefusal(error));
        Assert.Equal((5, InventoryScanRules.MaxQuantity - 1), (ramune.Quantity, dango.Quantity));

        InventoryScanRules.Merge([dango], [new ScannedItem("Dango", null, 1)], replace: false);
        Assert.Equal(InventoryScanRules.MaxQuantity, dango.Quantity);
    }

    [Theory]
    [InlineData(null, " ", 1, true, false)]
    [InlineData(null, " ", 127, false, true)]
    [InlineData(null, "", 0, false, true)]
    [InlineData(null, "Onigiri", 1, false, false)]
    [InlineData("onigiri", "", 127, false, false)]
    public void ACountWithoutAnItem_IsRefused_AnUntouchedRowIsNot(string? itemId, string name, int quantity, bool blank, bool refused)
    {
        var line = Line(name, quantity, itemId);

        Assert.Equal(blank, InventoryScanRules.IsBlank(line));
        var error = Record.Exception(() => InventoryScanRules.RequireNamed([Line("Dango", 2), line]));
        Assert.Equal(refused ? InventoryScanRules.Nameless : null, error?.Message);
    }

    [Fact]
    public void Merge_DropsACountWithoutAnItem_OnlyWhenReplacing()
    {
        var cleared = Line("", 127);

        var error = Assert.Throws<InvalidOperationException>(() => InventoryScanRules.Merge([cleared], [new ScannedItem("Dango", null, 1)], replace: false));

        Assert.Equal(InventoryScanRules.Nameless, error.Message);
        Assert.Equal("Dango", Assert.Single(InventoryScanRules.Merge([cleared], [new ScannedItem("Dango", null, 1)], replace: true)).ItemName);
    }

    [Fact]
    public void Rename_LetsGoOfTheItem_OnlyForAnotherName()
    {
        var line = Line("Onigiri", 127, "onigiri");

        InventoryScanRules.Rename(line, " onigiri ");
        Assert.Equal("onigiri", line.ItemId);

        InventoryScanRules.Rename(line, null);
        Assert.Null(line.ItemId);
        Assert.Equal((string.Empty, 127), (line.ItemName, line.Quantity));
    }
}
