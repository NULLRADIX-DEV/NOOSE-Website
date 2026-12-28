using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace NOOSE_Website.Tests.Components;

/// <summary>The rebuilt sections of the person record are their own components and keep their checks.</summary>
public sealed class PersonSectionPagesScanTests
{
    private static string Components([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website", "Components"));

    private static string Source(params string[] parts)
        => File.ReadAllText(Path.Combine([Components(), .. parts])).ReplaceLineEndings("\n");

    private static string Section(string name) => Source("People", "Nr", $"{name}.razor");

    [Theory]
    [InlineData("steckbrief", "PersonDetailsSection")]
    [InlineData("aussehen", "PersonLookSection")]
    [InlineData("fotos", "PersonPhotosSection")]
    [InlineData("zusatzfelder", "PersonFieldsSection")]
    [InlineData("gefaehrdung", "PersonHazardSection")]
    [InlineData("einstufung", "PersonClassificationSection")]
    [InlineData("oeffentlich", "PersonWantedSection")]
    [InlineData("sachfahndung", "PersonItemWantedSection")]
    [InlineData("doks", "PersonDocsSection")]
    [InlineData("verknuepfungen", "PersonLinksSection")]
    [InlineData("zugehoerigkeit", "PersonAffiliationsSection")]
    [InlineData("entfuehrungen", "AbductionsPanel")]
    [InlineData("hinweisgeber", "PersonTipsSection")]
    [InlineData("orte", "PersonPlacesSection")]
    [InlineData("ueberwachung", "PersonObservationsSection")]
    [InlineData("drogenrouten", "PersonRoutesSection")]
    [InlineData("historie", "TimelinePanel")]
    [InlineData("ermittlungen", "PersonInvestigationsSection")]
    [InlineData("kommentare", "CommentPanel")]
    [InlineData("wiedervorlagen", "FollowupPanel")]
    [InlineData("asservate", "EvidenceOwnerPanel")]
    [InlineData("quellen", "SourcesPanel")]
    [InlineData("anordnungen", "WarrantsPanel")]
    [InlineData("ki-kurzbrief", "KiBriefPanel")]
    public void A_section_has_its_own_component(string slug, string component)
        => Assert.Matches($@"case ""{slug}"":\s*<{component} ", Source("People", "Nr", "PersonSectionView.razor"));

    [Theory]
    [InlineData("PersonDetailsSection", "MayInline", "Angabe hinzufügen")]
    [InlineData("PersonPhotosSection", "_mayWrite", "Fotos hochladen")]
    [InlineData("PersonDocsSection", "_mayWrite", "Neues Dok")]
    [InlineData("PersonDocsSection", "_mayWrite", ">Bearbeiten<")]
    [InlineData("PersonDocsSection", "_mayWrite", ">Löschen<")]
    [InlineData("PersonWantedFlag", "_mayWrite", "Zur Fahndung ausschreiben")]
    [InlineData("PersonPublicNotice", "_mayWrite", "Ausschreibung anlegen")]
    [InlineData("PersonItemWantedSection", "_mayWrite", "Ausschreibung anlegen")]
    [InlineData("PersonLinksSection", "_mayWrite", "Beziehung hinzufügen")]
    [InlineData("PersonAffiliationsSection", "_mayWrite", "Gruppe hinzufügen")]
    [InlineData("PersonPlacesSection", "MayInline", "Ort hinzufügen")]
    [InlineData("PersonObservationsSection", "_mayWrite", "Überwachung eintragen")]
    public void An_action_stands_behind_its_check(string component, string check, string action)
    {
        var text = Section(component);
        var at = text.IndexOf(action, StringComparison.Ordinal);
        Assert.True(at >= 0, $"{action} missing");

        // the nearest condition above names the check
        var conditions = Regex.Matches(text[..at], @"if \((?<test>[^\n]*)\)\n");
        Assert.Contains(conditions, c => c.Groups["test"].Value.Contains(check, StringComparison.Ordinal));
    }

    [Fact]
    public void The_dok_page_reads_through_the_service_with_the_viewers_scope()
    {
        var text = Section("PersonDocsSection");

        Assert.Contains("DocService.GetForPersonAsync(Person.Id, ViewerScope.From(User))", text, StringComparison.Ordinal);
        Assert.Contains("PersonDocPage.Find(_docs, Person.Id, DokId)", text, StringComparison.Ordinal);
    }

    // panels other records use too keep their old form beside the section one
    [Theory]
    [InlineData("Common/Shared/CommentPanel", "_mayWrite", "Notiz schreiben")]
    [InlineData("Common/Shared/SourcesPanel", "_mayWrite", "Quelle hinzufügen")]
    [InlineData("Common/Shared/FollowupPanel", "MayPlan", "Erinnerung anlegen")]
    [InlineData("Common/Shared/TimelinePanel", "User.MayWrite()", "Eintrag schreiben")]
    [InlineData("Common/Shared/KiBriefPanel", "_canGenerate", "Kurzbrief erstellen")]
    public void A_shared_panel_offers_writing_only_behind_its_check(string panel, string check, string action)
    {
        var text = Source($"{panel}.razor".Split('/'));
        var section = text[text.IndexOf("@if (Section is { } link)", StringComparison.Ordinal)..];
        var at = section.IndexOf(action, StringComparison.Ordinal);
        Assert.True(at >= 0, $"{action} missing");

        var conditions = Regex.Matches(section[..at], @"if \((?<test>[^\n]*)\)\n");
        Assert.Contains(conditions, c => c.Groups["test"].Value.Contains(check, StringComparison.Ordinal));
    }

    // only record pages use it, so it has the section form alone
    [Fact]
    public void The_warrant_section_offers_requesting_only_behind_its_check()
        => Assert.Matches(@"@if \(_mayRequest\)\s*\{\s*<div class=""taten""><a class=""knopf"" href=""@RequestHref"">Anordnung beantragen</a>",
            Source("Pages", "Warrants", "Shared", "WarrantsPanel.razor"));

    [Fact]
    public void Tips_are_read_through_the_call_that_leaves_anonymity_out()
        => Assert.Contains("Tips.GetForLinkedPersonAsync(PersonId, User)", Section("PersonTipsSection"), StringComparison.Ordinal);

    [Fact]
    public void No_section_still_shows_an_old_panel()
        => Assert.DoesNotContain("bisher", Source("People", "Nr", "PersonSectionView.razor"), StringComparison.Ordinal);

    [Fact]
    public void Deleting_a_photo_still_asks_first()
        => Assert.Matches(@"ConfirmDialog\.ShowAsync\(DialogService, ""Foto löschen\?""[\s\S]*?PhotoRemoveAsync",
            Section("PersonPhotosSection"));
}
