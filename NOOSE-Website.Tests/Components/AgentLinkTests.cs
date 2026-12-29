using System.Runtime.CompilerServices;
using System.Security.Claims;
using System.Text.RegularExpressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using NOOSE_Website.Components.Common.Nr;
using NOOSE_Website.Components.Pages.Recruiting.Shared;
using NOOSE_Website.Data.Entities.Recruiting;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Public;
using NOOSE_Website.Models.Recruiting;
using NOOSE_Website.Models.Scenes;

namespace NOOSE_Website.Tests.Components;

/// <summary>Where the name of an agent becomes a link, and where it must not.</summary>
public sealed class AgentLinkTests
{
    private static readonly ClaimsPrincipal Agent = ClaimsPrincipalBuilder.Agent("me").WithRank(Rank.SpecialAgent).Build();
    private static readonly ClaimsPrincipal Partner = ClaimsPrincipalBuilder.Agent("me").AsPartner(PartnerAgency.LSPD, PartnerRank.Chief).Build();

    private static readonly NamedAgent Falke = new("agent-falke", "Falke");

    private static BunitContext Context()
    {
        var context = new BunitContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        return context;
    }

    private static Task<AuthenticationState> State(ClaimsPrincipal user) => Task.FromResult(new AuthenticationState(user));

    private static IRenderedComponent<Entry> Line(BunitContext context, EntryView item, ClaimsPrincipal user,
        Action<ComponentParameterCollectionBuilder<Entry>>? more = null)
        => context.Render<Entry>(p =>
        {
            p.Add(e => e.Item, item).AddCascadingValue(State(user));
            more?.Invoke(p);
        });

    [Fact]
    public async Task A_name_is_a_link_for_an_agent_and_text_for_everyone_else()
    {
        await using var context = Context();

        var link = context.Render<AgentLink>(p => p.Add(a => a.Id, "agent-falke").Add(a => a.Name, "Falke").AddCascadingValue(State(Agent)));
        Assert.Equal(("/personal/agent-falke", "Falke"), (link.Find("a").GetAttribute("href"), link.Find("a").TextContent));

        foreach (var reader in new[] { Partner, ClaimsPrincipalBuilder.Anonymous() })
        {
            var text = context.Render<AgentLink>(p => p.Add(a => a.Id, "agent-falke").Add(a => a.Name, "Falke").AddCascadingValue(State(reader)));
            Assert.Equal("Falke", text.Markup.Trim());
        }
        // print views and public pages have no viewer
        Assert.Equal("Falke", context.Render<AgentLink>(p => p.Add(a => a.Id, "agent-falke").Add(a => a.Name, "Falke")).Markup.Trim());
        Assert.Equal("Falke", context.Render<AgentLink>(p => p.Add(a => a.Name, "Falke").AddCascadingValue(State(Agent))).Markup.Trim());
    }

    [Fact]
    public async Task Names_in_a_sentence_keep_their_commas()
    {
        await using var context = Context();

        var sentence = context.Render<AgentText>(p => p.Add(a => a.Text, "Von Falke, dann Wolf.")
            .Add(a => a.Agents, new List<NamedAgent> { Falke, new("a2", "Wolf") }).AddCascadingValue(State(Agent)));

        Assert.Equal("Von <a class=\"agent\" href=\"/personal/agent-falke\">Falke</a>, dann <a class=\"agent\" href=\"/personal/a2\">Wolf</a>.", sentence.Markup.Trim());
    }

    [Fact]
    public async Task A_case_number_in_a_sentence_stays_whole()
    {
        await using var context = Context();

        var sentence = context.Render<AgentText>(p => p.Add(a => a.Text, "Siehe FIB-P-2026-0001, offen."));

        Assert.Equal("Siehe <span class=\"nummer\">FIB-P-2026-0001</span>, offen.", sentence.Markup.Trim());
    }

    [Fact]
    public async Task A_fact_names_its_agents_as_links()
    {
        await using var context = Context();
        List<FactView> facts = [new("Status", "Aktiv"), FactView.Of("Leitung", [Falke, new("a2", "Wolf")])];

        var grid = context.Render<FactGrid>(p => p.Add(f => f.Facts, facts).AddCascadingValue(State(Agent)));
        Assert.Equal(["/personal/agent-falke", "/personal/a2"], grid.FindAll("dd a").Select(a => a.GetAttribute("href")));

        var plain = context.Render<FactGrid>(p => p.Add(f => f.Facts, facts).AddCascadingValue(State(Partner)));
        Assert.Empty(plain.FindAll("a"));
        Assert.DoesNotContain("agent-falke", plain.Markup, StringComparison.Ordinal);
        Assert.Equal("Falke, Wolf", plain.FindAll("dd")[1].TextContent.Trim());
    }

    [Fact]
    public async Task A_line_never_holds_a_link_inside_a_link_or_a_button()
    {
        await using var context = Context();
        var named = new EntryView("Notiz", "26.12.", "von Falke") { Agents = [Falke] };

        var text = Line(context, named, Agent);
        Assert.Equal("/personal/agent-falke", text.Find("div.eintrag a.agent").GetAttribute("href"));

        var preview = new PreviewView("Notiz", null, [], "von Falke");
        var record = Line(context, named with { Href = "/personen/p1" }, Agent, p => p.Add(e => e.Preview, preview));
        Assert.Equal("/personen/p1", Assert.Single(record.FindAll("a")).GetAttribute("href"));
        Assert.Contains("/personal/agent-falke", record.Find("a").GetAttribute("data-vorschau"), StringComparison.Ordinal);

        var button = Line(context, named, Agent, p => p.Add(e => e.OnPick, () => { }));
        Assert.Empty(button.FindAll("a"));
        Assert.Single(button.FindAll("button.eintrag"));

        // once unfolded the name leads on from below
        var open = Line(context, named, Agent, p => p.Add(e => e.OnPick, () => { }).Add(e => e.Expanded, true));
        Assert.Empty(open.FindAll("button a"));
        Assert.Equal("/personal/agent-falke", open.Find(".unter a.agent").GetAttribute("href"));

        var partner = Line(context, named with { Href = "/personen/p1" }, Partner, p => p.Add(e => e.Preview, preview));
        Assert.DoesNotContain("agent-falke", partner.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_line_about_one_agent_leads_to_the_file_as_a_whole()
    {
        await using var context = Context();
        var person = new EntryView("Falke", "Ermittlungsleitung") { Agents = [Falke] };

        Assert.Equal("/personal/agent-falke", Assert.Single(Line(context, person, Agent).FindAll("a")).GetAttribute("href"));
        var partner = Line(context, person, Partner);
        Assert.Empty(partner.FindAll("a"));
        Assert.DoesNotContain("agent-falke", partner.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_sentence_of_an_overview_names_its_agent_as_a_link()
    {
        await using var context = Context();
        IRenderedComponent<RecordOverview> Overview(ClaimsPrincipal user) => context.Render<RecordOverview>(p => p.Add(o => o.Name, "Schutzweste")
            .Add(o => o.Summary, "500 $ f\u00fcr Falke, genehmigt.").Add(o => o.Named, new List<NamedAgent> { Falke })
            .Add(o => o.Facts, new List<FactView> { FactView.Agent("Beantragt von", "agent-falke", "Falke") })
            .Add(o => o.Scene, Scenes.Figure("schrift"))
            .Add(o => o.Topics, new List<OverviewTopic>
            {
                new("stand", "Eckdaten", OverviewTopics.Lines([FactView.Agent("Bearbeiter", "agent-falke", "Falke")]).ToList(), string.Empty, Scenes.Figure("schrift")),
            })
            .Add(o => o.Loaded, true).AddCascadingValue(State(user)));

        var agent = Overview(Agent);
        Assert.Equal("/personal/agent-falke", agent.Find(".kern a").GetAttribute("href"));
        Assert.Equal("/personal/agent-falke", agent.Find(".fakten a").GetAttribute("href"));
        Assert.Equal("/personal/agent-falke", agent.Find("#sicht a").GetAttribute("href"));
        Assert.DoesNotContain("agent-falke", Overview(Partner).Markup, StringComparison.Ordinal);
    }

    [Fact]
    public void Whoever_reads_the_house_as_author_gets_no_id()
    {
        var intern = new BewerbungMessage { Audience = BewerbungMessageAudience.Intern, AuthorName = "Falke", CreatedById = "agent-falke", Text = "x" };
        var outside = new BewerbungMessage { Audience = BewerbungMessageAudience.Bewerber, AuthorName = "Falke", CreatedById = "agent-falke", Text = "x" };
        var applicant = new BewerbungMessage { Audience = BewerbungMessageAudience.Bewerber, AuthorIsApplicant = true, CreatedById = "applicant", Text = "x" };

        Assert.Equal("agent-falke", BewerbungMessagePanel.AuthorId(intern, applicantView: false));
        Assert.Null(BewerbungMessagePanel.AuthorId(intern, applicantView: true));
        Assert.Null(BewerbungMessagePanel.AuthorId(outside, applicantView: false));
        Assert.Null(BewerbungMessagePanel.AuthorId(outside, applicantView: true));
        Assert.Null(BewerbungMessagePanel.AuthorId(applicant, applicantView: false));
    }

    // a tip answers as "FIB", a blind correction has no name: there is no field that could carry an id
    [Theory]
    [InlineData(typeof(CitizenTipRow))]
    [InlineData(typeof(CitizenTipDetail))]
    [InlineData(typeof(CitizenTipMessage))]
    [InlineData(typeof(TipMessageRow))]
    [InlineData(typeof(BlindSubmission))]
    public void Anonymous_rows_have_no_room_for_an_agent(Type row)
        => Assert.DoesNotContain(row.GetProperties(), p => p.PropertyType == typeof(NamedAgent)
            || p.PropertyType == typeof(IReadOnlyList<NamedAgent>)
            || p.Name is "AgentId" or "AuthorId" or "HandlerId" or "CreatedById" or "CitizenId" or "ApplicantId");

    // labels whose value is an agent; a level carries a number instead, a table column a cell that links itself
    private static readonly Regex Named = new(
        "new(?: FactView)?\\(\"(?:Leitung|Ermittlungsleitung|Vorgangsleitung|Aktenf\u00fchrung|F\u00fchrung|Bearbeiter|Bearbeitung|Beantragt von|Angefordert von|Gebucht von|Beobachtet von|Geschrieben von|Pate|Agent)\",(?! ?(?:\\d|\\w+Cell\\b))(?<rest>.*)$",
        RegexOptions.Compiled | RegexOptions.Multiline);

    [Fact]
    public void No_fact_names_an_agent_without_the_way_to_the_file()
    {
        var root = Project();
        var bare = Directory.EnumerateFiles(root, "*.*", SearchOption.AllDirectories)
            .Where(f => (f.EndsWith(".cs", StringComparison.Ordinal) || f.EndsWith(".razor", StringComparison.Ordinal))
                && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !f.Contains("Print", StringComparison.Ordinal))
            .SelectMany(f => Named.Matches(File.ReadAllText(f))
                .Where(m => !m.Groups["rest"].Value.Contains("Agents =", StringComparison.Ordinal))
                .Select(m => $"{Path.GetFileName(f)}: {m.Value.Trim()}"))
            .ToList();

        Assert.Empty(bare);
    }

    private static string Project([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website"));
}
