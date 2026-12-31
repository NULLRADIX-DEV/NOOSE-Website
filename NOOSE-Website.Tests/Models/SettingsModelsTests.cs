using System.Runtime.CompilerServices;
using System.Text.Json;
using NOOSE_Website.Components.Setup.Nr;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Models.Threat;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Models;

/// <summary>What the settings pages compute by themselves: pictures, sums, releases, words.</summary>
public sealed class SettingsModelsTests
{
    private static JsonElement Data(Scene scene)
    {
        using var document = JsonDocument.Parse(scene.ToAttribute());
        return document.RootElement.GetProperty("data").Clone();
    }

    private static string Script(string name, [CallerFilePath] string here = "")
        => File.ReadAllText(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website", "wwwroot", "nr", name));

    [Fact]
    public void The_desk_stands_like_the_settings()
    {
        var data = Data(SettingsScenes.Desk([0, 0.5, 7, double.NaN], [true, false], 1));

        Assert.Equal("pult", data.GetProperty("bild").GetString());
        Assert.Equal(new[] { 0, 50, 100, 0 }, data.GetProperty("regler").EnumerateArray().Select(v => v.GetInt32()));
        Assert.Equal(new[] { true, false }, data.GetProperty("schalter").EnumerateArray().Select(v => v.GetBoolean()));
        Assert.Equal(1, data.GetProperty("current").GetInt32());
    }

    [Fact]
    public void A_picture_never_draws_more_than_it_can()
    {
        var desk = Data(SettingsScenes.Desk(Enumerable.Repeat(0.5, 40).ToList(), [], 30));
        Assert.Equal(SettingsScenes.Limit, desk.GetProperty("regler").GetArrayLength());
        Assert.Equal(-1, desk.GetProperty("current").GetInt32());
        Assert.Equal(1, Data(SettingsScenes.Desk(0)).GetProperty("regler").GetArrayLength());

        var wall = Data(SettingsScenes.Slips(500, 45));
        Assert.Equal(40, wall.GetProperty("zettel").GetInt32());
        Assert.Equal(-1, wall.GetProperty("current").GetInt32());
    }

    [Theory]
    [InlineData("pult")]
    [InlineData("zettelwand")]
    public void Every_picture_has_its_drawing(string name)
    {
        Assert.Contains($"export function {name}(", Script("pult-bilder.js"), StringComparison.Ordinal);
        Assert.Contains("pult-bilder.js", Script("buehne.js"), StringComparison.Ordinal);
    }

    [Fact]
    public void The_defaults_of_the_threat_score_add_up()
        => Assert.Empty(ThreatScoreFields.Off(new ThreatScoreConfiguration()));

    [Fact]
    public void A_changed_share_names_the_part_that_no_longer_fits()
    {
        var score = new ThreatScoreConfiguration();
        score.CapS1 += 1;

        Assert.Equal("f-anteile", Assert.Single(ThreatScoreFields.Off(score)).Key);
    }

    [Fact]
    public void Every_number_of_the_threat_score_writes_what_it_reads()
    {
        foreach (var field in ThreatScoreFields.Shared.Concat(ThreatScoreFields.Faction).Concat(ThreatScoreFields.Person).SelectMany(p => p.Fields))
        {
            var score = new ThreatScoreConfiguration();
            var wanted = field.Get(score) + 1;
            field.Set(score, wanted);
            Assert.True(field.Get(score) == wanted, field.Name);
        }
    }

    [Fact]
    public void A_release_rule_survives_the_form_and_an_empty_one_is_not_stored()
    {
        var rule = new PartnerRuleView("Person", PartnerRuleScope.BadFactionMembers, true);
        var states = PartnerRuleState.From([rule]);

        Assert.Equal(PartnerTabCatalog.All.Count, states.Count);
        Assert.Equal(new[] { rule }, PartnerRuleState.Views(states));
        states["Person"].Scope = null;
        Assert.Empty(PartnerRuleState.Views(states));
    }

    [Fact]
    public void Only_factions_and_people_can_be_released_by_hostility()
    {
        Assert.Contains(PartnerRuleScope.BadFactions, PartnerRuleState.ScopesFor("Faction"));
        Assert.Contains(PartnerRuleScope.BadFactionMembers, PartnerRuleState.ScopesFor("Person"));
        Assert.Equal(new[] { PartnerRuleScope.All }, PartnerRuleState.ScopesFor("Operation"));
    }

    [Fact]
    public void A_public_text_says_when_it_went_out_or_was_worked_on()
    {
        var day = new DateTime(2026, 12, 28, 11, 0, 0, DateTimeKind.Utc);

        Assert.Equal($"veröffentlicht {day.ToLocalTime():dd.MM.yyyy HH:mm} von Falke", DraftWords.When(day, "Falke", null));
        Assert.Equal($"bearbeitet {day.ToLocalTime():dd.MM.yyyy HH:mm}", DraftWords.When(null, "Falke", day));
        Assert.Null(DraftWords.When(null, null, null));
    }
}
