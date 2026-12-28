using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using NOOSE_Website.Models.People;

namespace NOOSE_Website.Tests.Models;

/// <summary>The draft behind the look builder, and its chip labels.</summary>
public sealed class LookDraftTests
{
    private static PersonLook Stored() => PersonLook.Parse("""{"haar":"kurz","bart":"voll","merkmale":["narbe"]}""")!;

    private static LookDraft Loaded(PersonLook? stored)
    {
        var draft = new LookDraft();
        draft.Load(stored);
        return draft;
    }

    [Fact]
    public void Choosing_changes_the_draft_and_not_the_stored_look()
    {
        var stored = Stored();
        var before = stored.ToJson();
        var draft = Loaded(stored);

        draft.Choose("haar", "lang");
        draft.Choose("bart", null);
        draft.Mark("tattoo", true);
        draft.Mark("narbe", false);

        Assert.Equal("""{"haar":"lang","merkmale":["tattoo"]}""", draft.Look.ToJson());
        Assert.True(draft.Dirty);
        Assert.Equal(before, stored.ToJson());
    }

    [Fact]
    public void Every_choice_can_be_made_and_read_back()
    {
        var draft = Loaded(null);

        foreach (var (part, choices) in PersonLook.Vocabulary)
        {
            foreach (var choice in choices)
            {
                draft.Choose(part, choice.Key);
                Assert.Equal(choice.Key, draft.Look.KeyOf(part));
            }

            draft.Choose(part, "unbekannt");
            Assert.Null(draft.Look.KeyOf(part));
        }
    }

    [Fact]
    public void Marks_keep_the_order_of_the_vocabulary()
    {
        var draft = Loaded(null);

        draft.Mark("tattoo", true);
        draft.Mark("narbe", true);
        draft.Mark("narbe", true);

        Assert.Equal(new[] { BodyMark.Scar, BodyMark.Tattoo }, draft.Look.Marks);
    }

    [Fact]
    public void Clear_opens_every_part_and_revert_brings_the_stored_look_back()
    {
        var draft = Loaded(Stored());

        draft.Clear();
        Assert.Null(PersonLook.Stored(draft.Look));
        Assert.True(draft.Dirty);

        draft.Revert();
        Assert.Equal(Stored().ToJson(), draft.Look.ToJson());
        Assert.False(draft.Dirty);
    }

    [Fact]
    public void A_newer_stored_look_is_taken_only_without_own_choices()
    {
        var draft = Loaded(Stored());

        draft.Follow(Stored().With("haar", "bob"));
        Assert.Equal("bob", draft.Look.KeyOf("haar"));

        draft.Choose("haar", "lang");
        draft.Follow(Stored());
        Assert.Equal("lang", draft.Look.KeyOf("haar"));
    }

    [Fact]
    public void The_sentence_says_what_a_picture_still_needs()
    {
        var draft = Loaded(null);
        Assert.Equal("Noch keine Angabe.", draft.Sentence);

        draft.Choose("bart", "voll");
        Assert.Equal("Vollbart. Für ein Bild fehlt noch die Frisur oder eine Kopfbedeckung.", draft.Sentence);

        draft.Choose("haar", "kurz");
        Assert.Equal("Kurze Haare, Vollbart.", draft.Sentence);
    }

    [Fact]
    public void The_hair_colour_is_not_asked_and_survives_every_change()
    {
        var draft = Loaded(PersonLook.Parse("""{"haar":"kurz","farbe":"rot","bart":"voll"}"""));

        Assert.DoesNotContain(PersonLook.Vocabulary, v => v.Part == "farbe");
        Assert.Null(draft.Look.KeyOf("farbe"));
        Assert.Equal("Kurze Haare, Vollbart.", draft.Sentence);

        draft.Choose("haar", "lang");
        draft.Choose("farbe", "blond");
        Assert.Equal("""{"haar":"lang","farbe":"rot","bart":"voll"}""", PersonLook.Stored(draft.Look));

        draft.Clear();
        Assert.Equal("Noch keine Angabe.", draft.Sentence);
        Assert.Equal("""{"farbe":"rot"}""", PersonLook.Stored(draft.Look));
    }

    [Fact]
    public void Chip_labels_equal_the_drawing_script()
    {
        var script = File.ReadAllText(Path.Combine(Project(), "wwwroot", "nr", "gesicht.js"));
        var parts = Regex.Matches(script, @"^\s*(\w+): \['([^']*)', \{(.*)\}\],", RegexOptions.Multiline)
            .Select(m => (Key: m.Groups[1].Value, Name: m.Groups[2].Value, Choices: Pairs(m.Groups[3].Value)))
            .ToList();
        var marks = Regex.Match(script, @"export const MERKMALE = \{(.*)\};").Groups[1].Value;

        Assert.Equal(PersonLook.Vocabulary.Select(v => v.Part), parts.Select(p => p.Key));
        foreach (var part in parts)
        {
            Assert.Equal(part.Name, LookLabels.Part(part.Key));
            Assert.Equal(part.Choices, LookLabels.Choices(part.Key));
        }

        Assert.Equal(Pairs(marks), LookLabels.MarkChoices());
    }

    private static List<(string Key, string Label)> Pairs(string text)
        => Regex.Matches(text, @"(\w+): '([^']*)'").Select(m => (m.Groups[1].Value, m.Groups[2].Value)).ToList();

    private static string Project([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website"));
}
