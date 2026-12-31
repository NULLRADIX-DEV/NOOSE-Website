using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Endpoints;
using Microsoft.AspNetCore.Http;
using NOOSE_Website.Components.Layout;
using NOOSE_Website.Components.Pages;
using NOOSE_Website.Components.Pages.Public;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>Visitor files are a small set, say nothing internal and cover the public pages.</summary>
public sealed class VisitorStyleScanTests
{
    private static readonly string[] InsideWords =
    [
        "asservat", "kammer", "informant", "vernehm", "ermittlung", "verschluss", "einstufung", "freigabe", "personalakte", "kasse",
        "taskforce", "evidence", "classified", "clearance", "informer", "interrogat", "tatort", "codename", "leitung-bilder", "marken.js",
        "analyse", "fibi", "netz.js",
    ];

    private static string Web([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website"));

    private static string Asset(string name) => File.ReadAllText(Path.Combine(Web(), "wwwroot", name.Replace('/', Path.DirectorySeparatorChar)));

    private static string Script(string name) => Asset(name);

    /// <summary>(at-rule, selector, body) of a sheet, white space normalised.</summary>
    private static HashSet<(string, string, string)> Rules(string css, string context = "")
    {
        var found = new HashSet<(string, string, string)>();
        css = Regex.Replace(css, @"/\*.*?\*/", "", RegexOptions.Singleline);
        for (var at = 0; css.IndexOf('{', at) is var open and >= 0;)
        {
            var (depth, end) = (1, open + 1);
            while (depth > 0)
            {
                depth += css[end] switch { '{' => 1, '}' => -1, _ => 0 };
                end++;
            }
            var head = Flat(css[at..open]);
            var body = css[(open + 1)..(end - 1)];
            if (head.StartsWith("@media", StringComparison.Ordinal) || head.StartsWith("@supports", StringComparison.Ordinal))
            {
                found.UnionWith(Rules(body, head));
            }
            else
            {
                found.UnionWith(Split(head).Select(s => (context, s, Flat(body))));
            }
            at = end;
        }
        return found;
    }

    private static string Flat(string text) => Regex.Replace(text, @"\s+", " ").Trim();

    private static IEnumerable<string> Split(string selectors)
    {
        var (depth, last) = (0, 0);
        for (var i = 0; i < selectors.Length; i++)
        {
            depth += selectors[i] switch { '(' or '[' => 1, ')' or ']' => -1, _ => 0 };
            if (selectors[i] == ',' && depth == 0)
            {
                yield return selectors[last..i].Trim();
                last = i + 1;
            }
        }
        yield return selectors[last..].Trim();
    }

    [Fact]
    public void The_small_sheet_holds_only_rules_of_the_shared_ones()
    {
        var sources = Rules(Asset("nr/nullradix.css"));
        sources.UnionWith(Rules(Asset("nr/weitere.css")));
        sources.UnionWith(Rules(Asset("app.css")));
        sources.UnionWith(Rules(File.ReadAllText(Path.Combine(Web(), "Components", "Layout", "ReconnectModal.razor.css"))));

        var strangers = Rules(Asset("nr/amt-grund.css")).Except(sources).Select(r => $"{r.Item1} {r.Item2}").ToList();

        Assert.True(strangers.Count == 0, "run scripts/amt-grund.py: " + string.Join("; ", strangers.Take(10)));
    }

    [Fact]
    public void The_small_sheet_prints_dark_on_white()
    {
        var print = Rules(Asset("nr/amt-grund.css")).Where(r => r.Item1 == "@media print").ToList();

        Assert.Contains(print, r => r.Item2 == ":where(.nr) .kopf" && r.Item3.Contains("display: none", StringComparison.Ordinal));
        Assert.Contains(print, r => r.Item2 == "html:has(.nr)" && r.Item3.Contains("--near: black", StringComparison.Ordinal)
            && r.Item3.Contains("background: white", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(":where(.nr) dd .alarm")]
    [InlineData(":where(.nr) .m.alarm")]
    [InlineData(":where(.nr) .nummer")]
    public void A_pill_and_a_case_number_stay_whole_for_visitors_too(string selector)
        => Assert.Contains(("", selector, "white-space: nowrap;"), Rules(Asset("nr/amt-grund.css")));

    [Theory]
    [InlineData("nr/amt-grund.css")]
    [InlineData("nr/amt.css")]
    [InlineData("nr/huelle.js")]
    [InlineData("nr/film.js")]
    public void Nothing_a_visitor_loads_names_the_inside(string name)
        => Assert.DoesNotContain(InsideWords, word => Asset(name).Contains(word, StringComparison.OrdinalIgnoreCase));

    [Fact]
    public void The_scripts_import_only_what_visitors_may_load()
    {
        foreach (var name in VisitorLook.Modules)
        {
            var script = Script(name);
            Assert.DoesNotContain(InsideWords, word => script.Contains(word, StringComparison.OrdinalIgnoreCase));
            foreach (Match import in Regex.Matches(script, @"from '\./(?<file>[\w-]+\.js)'"))
            {
                Assert.Contains($"nr/{import.Groups["file"].Value}", VisitorLook.Modules);
            }
        }
    }

    [Fact]
    public void Every_class_of_the_public_pages_is_in_the_small_set()
    {
        var css = Asset("nr/amt-grund.css") + Asset("nr/amt.css");
        var folders = Directory.GetFiles(Path.Combine(Web(), "Components", "Pages", "Public"), "*.razor", SearchOption.AllDirectories)
            .Where(f => Path.GetFileName(f) != "WantedPoster.razor")
            .Concat(Directory.GetFiles(Path.Combine(Web(), "Components", "Account", "Pages"), "*.razor"))
            .Append(Path.Combine(Web(), "Components", "Layout", "Shell", "PublicFrame.razor"));

        var missing = folders
            .SelectMany(f => Regex.Matches(File.ReadAllText(f), "class=\"(?<names>[a-z][a-z -]*)\"")
                .SelectMany(m => m.Groups["names"].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                .Select(name => (File: Path.GetFileName(f), Name: name)))
            .Where(c => c.Name is not ("eintraege" or "datei" or "seite"))
            .Where(c => !Regex.IsMatch(css, $@"\.{Regex.Escape(c.Name)}(?![\w-])"))
            .Select(c => $"{c.File}: {c.Name}")
            .Distinct()
            .ToList();

        Assert.Empty(missing);
    }

    [Theory]
    // circuits lead on
    [InlineData(typeof(TipForm), AgentStatus.Civilian, false)]
    [InlineData(typeof(TipForm), null, true)]
    [InlineData(typeof(Landing), AgentStatus.Civilian, true)]
    [InlineData(typeof(Landing), AgentStatus.Active, false)]
    public void The_small_set_goes_only_to_who_stays_outside(Type page, AgentStatus? status, bool small)
    {
        var http = new DefaultHttpContext();
        http.SetEndpoint(new Endpoint(null, new EndpointMetadataCollection([new ComponentTypeMetadata(page), .. page.GetCustomAttributes(inherit: false)]), page.Name));
        var user = status is { } signedIn ? ClaimsPrincipalBuilder.Agent("c1").WithStatus(signedIn).Build() : ClaimsPrincipalBuilder.Anonymous();

        Assert.Equal(small, VisitorLook.Applies(http, user));
    }

    [Fact]
    public void Only_the_public_site_names_an_outage()
        => Assert.Equal(["PublicSiteLayout.razor"], Directory.GetFiles(Path.Combine(Web(), "Components"), "*.razor", SearchOption.AllDirectories)
            .Where(file => File.ReadAllText(file).Contains("ShowsOutage=\"true\"", StringComparison.Ordinal)).Select(file => Path.GetFileName(file)));

    [Fact]
    public void The_own_areas_draw_with_the_public_script()
    {
        Assert.True(VisitorLook.IsOwnArea(typeof(NOOSE_Website.Components.Pages.Portal.BuergerPortal)));
        Assert.True(VisitorLook.IsOwnArea(typeof(NOOSE_Website.Components.Pages.Portal.MeineBewerbung)));
        Assert.False(VisitorLook.IsOwnArea(typeof(NOOSE_Website.Components.Pages.Portal.RewardReceipt)));
    }

    [Fact]
    public void Every_public_page_and_no_other_gets_the_small_set()
    {
        var pages = typeof(VisitorLook).Assembly.GetTypes().Where(t => t.IsDefined(typeof(RouteAttribute), inherit: false)).ToList();
        var publicPages = pages.Where(t => t.Namespace is "NOOSE_Website.Components.Pages.Public" or "NOOSE_Website.Components.Account.Pages" && t.Name != "WantedPoster").ToList();

        Assert.True(publicPages.Count > 20, $"only {publicPages.Count} pages found");
        Assert.All(publicPages, page => Assert.True(VisitorLook.IsPublicPage(page), page.Name));
        Assert.Equal(
            publicPages.Concat([typeof(NotFound), typeof(Error), typeof(UnmatchedRoute)]).Select(t => t.FullName).Order(),
            pages.Where(VisitorLook.IsPublicPage).Select(t => t.FullName).Order());
        Assert.False(VisitorLook.IsPublicPage(typeof(NOOSE_Website.Components.Pages.Public.WantedPoster)));
        Assert.Equal(typeof(PublicSiteLayout), ((LayoutAttribute)Attribute.GetCustomAttribute(typeof(NOOSE_Website.Components.Pages.Public.Landing), typeof(LayoutAttribute))!).LayoutType);
    }
}
