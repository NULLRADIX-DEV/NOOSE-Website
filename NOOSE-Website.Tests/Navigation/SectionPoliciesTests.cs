using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Components;
using NOOSE_Website.Authorization;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Personnel;
using NOOSE_Website.Models.Tests;
using NOOSE_Website.Models.WantedDesk;
using NOOSE_Website.Navigation;
using NOOSE_Website.Services;

namespace NOOSE_Website.Tests.Navigation;

/// <summary>Every section a page guards with an AuthorizeView is in the policy map.</summary>
public sealed class SectionPoliciesTests
{
    private static readonly Regex Wrapper = new(@"<AuthorizeView\b[^>]*?\bPolicy=""@Policies\.(\w+)""[^>]*>", RegexOptions.Compiled);
    private static readonly Regex Section = new(@"<RecordSection\b[^>]*?\bSlug=""([^""@]+)""", RegexOptions.Compiled);
    private static readonly Regex PageDirective = new(@"^@page ""([^""]+)""", RegexOptions.Compiled | RegexOptions.Multiline);
    private static readonly Regex Parameter = new(@"\{[^}]+\}", RegexOptions.Compiled);
    private static readonly Regex RouteArm = new("\"([A-Z][A-Za-z]+)\"(?= (?:=>|or ))", RegexOptions.Compiled);

    private static string SourceRoot([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website"));

    private static IEnumerable<string> PageFiles() => Directory
        .EnumerateFiles(Path.Combine(SourceRoot(), "Components"), "*.razor", SearchOption.AllDirectories);

    private static List<string> Templates(string markup)
        => PageDirective.Matches(markup).Select(m => m.Groups[1].Value).ToList();

    // placeholder parameters
    private static string Concrete(string template) => Parameter.Replace(template, "x");

    // rail pages
    private static Dictionary<string, string> RailPages()
    {
        var pages = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in PageFiles())
        {
            var templates = Templates(File.ReadAllText(file));
            if (templates.Any(MergedPageSections.ByRoute.ContainsKey))
            {
                foreach (var template in templates)
                {
                    pages[template] = file;
                }
            }
        }
        return pages;
    }

    // audit link pages
    private static (Dictionary<string, string> Pages, List<string> Unresolved) RoutePages()
    {
        var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in PageFiles())
        {
            foreach (var template in Templates(File.ReadAllText(file)))
            {
                files[template] = file;
            }
        }

        var pages = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var unresolved = new List<string>();
        foreach (var route in AuditRoutes())
        {
            // legacy redirects
            var path = (LegacyRoutes.Target(route) ?? route).Split('?')[0];
            var templates = PageRouteTable.Find(path)?.GetCustomAttributes(typeof(RouteAttribute), inherit: false)
                .Cast<RouteAttribute>().Select(a => a.Template).Where(files.ContainsKey).ToList();
            if (templates is null or [])
            {
                unresolved.Add(route);
            }
            else
            {
                foreach (var template in templates)
                {
                    pages[template] = files[template];
                }
            }
        }
        return (pages, unresolved);
    }

    // all audit addresses
    private static IEnumerable<string> AuditRoutes()
    {
        var source = File.ReadAllText(Path.Combine(SourceRoot(), "Services", "AuditEntityDisplay.cs"));
        var arms = RouteArm.Matches(source).Select(m => m.Groups[1].Value).Distinct().Where(t => t != "SystemSetting");
        var keys = typeof(SystemSettingKeys).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f is { IsLiteral: true } && f.FieldType == typeof(string))
            .Select(f => (string)f.GetRawConstantValue()!)
            // config service keys
            .Concat([
                FinancingConfigService.SettingKey, FoodLimitConfigService.SettingKey, InactivityRadarService.SettingKey,
                ProbationRules.SettingKey, LlmQuotaConfigService.SettingKey, NooseiPrompts.AddendumKey,
                NooseiProviderService.SettingKey, InventoryScanBudget.SettingKey, CareerRequirementsService.SettingKey,
                RecruitingAutomationService.EnabledKey, RecruitingAutomationService.TemplateKey,
                SystemSettingKeys.DiscordWebhookPrefix + "x", SystemSettingKeys.DiscordRolePrefix + "x",
            ]);
        return arms.Select(t => AuditEntityDisplay.Route(t, "id-1"))
            .Concat(keys.Select(k => AuditEntityDisplay.Route("SystemSetting", k)))
            .OfType<string>()
            .Distinct();
    }

    private static Dictionary<string, string> ScannedPages()
    {
        var pages = RailPages();
        foreach (var (route, file) in RoutePages().Pages)
        {
            pages.TryAdd(route, file);
        }
        return pages;
    }

    /// <summary>Slug and policy name of every section inside an AuthorizeView.</summary>
    private static IEnumerable<(string Slug, string PolicyName)> ProtectedSections(string markup)
    {
        foreach (Match wrapper in Wrapper.Matches(markup))
        {
            var depth = 1;
            var at = wrapper.Index + wrapper.Length;
            var end = at;
            while (depth > 0 && end < markup.Length)
            {
                var open = markup.IndexOf("<AuthorizeView", end, StringComparison.Ordinal);
                var close = markup.IndexOf("</AuthorizeView>", end, StringComparison.Ordinal);
                if (close < 0)
                {
                    break;
                }
                if (open >= 0 && open < close)
                {
                    depth++;
                    end = open + 1;
                }
                else
                {
                    depth--;
                    end = close + 1;
                }
            }
            foreach (Match section in Section.Matches(markup[at..end]))
            {
                yield return (section.Groups[1].Value, wrapper.Groups[1].Value);
            }
        }
    }

    private static string PolicyValue(string constName)
        => (string)typeof(Policies).GetField(constName, BindingFlags.Public | BindingFlags.Static)!.GetRawConstantValue()!;

    [Fact]
    public void Every_rail_page_with_a_protected_section_is_found()
    {
        var pages = RailPages();

        // no empty scan
        foreach (var route in new[] { "/bewerbungen" })
        {
            Assert.True(pages.ContainsKey(route), $"Seite für {route} nicht gefunden");
        }
    }

    [Fact]
    public void Every_page_an_audit_route_points_at_is_found()
    {
        var (pages, unresolved) = RoutePages();

        Assert.Empty(unresolved);
        // route-only pages
        foreach (var route in new[] { "/dienstverordnung/absatz/{Id}", "/personen/{Id}", "/einstellungen", "/bewerbungen" })
        {
            Assert.True(pages.ContainsKey(route), $"Seite für {route} nicht gefunden");
        }
        Assert.DoesNotContain("/dienstverordnung/absatz/{Id}", MergedPageSections.ByRoute.Keys);
    }

    [Theory]
    [InlineData("/dienstverordnung/absatz/{Id}", "Active.Slug == RegulationPages.Receipts", "<RegulationQuotaPanel", "kenntnisnahme")]
    [InlineData("/dienstverordnung", "_place.Show == RegulationShow.Trash", "<RegulationTrash", "papierkorb")]
    public void The_closed_pages_of_the_regulation_are_guarded_like_their_links(string route, string shown, string part, string tab)
    {
        var text = File.ReadAllText(RoutePages().Pages.GetValueOrDefault(route) ?? Path.Combine(SourceRoot(), "Components", "Pages", "Regulation", "RegulationPage.razor"));

        Assert.Matches(Regex.Escape($"else if ({shown})") + @"\s*\{\s*<AuthorizeView Policy=""@Policies\.LeadershipPage""[^>]*>\s*" + part, text);
        Assert.Equal(Policies.LeadershipPage, SectionPolicies.For(Concrete(route), tab));
    }

    [Fact]
    public void Every_section_a_page_wraps_in_an_AuthorizeView_is_mapped_to_that_policy()
    {
        var problems = new List<string>();
        foreach (var (route, file) in ScannedPages())
        {
            foreach (var (slug, policyName) in ProtectedSections(File.ReadAllText(file)))
            {
                var mapped = SectionPolicies.For(Concrete(route), slug);
                if (mapped is null)
                {
                    problems.Add($"{route}?tab={slug}: fehlt in SectionPolicies ({policyName})");
                }
                else if (mapped != PolicyValue(policyName))
                {
                    problems.Add($"{route}?tab={slug}: Seite {policyName}, SectionPolicies {mapped}");
                }
            }
        }

        Assert.Empty(problems);
    }

    [Fact]
    public void The_internal_pages_of_the_wanted_desk_are_guarded_like_their_links()
    {
        Assert.Equal(WantedPages.InternalOnly.Order(), SectionPolicies.ByRoute["/fahndung"].Keys.Order());
        Assert.All(SectionPolicies.ByRoute["/fahndung"].Values, policy => Assert.Equal(Policies.InternalAgent, policy));
        Assert.All(WantedPages.InternalOnly, tab => Assert.Equal(WantedPages.Board, WantedPages.Known(tab, internalAgent: false)));
    }

    [Fact]
    public async Task The_guarded_sections_of_the_settings_are_closed_by_their_page_model()
    {
        var open = await SettingsPages.OpenAsync(_ => Task.FromResult(false));
        var guarded = SectionPolicies.ByRoute[SettingsPages.Address].Keys.ToList();

        Assert.NotEmpty(guarded);
        Assert.Equal(guarded.Order(), SettingsPages.All.Select(e => e.Slug).Except(open).Order());
        Assert.All(guarded, slug => Assert.Null(SettingsPages.Known(slug, open)));
    }

    [Fact]
    public void The_guarded_pages_of_the_personnel_area_are_closed_by_their_page_model()
    {
        var ordinary = ClaimsPrincipalBuilder.Agent().WithRank(Rank.SpecialAgent).Build();
        Assert.Equal(StaffPages.Tabs.Where(tab => !StaffPages.Offered(tab, ordinary)).Append(StaffPages.Ranking).Order(),
            SectionPolicies.ByRoute[StaffPages.Address].Keys.Order());
        // the ranking is closed to who is no agent of the house
        Assert.False(StaffPages.Offered(StaffPages.Ranking, ClaimsPrincipalBuilder.Anonymous()));
    }

    [Fact]
    public void The_guarded_pages_of_the_tests_are_closed_by_their_page_model()
    {
        var ordinary = ClaimsPrincipalBuilder.Agent().WithRank(Rank.SpecialAgent).Build();

        Assert.Equal(TestPages.Tabs.Where(tab => !TestPages.Offered(tab, ordinary)).Order(), SectionPolicies.ByRoute[TestPages.Address].Keys.Order());
        Assert.All(TestPages.Tabs, tab => Assert.Contains(tab, MergedPageSections.BySiblings[TestPages.Address]));
        Assert.All(SectionPolicies.ByRoute[TestPages.Address].Keys, tab => Assert.Equal(TestPages.Mine, TestPages.Known(tab, ordinary)));
    }

    [Fact]
    public void Every_mapped_section_exists_and_is_wrapped_by_its_page()
    {
        var pages = ScannedPages();
        var problems = new List<string>();
        foreach (var (route, sections) in SectionPolicies.ByRoute)
        {
            // gated by their page model, tested on their own
            if (MergedPageSections.BySiblings.ContainsKey(route) || route == "/dienstverordnung/absatz/{Id}")
            {
                continue;
            }
            if (!pages.TryGetValue(route, out var file))
            {
                problems.Add($"{route}: keine Seite gefunden");
                continue;
            }
            var markup = File.ReadAllText(file);
            var wrapped = ProtectedSections(markup).Select(s => s.Slug).ToHashSet();
            var declared = Section.Matches(markup).Select(m => m.Groups[1].Value).ToHashSet();
            foreach (var slug in sections.Keys)
            {
                // no merged list
                var known = MergedPageSections.ByRoute.TryGetValue(route, out var merged)
                    ? merged.Contains(slug)
                    : declared.Contains(slug);
                if (!known)
                {
                    problems.Add($"{route}?tab={slug}: Abschnitt fehlt in MergedPageSections und auf der Seite");
                }
                else if (!wrapped.Contains(slug))
                {
                    problems.Add($"{route}?tab={slug}: Seite schützt den Abschnitt nicht per AuthorizeView");
                }
            }
        }

        Assert.Empty(problems);
    }

    [Fact]
    public void An_admin_section_of_the_settings_page_is_mapped_to_the_admin_page_policy()
    {
        Assert.Equal(Policies.AdminPage, SectionPolicies.For("/einstellungen", "system"));
        Assert.Null(SectionPolicies.For("/einstellungen", "discord"));
        Assert.Null(SectionPolicies.For("/unbekannt", "system"));
    }

    [Fact]
    public void Every_mapped_route_opens_its_own_page()
    {
        var pages = SectionPolicies.ByRoute.Keys.Select(k => PageRouteTable.Find(Concrete(k))).ToList();

        Assert.All(pages, page => Assert.NotNull(page));
        Assert.Equal(pages.Count, pages.Distinct().Count());
    }

    /// <summary>Grading and the catalogue belong to the Administration.</summary>
    [Theory]
    [InlineData("korrektur")]
    [InlineData("katalog")]
    public void The_test_staff_tabs_use_the_staffing_policy(string section)
        => Assert.Equal(Policies.Staffing, SectionPolicies.For("/tests", section));

    [Fact]
    public void The_recruiting_nav_section_uses_the_staffing_policy()
        => Assert.Equal(Policies.Staffing, NavSectionPolicy.For(NavSection.VerwaltungBewerbungen));

    [Fact]
    public void The_editor_address_next_to_the_detail_pattern_is_not_the_detail_page()
    {
        Assert.Null(SectionPolicies.For("/dienstverordnung/absatz/neu", "kenntnisnahme"));
        Assert.NotEqual(Policies.LeadershipPage, SectionPolicies.For("/dienstverordnung/absatz/neu", "kenntnisnahme"));
    }

    [Fact]
    public void An_entry_covers_every_template_of_its_page()
    {
        // two templates
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> table =
            new Dictionary<string, IReadOnlyDictionary<string, string>>
            {
                ["/dienstverordnung/absatz/neu"] = new Dictionary<string, string> { ["abschnitt"] = Policies.LeadershipPage },
            };

        Assert.Equal(Policies.LeadershipPage, SectionPolicies.For("/dienstverordnung/absatz/neu", "abschnitt", table));
        Assert.Equal(Policies.LeadershipPage, SectionPolicies.For("/dienstverordnung/absatz/abc-1/neue-fassung", "abschnitt", table));
        Assert.Null(SectionPolicies.For("/dienstverordnung/absatz/abc-1", "abschnitt", table));
        Assert.Null(SectionPolicies.For("/dienstverordnung/absatz/neu", "anderer", table));
    }

    [Fact]
    public void A_table_entry_that_opens_no_page_or_repeats_a_page_is_rejected()
    {
        var sections = new Dictionary<string, string> { ["abschnitt"] = Policies.LeadershipPage };

        Assert.Throws<InvalidOperationException>(() => SectionPolicies.For("/einstellungen", "system",
            new Dictionary<string, IReadOnlyDictionary<string, string>> { ["/unbekannt"] = sections }));
        Assert.Throws<InvalidOperationException>(() => SectionPolicies.For("/einstellungen", "system",
            new Dictionary<string, IReadOnlyDictionary<string, string>>
            {
                ["/dienstverordnung/absatz/neu"] = sections,
                ["/dienstverordnung/absatz/{Id}/neue-fassung"] = sections,
            }));
    }

    [Fact]
    public void A_detail_page_section_is_found_by_the_concrete_address()
    {
        Assert.Equal(Policies.LeadershipPage, SectionPolicies.For("/dienstverordnung/absatz/abc-1", "kenntnisnahme"));
        Assert.Null(SectionPolicies.For("/dienstverordnung/absatz/abc-1", "absatz"));
        Assert.Null(SectionPolicies.For("/dienstverordnung/absatz", "kenntnisnahme"));
        Assert.Null(SectionPolicies.For("/dienstverordnung/absatz/abc-1/mehr", "kenntnisnahme"));
    }
}
