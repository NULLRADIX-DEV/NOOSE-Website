using System.Text.Json;
using NOOSE_Website.Data.Entities.Evidence;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Evidence;
using NOOSE_Website.Models.Operations;
using NOOSE_Website.Models.Organisations;
using NOOSE_Website.Models.People;
using NOOSE_Website.Models.Scenes;

namespace NOOSE_Website.Tests.Models;

/// <summary>Stocks and evidence on the stage: which things a row shows, which of them it brings forward.</summary>
public class ThingScenesTests
{
    private static JsonElement Data(Scene? scene)
    {
        using var document = JsonDocument.Parse(scene!.ToAttribute());
        return document.RootElement.GetProperty("data").Clone();
    }

    private static List<SceneThing> Things(int count) => Enumerable.Range(1, count).Select(i => new SceneThing($"Ding {i}", $"{i}")).ToList();

    private static string[] Names(JsonElement data) => data.GetProperty("dinge").EnumerateArray().Select(d => d[0].GetString()!).ToArray();

    private static EvidenceEntryDisplay Entry(string id, params (string Name, int Quantity)[] lines)
        => new(new EvidenceEntry { Id = id, CaseNumber = id }, "Lager", null, "Falke",
            lines.Select(l => new EvidenceLineDisplay(l.Name, l.Name, false, l.Quantity)).ToList());

    private static EvidenceProtocolView Protocol(long cash, long blackMoney, EvidenceProtocolPhotoView[] photos, params ScannedItem[] items)
        => new("p", 1, EvidenceOrigin.Person, null, null, null, null, null, false, new DateTime(2026, 12, 20, 18, 0, 0, DateTimeKind.Utc), null, null,
            cash, blackMoney, items, photos, null, null, false, false);

    [Fact]
    public void A_dozen_is_drawn_and_the_rest_counted()
    {
        var few = Data(ThingScenes.All(Things(3), 1));
        Assert.Equal(["Ding 1", "Ding 2", "Ding 3"], Names(few));
        Assert.Equal(1, few.GetProperty("current").GetInt32());
        Assert.False(few.TryGetProperty("gesamt", out _));

        var many = Data(ThingScenes.All(Things(17)));
        Assert.Equal(ThingScenes.Limit, Names(many).Length);
        Assert.Equal(17, many.GetProperty("gesamt").GetInt32());
    }

    [Fact]
    public void A_later_row_still_shows_its_thing_among_a_full_dozen()
    {
        var late = Data(ThingScenes.All(Things(17), 14));

        var (from, at) = (late.GetProperty("von").GetInt32(), late.GetProperty("current").GetInt32());
        Assert.Equal(ThingScenes.Limit, Names(late).Length);
        Assert.Equal((14, "Ding 15"), (from + at, Names(late)[at]));
    }

    [Fact]
    public void Weapons_and_inventory_share_one_drawing()
    {
        List<OrgStock> weapons = [new("Sonderbau", "3"), new("Machete", null)];
        List<OrgStock> inventory = [new("Kokain", "4 kg")];
        var things = OrgEntries.Things(weapons, inventory);
        var rows = OrgEntries.Stock(weapons, "Waffe", things).Concat(OrgEntries.Stock(inventory, "Gegenstand", things, weapons.Count)).ToList();

        Assert.Equal([0, 1, 2], rows.Select(r => Data(r.Scene).GetProperty("current").GetInt32()));
        Assert.Single(rows.Select(r => Data(r.Scene).GetProperty("dinge").GetRawText()).Distinct());
        // unknown weapon stays one
        Assert.Equal(["waffe", "messer", "droge"], Data(rows[0].Scene).GetProperty("dinge").EnumerateArray().Select(d => d[1].GetString()!));
        Assert.Equal("4 kg", rows[2].Sub);
    }

    [Fact]
    public void A_booking_lights_all_its_things_and_leaves_the_others_standing()
    {
        var rows = PersonEntries.Evidence([Entry("a", ("Pistole", 2)), Entry("b", ("Kokain", 5), ("Laptop", 1))]);

        var second = Data(rows[1].Scene);
        Assert.Equal(["Pistole", "Kokain", "Laptop"], Names(second));
        Assert.Equal("[1,2]", second.GetProperty("hell").GetRawText());
        Assert.Equal([0, 1, 1], second.GetProperty("dinge").EnumerateArray().Select(d => d[3].GetInt32()));
    }

    [Fact]
    public void A_booking_past_the_dozen_stands_alone()
    {
        IReadOnlyList<IReadOnlyList<SceneThing>> rows = [Things(12), [new SceneThing("Helm")]];

        Assert.Equal(["Helm"], Names(Data(ThingScenes.Groups(rows, 1))));
        Assert.Equal("kiste", ThingScenes.Groups([[], Things(1)], 0).Kind);
        Assert.Equal("kiste", ThingScenes.All([]).Kind);
    }

    [Fact]
    public void A_protocol_shows_items_and_money_and_keeps_its_photo()
    {
        var photo = new EvidenceProtocolPhotoView("f1", "tasche.png", false);
        var full = Protocol(1200, 300, [photo], new ScannedItem("Dietrich", null, 4));

        var data = Data(OperationEntries.ProtocolsScene([full], 0));
        Assert.Equal(["Dietrich", "Bargeld", "Schwarzgeld"], Names(data));
        Assert.Equal(photo.Url, data.GetProperty("foto").GetString());
        Assert.Equal("vorschau", OperationEntries.ProtocolsScene([Protocol(0, 0, [photo])], 0).Kind);
        Assert.Equal("kiste", OperationEntries.ProtocolsScene([]).Kind);
    }

    [Fact]
    public void An_item_keeps_the_way_to_its_picture()
    {
        var plain = new EvidenceItem { Id = "i1", Name = "Ding", Category = "Schutzausrüstung" };
        Assert.False(Data(EvidenceRecords.Picture(new EvidenceItemDisplay(plain, 3))).TryGetProperty("foto", out _));

        plain.ImageFileName = "a.png";
        var data = Data(EvidenceRecords.Picture(new EvidenceItemDisplay(plain, 3)));
        Assert.Equal(EvidenceRoomSections.ImageAddress("i1"), data.GetProperty("foto").GetString());
        Assert.Equal("""["Ding","schutz","3 St\u00FCck"]""", data.GetProperty("dinge")[0].GetRawText());
    }
}
