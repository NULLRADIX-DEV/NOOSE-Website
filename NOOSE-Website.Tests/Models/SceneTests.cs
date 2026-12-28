using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using NOOSE_Website.Models.People;
using NOOSE_Website.Models.Scenes;

namespace NOOSE_Website.Tests.Models;

public class SceneTests
{
    private const string Markup = "O'\"<b>\u2028&</b> \U0001F600";

    private static JsonElement Parse(Scene scene)
    {
        using var document = JsonDocument.Parse(scene.ToAttribute());
        return document.RootElement.Clone();
    }

    private static IEnumerable<Scene> EveryShape()
    {
        var look = new PersonLook { Hair = HairStyle.Short };
        return
        [
            Scenes.Portrait(look),
            Scenes.Photo("/dateien/personen/foto/1", Markup, Markup),
            Scenes.Paper("Dok", Markup, Markup, Markup, false, "/dokumente/1"),
            Scenes.Follow("Dok", Markup, Markup),
            ReferenceScenes.Cards(8, 2, [1, 3]),
            Scenes.Map([new MapPin(Markup, 0.2, 0.3)], 0),
            Scenes.Ring(70, [40, 30], 1),
            Scenes.Figure("tuer"),
            Scenes.Figure("telefon"),
            Scenes.Web([(Markup, "/personen/1")], 0),
            Scenes.Timeline([Markup], 0),
            Scenes.Trail(3),
            Scenes.Process([new SceneLabel("neben o", Markup)], 0),
            Scenes.Sheet(Markup, Markup, true),
            Scenes.Frame("profil", look),
            Scenes.Pair(look, null),
            Scenes.Ratings([(Markup, 3)], 0),
            Scenes.Curve([1, 2], 0),
            Scenes.Steps([Markup], 0),
            Scenes.Lines(3, 0, true),
        ];
    }

    [Fact]
    public void Scene_json_survives_quotes_and_markup()
    {
        var name = Markup + new string('x', 200);
        var scene = Scenes.Web([(name, "/personen/1")], 0);

        var label = Parse(scene).GetProperty("labels")[0];

        Assert.Equal(name, label.GetProperty("text").GetString());
        Assert.Equal("/personen/1", label.GetProperty("href").GetString());
    }

    [Fact]
    public void Labels_never_contain_markup()
    {
        foreach (var scene in EveryShape())
        {
            var attribute = scene.ToAttribute();

            Assert.DoesNotContain("<", attribute);
            var root = Parse(scene);
            if (!root.TryGetProperty("labels", out var labels))
                continue;
            foreach (var label in labels.EnumerateArray())
                Assert.All(label.EnumerateObject(), p => Assert.Contains(p.Name, new[] { "side", "text", "value", "href", "action" }));
        }
    }

    [Theory]
    [InlineData("//evil.example")]
    [InlineData("/\\evil.example")]
    [InlineData("https://evil.example")]
    [InlineData("javascript:alert(1)")]
    [InlineData("/\t/evil.example")]
    [InlineData("personen")]
    public void Foreign_addresses_are_dropped(string address)
    {
        var web = Parse(Scenes.Web([("a", address)], 0)).GetProperty("labels")[0];
        var paper = Parse(Scenes.Paper("Dok", "t", null, null, false, address));
        var photo = Parse(Scenes.Photo(address));

        Assert.False(web.TryGetProperty("href", out _));
        Assert.False(paper.GetProperty("data").TryGetProperty("href", out _));
        Assert.Equal(0, paper.GetProperty("labels").GetArrayLength());
        Assert.False(photo.GetProperty("data").TryGetProperty("url", out _));
    }

    [Fact]
    public void Unknown_actions_are_dropped()
    {
        var scene = new Scene("frage", Labels: [new SceneLabel("u", "a", Action: "delete")]);

        Assert.False(Parse(scene).GetProperty("labels")[0].TryGetProperty("action", out _));
    }

    [Fact]
    public void Photo_and_paper_name_their_step()
    {
        var photo = Parse(Scenes.Photo("/dateien/personen/foto/1")).GetProperty("labels")[0];
        var paper = Parse(Scenes.Paper("Dok", "t", null, null, true, "/dokumente/1")).GetProperty("labels")[0];

        Assert.Equal("Ganz ansehen", photo.GetProperty("text").GetString());
        Assert.Equal("gross", photo.GetProperty("action").GetString());
        Assert.Equal("Dok öffnen", paper.GetProperty("text").GetString());
        Assert.Equal("/dokumente/1", paper.GetProperty("href").GetString());
    }

    [Fact]
    public void Long_paper_text_never_splits_a_character()
    {
        var text = new string('a', 899) + "\U0001F600";

        var data = Parse(Scenes.Paper("Dok", "t", null, text, false, null)).GetProperty("data");

        Assert.Equal(new string('a', 899), data.GetProperty("text").GetString());
    }

    [Fact]
    public void Unknown_look_becomes_the_question_mark()
    {
        Assert.Equal("frage", Scenes.Portrait(null).Kind);
        Assert.Equal("frage", Scenes.Portrait(new PersonLook()).Kind);
        Assert.Equal("frage", Scenes.Portrait(PersonLook.Parse("""{"haar":"perücke","auf":"nichts"}""")).Kind);
        Assert.Equal("profil", Scenes.Portrait(PersonLook.Parse("""{"maske":"haube"}""")).Kind);
    }

    [Fact]
    public void Look_keeps_the_keys_of_the_drawing_script()
    {
        var look = PersonLook.Parse("""{"haar":"zopf","farbe":"rot","brille":"keine","merkmale":["narbe","x","narbe"]}""");

        Assert.NotNull(look);
        Assert.Equal("""{"haar":"zopf","farbe":"rot","brille":"keine","merkmale":["narbe"]}""", look.ToJson());
        Assert.Equal("Pferdeschwanz, Narbe auf der Wange", look.Describe());
        var drawn = Parse(Scenes.Portrait(look)).GetProperty("data").GetProperty("look");
        Assert.Equal("zopf", drawn.GetProperty("haar").GetString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("[1]")]
    public void Broken_look_is_null(string? json) => Assert.Null(PersonLook.Parse(json));

    [Fact]
    public void Look_words_match_the_drawing_script()
    {
        var script = File.ReadAllText(Path.Combine(WebRoot(), "nr", "gesicht.js"));
        var parts = Block(script, "export const TEILE = {", "\n};");
        var words = Block(script, "const WORTE = {", "\n};");
        var marks = Block(script, "export const MERKMALE = {", "};");

        var keys = Regex.Matches(parts, @"^\s*(\w+): \['[^']*', \{(.*)\}\],", RegexOptions.Multiline)
            .Select(m => (Part: m.Groups[1].Value, Keys: Pairs(m.Groups[2].Value).Select(p => p.Key).ToList()))
            .ToList();
        var said = Regex.Matches(words, @"^\s*(\w+): \{(.*)\},", RegexOptions.Multiline)
            .ToDictionary(m => m.Groups[1].Value, m => Pairs(m.Groups[2].Value));

        Assert.Equal(PersonLook.Vocabulary.Select(v => v.Part), keys.Select(k => k.Part));
        foreach (var (part, choices) in PersonLook.Vocabulary)
        {
            Assert.Equal(choices.Select(c => c.Key), keys.Single(k => k.Part == part).Keys);
            Assert.Equal(choices.Where(c => c.Word is not null).Select(c => (c.Key, c.Word!)), said[part]);
        }

        Assert.Equal(PersonLook.MarkVocabulary.Select(c => (c.Key, c.Word!)), Pairs(marks));
        Assert.Equal(
            new[]
            {
                Enum.GetValues<HairStyle>().Length, Enum.GetValues<BeardStyle>().Length,
                Enum.GetValues<HeadShape>().Length, Enum.GetValues<NoseShape>().Length, Enum.GetValues<ChinShape>().Length,
                Enum.GetValues<Eyewear>().Length, Enum.GetValues<Headwear>().Length, Enum.GetValues<FaceCover>().Length,
                Enum.GetValues<BodyBuild>().Length,
            },
            PersonLook.Vocabulary.Select(v => v.Choices.Count));
        Assert.Equal(Enum.GetValues<BodyMark>().Length, PersonLook.MarkVocabulary.Count);
    }

    private static List<(string Key, string Word)> Pairs(string text)
        => Regex.Matches(text, @"(\w+): '([^']*)'").Select(m => (m.Groups[1].Value, m.Groups[2].Value)).ToList();

    private static string Block(string script, string start, string end)
    {
        var from = script.IndexOf(start, StringComparison.Ordinal);
        Assert.True(from >= 0, $"{start} fehlt");
        from += start.Length;
        var to = script.IndexOf(end, from, StringComparison.Ordinal);
        Assert.True(to > from, $"{end} fehlt");
        return script[from..to];
    }

    private static string WebRoot([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website", "wwwroot"));

    [Theory]
    [InlineData(null, 3)]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    [InlineData(4, 2)]
    [InlineData(20, 2)]
    [InlineData(21, 3)]
    [InlineData(400, 9)]
    public void A_group_has_one_head_per_ten_members(int? members, int heads)
        => Assert.Equal(heads, Scenes.Group(members).Data!["heads"]);
}
