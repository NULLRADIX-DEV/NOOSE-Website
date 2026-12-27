using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MudBlazor.Services;
using NOOSE_Website.Components.Common.Nr;
using NOOSE_Website.Data.Entities.Recruiting;
using NOOSE_Website.Models.Abductions;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Lists;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.People;
using NOOSE_Website.Models.Recruiting;

namespace NOOSE_Website.Tests.Components;

/// <summary>Details the rebuilt pages keep, and what they say to those who do not see them.</summary>
public sealed class RecordDetailsTests
{
    private static string Source(string path, [CallerFilePath] string here = "")
        => File.ReadAllText(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website", path));

    private static BunitContext Context()
    {
        var context = new BunitContext();
        context.Services.AddMudServices();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        return context;
    }

    private static string Flat(string text) => Regex.Replace(text, @"\s+", " ").Trim();

    private static CompromisedRecord Compromise(string abduction, string number)
        => new("c" + abduction, abduction, number, "Person", "p1", "Milo Varga", null, default, null, DateTime.UtcNow);

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public async Task Every_compromising_abduction_is_named_and_leads_to_its_file(bool linked, int links)
    {
        await using var context = Context();
        IReadOnlyList<CompromisedRecord> sources = [Compromise("a", "ENT-1"), Compromise("b", "ENT-2")];

        var notice = context.Render<CompromisedNotice>(p => p.Add(n => n.Sources, sources).Add(n => n.Linked, linked));

        Assert.Equal("Kompromittiert durch ENT-1, ENT-2", Flat(notice.Find("p").TextContent));
        Assert.Equal(links, notice.FindAll("a[href='/entfuehrungen/a']").Count);
        Assert.Equal(links, notice.FindAll("a[href='/entfuehrungen/b']").Count);
    }

    [Fact]
    public async Task A_pressing_line_says_so()
    {
        await using var context = Context();
        IReadOnlyList<UrgentView> items = [new("Frist", "heute", null, true), new("Notiz", "offen", null, false)];

        var list = context.Render<UrgentList>(p => p.Add(u => u.Items, items));

        Assert.Equal(["Dringend Frist", "Notiz"], list.FindAll(".t").Select(t => Flat(t.TextContent)).ToArray());
    }

    [Fact]
    public async Task The_search_in_a_record_says_how_many_it_found()
    {
        await using var context = Context();
        var section = new SectionLink("orte", "Orte", "Orte", "Wo?", "/personen/p1?tab=orte");
        Func<IReadOnlyList<SectionEntries>> sections = () =>
            [new SectionEntries(section, [new EntryView("Hafen"), new EntryView("Hafenbar"), new EntryView("Dach")])];

        var search = context.Render<RecordSearchView>(p => p.Add(s => s.Heading, "Alles zu Milo").Add(s => s.Sections, sections));
        Assert.Empty(search.Find("[role=status]").TextContent.Trim());

        search.Find("input").Input("hafen");

        search.WaitForAssertion(() => Assert.Equal("2 Treffer", search.Find("[role=status]").TextContent));
    }

    private sealed class Sheet : ComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<FormSheet>(0);
            builder.AddAttribute(1, nameof(FormSheet.Title), "Neue Notiz");
            builder.AddAttribute(2, nameof(FormSheet.Verb), "Speichern");
            builder.AddAttribute(3, nameof(FormSheet.Save), (Func<Task<bool>>)(() => Task.FromResult(true)));
            builder.AddAttribute(4, nameof(FormSheet.ChildContent), (RenderFragment)(_ => { }));
            builder.CloseComponent();
        }
    }

    [Fact]
    public async Task A_sheet_is_named_by_its_heading()
    {
        await using var context = Context();
        var provider = context.Render<MudDialogProvider>();
        var dialogs = context.Services.GetRequiredService<IDialogService>();

        await provider.InvokeAsync(() => dialogs.ShowAsync<Sheet>((string?)null, FormSheet.Options));

        provider.WaitForAssertion(() =>
        {
            var heading = provider.Find("h2");
            Assert.False(string.IsNullOrEmpty(heading.Id));
            Assert.Equal(heading.Id, provider.Find("[role=dialog]").GetAttribute("aria-labelledby"));
        });
    }

    [Theory]
    [InlineData("Components/Pages/Operations/Shared/OperationEvidenceDialog.razor")]
    [InlineData("Components/Pages/Recruiting/Shared/TestQuestionDialog.razor")]
    [InlineData("Components/Pages/People/Shared/ObservationDetailDialog.razor")]
    public void Own_sheets_are_named_the_same_way(string path)
    {
        var source = Source(path);

        Assert.Contains("AriaLabelledBy=\"@_headingId\"", source, StringComparison.Ordinal);
        Assert.Contains("<h2 id=\"@_headingId\">", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Each_stage_of_the_filter_knows_its_applications()
    {
        List<Bewerbung> all =
        [
            new() { Id = "1", Status = BewerbungStatus.Eingereicht },
            new() { Id = "2", Status = BewerbungStatus.Abgelehnt },
        ];

        var counts = ApplicationListRules.StageCounts(all, _ => null, DateTime.UtcNow);

        Assert.Equal(2, counts[ApplicationListTab.Alle]);
        Assert.Equal(2, counts.Where(c => c.Key != ApplicationListTab.Alle).Sum(c => c.Value));
    }

    [Fact]
    public void An_affiliation_starts_with_its_case_number()
    {
        var entry = Assert.Single(PersonEntries.Affiliations(
            [new PersonAffiliation("PersonGroup", "m1", "g1", "Vagos", "PG-7", "Fahrer", true, DateTime.UtcNow, null)]));

        Assert.Equal("PG-7, Leitung, Fahrer", entry.Sub);
    }

    [Fact]
    public void The_phone_menu_counts_closed_areas_like_the_header()
    {
        var tree = Source("Components/Layout/Shell/ShellMenuTree.razor");

        Assert.Contains("@Label(NavAreaCatalog.Name(area), Sum(entries))", tree, StringComparison.Ordinal);
        Assert.Contains("@Label(\"Hilfe und Nachschlagen\", Sum(help))", tree, StringComparison.Ordinal);
        Assert.Contains("details[name=\"bereich\"][open] > summary b { display: none; }", Source("wwwroot/nr/nullradix.css"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void An_alarm_says_who_stays_away()
        => Assert.Contains("new(\"Kommen nicht\", $\"{s.NotComing}\")",
            Source("Components/Pages/Operations/EmergencyAlarmDetail.razor"), StringComparison.Ordinal);

    [Fact]
    public void An_unread_notice_says_so_in_both_bells()
    {
        var bell = Source("Components/Layout/NotificationBell.razor");

        Assert.Contains("class=\"visually-hidden\">Ungelesen </span>", bell, StringComparison.Ordinal);
        Assert.Contains("class=\"noose-sr-only\">Ungelesen</span>", bell, StringComparison.Ordinal);
    }
}
