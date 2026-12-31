using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace NOOSE_Website.Tests.Components;

/// <summary>Everything the old header offered has a place in the shell.</summary>
public sealed class ShellParityScanTests
{
    private static string Project([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website"));

    private static string Read(string relative) => File.ReadAllText(Path.Combine(Project(), relative));

    private static string Shell()
    {
        var files = Directory.EnumerateFiles(Path.Combine(Project(), "Components", "Layout", "Shell"), "*.razor")
            .Append(Path.Combine(Project(), "Components", "Layout", "MainLayout.razor"))
            .Append(Path.Combine(Project(), "Components", "Layout", "HelpMenu.razor"))
            .Append(Path.Combine(Project(), "Components", "Layout", "LookUpMenu.razor"));
        return Regex.Replace(string.Join('\n', files.Select(File.ReadAllText)), @"@\*.*?\*@", "", RegexOptions.Singleline);
    }

    [Theory]
    [InlineData("QuickAddDialog")]
    [InlineData("<FirearmUseButton")]
    [InlineData("<DetaineeRightsButton")]
    [InlineData("href=\"/ki-assistent\"")]
    [InlineData("<HelpMenu")]
    [InlineData("<LookUpMenu")]
    [InlineData("LegalData.MakerUrl")]
    [InlineData("<PageHelpLink />")]
    [InlineData("<PageHelpLink InTree=\"true\"")]
    [InlineData("<NotificationBell")]
    [InlineData("<CommandPalette")]
    [InlineData("<KeyboardShortcuts")]
    [InlineData("NavArea.Ich")]
    [InlineData("NavArea.Hilfe")]
    [InlineData("NavCustomizeDialog")]
    [InlineData("action=\"/Account/Logout\"")]
    [InlineData("<AntiforgeryToken")]
    [InlineData("nooseEntwuerfeLoeschen()")]
    [InlineData("noosePushAbmelden()")]
    [InlineData("<EmergencyAlarmBanner")]
    [InlineData("<LivePresentationBanner")]
    [InlineData("<ChangelogNewsPrompt")]
    [InlineData("OnlyReadMode")]
    [InlineData("MaintenanceModeActive")]
    [InlineData("BannerText")]
    [InlineData("LegalData.ImprintUrl")]
    [InlineData("href=\"/datenschutz\"")]
    [InlineData("href=\"/nutzungsbedingungen\"")]
    [InlineData("href=\"/\"")]
    public void Every_header_function_has_a_place(string reference)
        => Assert.Contains(reference, Shell(), StringComparison.Ordinal);

    [Fact]
    public void The_alarm_is_part_of_the_header_and_no_notice()
    {
        var header = Read(Path.Combine("Components", "Layout", "Shell", "ShellHeader.razor"));

        Assert.Matches(@"<EmergencyAlarmBanner />\s*</header>", header);
        Assert.DoesNotContain("<EmergencyAlarmBanner", Read(Path.Combine("Components", "Layout", "Shell", "ShellNotices.razor")),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Header_rows_and_side_list_render_only_for_an_active_agent()
    {
        const string gate = @"<AuthorizeView Policy=""@Policies\.ActiveAgent""[^>]*>\s*<Authorized[^>]*>\s*";

        Assert.Matches(gate + @"<nav id=""nav""", Read(Path.Combine("Components", "Layout", "Shell", "ShellHeader.razor")));
        Assert.Matches(gate + @"<ShellMenuTree [^>]*/>\s*<ShellSide ", Read(Path.Combine("Components", "Layout", "MainLayout.razor")));
    }

    [Fact]
    public void Area_buttons_and_navigation_landmarks_keep_their_names()
    {
        var header = Read(Path.Combine("Components", "Layout", "Shell", "ShellHeader.razor"));

        Assert.Contains("aria-label=\"Hauptnavigation\"", header);
        Assert.Contains("aria-expanded=\"@(tab.Selected ? \"true\" : \"false\")\" aria-controls=\"zeile-2\"", header);
        Assert.Contains("aria-current=\"@(here ? \"page\" : null)\"", header);
        Assert.Contains("aria-label=\"Menü\"", Read(Path.Combine("Components", "Layout", "Shell", "ShellMenuTree.razor")));
        Assert.Contains("aria-label=\"Seiten\"", Read(Path.Combine("Components", "Layout", "Shell", "ShellSide.razor")));
    }

    [Fact]
    public void The_shell_script_is_fingerprinted()
    {
        var app = Read(Path.Combine("Components", "App.razor"));

        Assert.Contains("@Assets[\"nr/huelle.js\"]", app);
        Assert.DoesNotContain("huelle.js?v=", app);
        Assert.Contains("@Assets[\"nr/bedienung.js\"]", app);
    }

    [Fact]
    public void Quick_capture_sits_outside_the_page_boundary_behind_write_access()
    {
        var layout = Read(Path.Combine("Components", "Layout", "MainLayout.razor"));
        var tools = layout.IndexOf("<ShellTools", StringComparison.Ordinal);
        var boundaryEnd = layout.IndexOf("</PageErrorBoundary>", StringComparison.Ordinal);

        Assert.True(boundaryEnd >= 0, "no page boundary in MainLayout");
        Assert.True(tools > boundaryEnd, "tools inside the page boundary");
        Assert.Matches(@"<AuthorizeView Policy=""@Policies\.WriteAccess""[^>]*>\s*<button [^>]*data-werk=""erfassen""",
            Read(Path.Combine("Components", "Layout", "Shell", "ShellTools.razor")));
    }

    [Fact]
    public void The_old_shell_is_gone_from_the_layout()
    {
        var layout = Read(Path.Combine("Components", "Layout", "MainLayout.razor"));

        foreach (var old in new[] { "<MudAppBar", "<MudDrawer", "<NavMenu", "<NavBreadcrumbs", "<QuickCreateButton" })
        {
            Assert.DoesNotContain(old, layout, StringComparison.Ordinal);
        }
    }
}
