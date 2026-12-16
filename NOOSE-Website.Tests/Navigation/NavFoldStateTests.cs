using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using NOOSE_Website.Navigation;

namespace NOOSE_Website.Tests.Navigation;

/// <summary>A folding group stays rendered until its fold has settled.</summary>
public sealed class NavFoldStateTests
{
    private static string ProjectDir([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website"));

    private static NavFoldState OpenWith(string group)
    {
        var state = new NavFoldState();
        state.Open(group);
        return state;
    }

    [Fact]
    public void Toggle_open_group_enters_closing_and_stays_rendered()
    {
        var state = OpenWith("Akten");

        state.Toggle("Akten");

        Assert.Equal(FoldPhase.Closing, state.Phase("Akten"));
        Assert.Contains("Akten", state.Rendered);
    }

    [Fact]
    public void Settle_after_closing_removes_it()
    {
        var state = OpenWith("Akten");
        state.Toggle("Akten");

        Assert.True(state.Settle("Akten"));

        Assert.Equal(FoldPhase.Closed, state.Phase("Akten"));
        Assert.DoesNotContain("Akten", state.Rendered);
    }

    [Fact]
    public void Version_increases_on_open_toggle_and_settle()
    {
        var state = new NavFoldState();
        var seen = state.Version;

        state.Open("Akten");
        Assert.True(state.Version > seen);
        seen = state.Version;

        state.Toggle("Akten");
        Assert.True(state.Version > seen);
        seen = state.Version;

        state.Open("Akten");
        Assert.True(state.Version > seen);
        Assert.Equal(FoldPhase.Open, state.Phase("Akten"));
        seen = state.Version;

        state.Toggle("Akten");
        seen = state.Version;
        Assert.True(state.Settle("Akten"));
        Assert.True(state.Version > seen);
    }

    [Fact]
    public void Version_stays_when_settle_changes_nothing()
    {
        var state = OpenWith("Akten");
        var seen = state.Version;

        Assert.False(state.Settle("Akten"));

        Assert.Equal(seen, state.Version);
    }

    [Fact]
    public void Toggle_during_closing_reopens()
    {
        var state = OpenWith("Akten");
        state.Toggle("Akten");

        state.Toggle("Akten");

        Assert.Equal(FoldPhase.Open, state.Phase("Akten"));
        Assert.False(state.Settle("Akten"));
        Assert.Equal(FoldPhase.Open, state.Phase("Akten"));
    }

    [Fact]
    public void Settle_on_open_group_is_a_noop()
    {
        var state = OpenWith("Akten");

        Assert.False(state.Settle("Akten"));

        Assert.Equal(FoldPhase.Open, state.Phase("Akten"));
    }

    [Fact]
    public void Closed_group_is_not_rendered()
    {
        var state = new NavFoldState();

        Assert.Equal(FoldPhase.Closed, state.Phase("Akten"));
        Assert.Empty(state.Rendered);
        Assert.False(state.Settle("Akten"));
    }

    [Fact]
    public void Only_a_toggled_open_group_animates_in()
    {
        var state = OpenWith("Akten");
        Assert.False(state.AnimatesIn("Akten"));

        state.Toggle("Berichte");

        Assert.Equal(FoldPhase.Open, state.Phase("Berichte"));
        Assert.True(state.AnimatesIn("Berichte"));
        Assert.False(state.AnimatesIn("Akten"));
    }

    [Fact]
    public void Played_ends_the_opening_fold_quietly()
    {
        var state = OpenWith("Akten");
        state.Toggle("Berichte");
        var version = state.Version;

        state.Played("Berichte");

        Assert.False(state.AnimatesIn("Berichte"));
        Assert.Equal(FoldPhase.Open, state.Phase("Berichte"));
        Assert.Equal(version, state.Version);
    }

    [Fact]
    public void Menu_ends_the_opening_fold_after_it_played()
    {
        var menu = File.ReadAllText(Path.Combine(ProjectDir(), "Components", "Layout", "NavMenu.razor"));
        var toggle = Regex.Match(menu, @"private async Task ToggleAsync\(string group\)\s*\{(?<body>.*?)\n    \}", RegexOptions.Singleline);

        Assert.True(toggle.Success, "ToggleAsync fehlt");
        Assert.Contains("_ = SettleAfterAsync(group);", toggle.Groups["body"].Value);
        Assert.DoesNotContain("if (!open)", toggle.Groups["body"].Value);
        Assert.Contains("_fold.Played(group);", menu);
    }

    [Fact]
    public void Open_during_closing_keeps_the_group_open_without_animation()
    {
        var state = OpenWith("Akten");
        state.Toggle("Akten");

        state.Open("Akten");

        Assert.Equal(FoldPhase.Open, state.Phase("Akten"));
        Assert.False(state.AnimatesIn("Akten"));
    }
}
