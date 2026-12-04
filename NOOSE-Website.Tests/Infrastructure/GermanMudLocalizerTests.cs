using System.Collections;
using System.Globalization;
using System.Resources;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using NOOSE_Website.Infrastructure;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>MudBlazor labels: all German, placeholders intact.</summary>
public partial class GermanMudLocalizerTests
{
    [Fact]
    public void Every_MudBlazor_key_has_a_German_text()
    {
        var missing = EnglishTexts().Keys.Where(k => !GermanMudLocalizer.Texts.ContainsKey(k)).Order(StringComparer.Ordinal).ToList();

        Assert.True(missing.Count == 0, "Ohne deutschen Text: " + string.Join(", ", missing));
    }

    [Fact]
    public void No_German_text_names_a_key_MudBlazor_no_longer_has()
    {
        var english = EnglishTexts();
        var stale = GermanMudLocalizer.Texts.Keys.Where(k => !english.ContainsKey(k)).Order(StringComparer.Ordinal).ToList();

        Assert.True(stale.Count == 0, "Kein solcher Schlüssel in MudBlazor: " + string.Join(", ", stale));
    }

    [Fact]
    public void German_texts_keep_the_placeholders()
    {
        var english = EnglishTexts();
        var broken = GermanMudLocalizer.Texts
            .Where(t => english.TryGetValue(t.Key, out var en) && Placeholders(en) != Placeholders(t.Value))
            .Select(t => t.Key)
            .ToList();

        Assert.True(broken.Count == 0, "Platzhalter weichen ab: " + string.Join(", ", broken));
    }

    [Fact]
    public void Arguments_are_filled_in()
    {
        var text = new GermanMudLocalizer()["MudDataGridPager_InfoFormat", 1, 10, 42];

        Assert.Equal("1–10 von 42", text.Value);
        Assert.False(text.ResourceNotFound);
    }

    [Fact]
    public void An_unknown_key_reports_not_found()
    {
        Assert.True(new GermanMudLocalizer()["Gibt_es_nicht"].ResourceNotFound);
    }

    [Fact]
    public void Table_pagers_go_through_the_German_wrapper()
    {
        // parameters, not keys
        var offenders = Directory.EnumerateFiles(ComponentsRoot(), "*.razor", SearchOption.AllDirectories)
            .Where(f => Path.GetFileName(f) != "TablePager.razor")
            .Where(f => File.ReadAllText(f).Contains("<MudTablePager", StringComparison.Ordinal))
            .Select(Path.GetFileName)
            .ToList();

        Assert.True(offenders.Count == 0, "<TablePager /> statt <MudTablePager>: " + string.Join(", ", offenders));
    }

    private static Dictionary<string, string> EnglishTexts()
    {
        var manager = new ResourceManager("MudBlazor.Resources.LanguageResource", typeof(MudBlazor.MudButton).Assembly);
        var set = manager.GetResourceSet(CultureInfo.InvariantCulture, createIfNotExists: true, tryParents: true)!;
        return set.Cast<DictionaryEntry>().ToDictionary(e => (string)e.Key, e => (string)e.Value!, StringComparer.Ordinal);
    }

    private static string Placeholders(string text)
        => string.Join(",", Placeholder().Matches(text).Select(m => m.Value).Order(StringComparer.Ordinal));

    [GeneratedRegex(@"\{\d+\}")]
    private static partial Regex Placeholder();

    private static string ComponentsRoot([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website", "Components"));
}
