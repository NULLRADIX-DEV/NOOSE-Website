using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using NOOSE_Website.Data.Entities.Evidence;
using NOOSE_Website.Models.Evidence;

namespace NOOSE_Website.Tests.Models;

/// <summary>Which shelf holds what in the evidence room, and which view opens.</summary>
public sealed class EvidenceVaultTests
{
    private static EvidenceItemDisplay Item(string name, int onHand = 1, string? category = null, string? id = null)
        => new(new EvidenceItem { Id = id ?? name, Name = name, Category = category }, onHand);

    private static List<EvidenceItemDisplay> Many(int count, string category)
        => Enumerable.Range(1, count).Select(i => Item($"{category} {i:000}", i, category)).ToList();

    private static string Script(string name, [CallerFilePath] string here = "")
        => File.ReadAllText(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website", "wwwroot", "nr", name));

    [Fact]
    public void Every_category_gets_one_shelf_and_the_nameless_one_stands_last()
    {
        var shelves = EvidenceVault.Arrange(
            [Item("Zange", 1, "Werkzeug"), Item("Kiste"), Item("Pistole", 2, "Waffen"), Item("Axt", 1, "werkzeug"), Item("Leer", 0, "Akten")], false);

        Assert.Equal(["Waffen", "Werkzeug", "Ohne Kategorie"], shelves.Select(s => s.Name));
        Assert.Equal(EvidenceStock.NoCategoryKey, shelves[^1].Key);
        Assert.Equal(["Axt", "Zange"], shelves[1].Items.Select(i => i.Item.Name));
        Assert.All(shelves, s => Assert.Equal(1, s.Bays));
    }

    [Fact]
    public void Empty_items_stay_away_unless_asked_and_a_negative_stock_always_shows()
    {
        var rows = new[] { Item("a", 0, "X"), Item("b", -2, "Y") };

        Assert.Equal(["Y"], EvidenceVault.Arrange(rows, false).Select(s => s.Name));
        Assert.Equal(["X", "Y"], EvidenceVault.Arrange(rows, true).Select(s => s.Name));
    }

    [Fact]
    public void The_same_stock_always_stands_in_the_same_places()
    {
        var rows = Many(33, "Waffen").Concat(Many(7, "Drogen")).Append(Item("Gleich", 1, "Drogen", "2")).Append(Item("Gleich", 1, "Drogen", "1")).ToList();
        var mixed = rows.OrderBy(r => r.Item.Name[^1]).ThenByDescending(r => r.OnHand).ToList();

        Assert.Equal(EvidenceVault.Drawing(EvidenceVault.Arrange(rows, false)), EvidenceVault.Drawing(EvidenceVault.Arrange(mixed, false)));
    }

    [Theory]
    [InlineData(1, 1, 0)]
    [InlineData(20, 1, 0)]
    [InlineData(21, 2, 0)]
    [InlineData(80, 4, 0)]
    [InlineData(93, 4, 13)]
    public void A_large_category_gets_more_cabinets_up_to_a_limit(int items, int bays, int more)
    {
        var shelf = Assert.Single(EvidenceVault.Arrange(Many(items, "Waffen"), false));

        Assert.Equal((bays, more), (shelf.Bays, shelf.More));
        // the list beside the picture still holds every one
        Assert.Equal(items, shelf.Items.Count);
        using var drawing = JsonDocument.Parse(EvidenceVault.Drawing([shelf]));
        var drawn = drawing.RootElement.GetProperty("regale")[0];
        Assert.Equal(items - more, drawn.GetProperty("d").GetArrayLength());
        Assert.Equal(more, drawn.GetProperty("mehr").GetInt32());
    }

    [Fact]
    public void Odd_names_survive_the_drawing()
    {
        const string name = "Kiste \"A\" <b>&</b> 😀";
        using var drawing = JsonDocument.Parse(EvidenceVault.Drawing(EvidenceVault.Arrange([Item(name, 3, "'\"<")], false)));

        var shelf = drawing.RootElement.GetProperty("regale")[0];
        Assert.Equal("'\"<", shelf.GetProperty("k").GetString());
        Assert.Equal(name, shelf.GetProperty("d")[0][1].GetString());
        Assert.Equal(3, shelf.GetProperty("d")[0][3].GetInt32());
    }

    [Fact]
    public void An_empty_store_still_gives_a_drawing()
        => Assert.Equal("""{"regale":[]}""", EvidenceVault.Drawing(EvidenceVault.Arrange([], true)));

    [Fact]
    public void The_state_names_what_is_open_and_what_a_search_found()
    {
        var shelves = EvidenceVault.Arrange([Item("Pistole", 2, "Waffen"), Item("Messer", 1, "Waffen"), Item("Wasserpistole", 1, "Spielzeug")], false);

        var hits = EvidenceVault.Hits(shelves, "PISTOLE");
        using var searched = JsonDocument.Parse(EvidenceVault.State(null, null, hits));
        Assert.Equal(["Wasserpistole", "Pistole"], searched.RootElement.GetProperty("treffer").EnumerateArray().Select(t => t.GetString()!));

        using var open = JsonDocument.Parse(EvidenceVault.State(shelves[1], shelves[1].Items[0], null));
        Assert.Equal("Waffen", open.RootElement.GetProperty("regal").GetString());
        Assert.Equal("Messer", open.RootElement.GetProperty("ding").GetString());
        Assert.Equal(JsonValueKind.Null, open.RootElement.GetProperty("treffer").ValueKind);
    }

    [Fact]
    public void An_address_leads_back_to_its_shelf()
    {
        var shelves = EvidenceVault.Arrange([Item("Kiste"), Item("Pistole", 1, "Waffen & Munition")], false);

        Assert.Equal("/asservatenkammer?regal=Waffen%20%26%20Munition&gegenstand=Pistole",
            EvidenceVault.Address(new("Waffen & Munition", "Pistole")));
        Assert.Equal("/asservatenkammer?ansicht=raum", EvidenceVault.Address(new()));
        Assert.Equal("/asservatenkammer?ansicht=liste&kategorie=-&leere=1", EvidenceVault.ListAddress(new("-", ShowZero: true)));
        Assert.Equal("Waffen & Munition", EvidenceVault.Find(shelves, "waffen & munition")?.Name);
        Assert.Equal("Ohne Kategorie", EvidenceVault.Find(shelves, "-")?.Name);
        Assert.Null(EvidenceVault.Find(shelves, "gibt es nicht"));
    }

    [Theory]
    // nothing asked, nothing chosen: the room, on a phone the list, unknown until the screen is measured
    [InlineData(null, false, false, false, true)]
    [InlineData(null, false, false, true, false)]
    [InlineData(null, false, false, null, null)]
    // the agent's own choice
    [InlineData(null, false, true, false, false)]
    // the address wins over both
    [InlineData("raum", false, true, true, true)]
    [InlineData("liste", false, false, false, false)]
    [InlineData(null, true, true, true, true)]
    [InlineData("quatsch", false, false, false, true)]
    public void The_address_wins_then_the_choice_then_the_screen(string? asked, bool atPlace, bool keepsList, bool? phone, bool? room)
        => Assert.Equal(room, EvidenceVault.ShowsRoom(asked, atPlace, keepsList, phone));

    [Theory]
    [InlineData("Combat Pistol", "Waffen", "waffe")]
    [InlineData("Pump Shotgun", "Waffen", "gewehr")]
    [InlineData("Klappmesser", "Waffen", "messer")]
    [InlineData("Schlagring", "Waffen", "waffe")]
    [InlineData("9 mm", "Munition", "munition")]
    [InlineData("Kevlarweste (FIB-Ausgabe)", "Schutzausrüstung", "schutz")]
    [InlineData("Bargeld, gebündelt", "Wertsachen", "geld")]
    [InlineData("Diamantring", null, "schmuck")]
    [InlineData("Mobiltelefon, entsperrt", "Kommunikation", "telefon")]
    [InlineData("Amnestie-Spritze", "Medizinisch", "medizin")]
    [InlineData("Unbekanntes Ding", "Drogen", "droge")]
    [InlineData("Unbekanntes Ding", null, "kiste")]
    public void An_item_looks_like_its_name_then_like_its_category(string name, string? category, string symbol)
        => Assert.Equal(symbol, EvidenceSymbols.Of(name, category));

    [Fact]
    public void The_script_draws_every_symbol_and_counts_the_same_places()
    {
        var bodies = Regex.Match(Script("kammer-dinge.js"), @"const MAKERS = \{(?<all>.*?)\n\};", RegexOptions.Singleline).Groups["all"].Value;
        var drawn = Regex.Matches(bodies.ReplaceLineEndings("\n"), @"^    (?<name>[a-z]+): b =>", RegexOptions.Multiline).Select(m => m.Groups["name"].Value);

        Assert.Equal(EvidenceSymbols.All.Order(StringComparer.Ordinal), drawn.Order(StringComparer.Ordinal));
        Assert.Contains($"export const PLACES = {EvidenceVault.Places};", Script("kammer-raum.js"), StringComparison.Ordinal);
        Assert.Contains("chamber({", Script("buehne.js"), StringComparison.Ordinal);
    }

    [Fact]
    public void The_sentences_count_right()
    {
        Assert.Equal("5 Stück in 2 Sorten.", EvidenceVault.Sentence(Assert.Single(EvidenceVault.Arrange([Item("a", 5, "X"), Item("b", -1, "X")], false))));
        Assert.Equal("3 Stück in einer Sorte.", EvidenceVault.Sentence(Assert.Single(EvidenceVault.Arrange([Item("a", 3, "X")], false))));
        Assert.Equal("Dazu liegt nichts in der Kammer.", EvidenceVault.Found(0));
        Assert.Equal("Ein Gegenstand passt dazu.", EvidenceVault.Found(1));
    }
}
