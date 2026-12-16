using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace NOOSE_Website.Tests.Navigation;

/// <summary>The gliding marker is loaded once, and every container that attaches it renders its own pill.</summary>
public sealed class GleiterWiringScanTests
{
    private static readonly string[] AttachingFiles =
    [
        Path.Combine("Components", "Common", "Shared", "RecordSectionRail.razor"),
        Path.Combine("Components", "Layout", "NavMenu.razor"),
    ];

    private static string ProjectDir([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website"));

    private static string Read(string relative) => File.ReadAllText(Path.Combine(ProjectDir(), relative));

    [Fact]
    public void Gleiter_script_is_loaded_globally()
    {
        var app = Read(Path.Combine("Components", "App.razor"));

        Assert.Contains("@Assets[\"js/gleiter.js\"]", app);
        Assert.DoesNotContain("gleiter.js?v=", app);
        Assert.True(File.Exists(Path.Combine(ProjectDir(), "wwwroot", "js", "gleiter.js")));
    }

    [Fact]
    public void Release_drops_the_transition_listener()
    {
        var script = Read(Path.Combine("wwwroot", "js", "gleiter.js"));
        var release = Regex.Match(script, @"function release\(id\) \{(?<body>.*?)\n    \}", RegexOptions.Singleline);

        Assert.True(release.Success, "release() fehlt");
        Assert.Contains("state.pill.removeEventListener('transitionend', state.onEnd);", release.Groups["body"].Value);
        Assert.Contains("pill.addEventListener('transitionend', state.onEnd);", script);
        Assert.DoesNotContain("addEventListener('transitionend', function", script);
    }

    [Fact]
    public void Sync_falls_back_to_the_kept_position_when_the_old_element_is_gone()
    {
        var script = Read(Path.Combine("wwwroot", "js", "gleiter.js"));
        var sync = Regex.Match(script, @"function sync\(\) \{(?<body>.*?)\n        \}", RegexOptions.Singleline);

        Assert.True(sync.Success, "sync() fehlt");
        Assert.Contains("from = last.el.isConnected ? measure(last.el) : last.pos;", sync.Groups["body"].Value);
    }

    [Fact]
    public void Glide_writes_the_end_state_on_a_later_frame_without_a_forced_reflow()
    {
        var script = Read(Path.Combine("wwwroot", "js", "gleiter.js"));
        var glide = Regex.Match(script, @"function glide\(from, to\) \{(?<body>.*?)\n        \}", RegexOptions.Singleline);

        Assert.True(glide.Success, "glide() fehlt");
        var body = glide.Groups["body"].Value;
        var start = body.IndexOf("pill.style.transform = 'translate(' + from.x", StringComparison.Ordinal);
        var frame = body.IndexOf("requestAnimationFrame", StringComparison.Ordinal);
        var end = body.IndexOf("pill.style.transform = state.end;", StringComparison.Ordinal);

        Assert.True(start >= 0 && frame > start && end > frame, "Endzustand wird nicht nach dem Startzustand im Folgebild geschrieben");
        Assert.Equal(2, Regex.Matches(body, "requestAnimationFrame").Count);
        Assert.DoesNotContain("offsetWidth", body);
        Assert.DoesNotContain("getBoundingClientRect", body.Substring(start));
        Assert.Contains("window.setTimeout(finish, FALLBACK_MS)", body);
    }

    [Fact]
    public void Finish_keeps_the_last_known_position_without_an_active_element()
    {
        var script = Read(Path.Combine("wwwroot", "js", "gleiter.js"));
        var finish = Regex.Match(script, @"function finish\(\) \{(?<body>.*?)\n        \}", RegexOptions.Singleline);

        Assert.True(finish.Success, "finish() fehlt");
        Assert.DoesNotContain("state.last = null", finish.Groups["body"].Value);
        Assert.DoesNotContain(": null;\n            state.last", finish.Groups["body"].Value);
        Assert.Contains("if (current && position) { state.last = { el: current, pos: position }; }", finish.Groups["body"].Value);
    }

    [Fact]
    public void Every_attach_has_a_pill_and_a_stable_id()
    {
        var attaches = 0;
        foreach (var file in AttachingFiles)
        {
            var text = Read(file);
            var calls = Regex.Matches(text, @"nooseGleiter\.attach");
            var pills = Regex.Matches(text, "<span class=\"noose-gleiter\" aria-hidden=\"true\"></span>");
            attaches += calls.Count;

            Assert.True(calls.Count > 0, $"{file} ruft attach nicht auf");
            Assert.True(pills.Count >= calls.Count, $"{file}: weniger Überlagerungen ({pills.Count}) als attach-Aufrufe ({calls.Count})");

            foreach (Match id in Regex.Matches(text, @"nooseGleiter\.attach"",\s*([^,]+),"))
            {
                var argument = id.Groups[1].Value.Trim();
                if (argument.StartsWith('"'))
                {
                    Assert.Contains($"id=\"{argument.Trim('"')}\"", text);
                }
                else
                {
                    Assert.Matches($@"id=""@{Regex.Escape(argument)}""", text);
                }
            }
        }

        Assert.Equal(4, attaches);
    }

    [Fact]
    public void Attach_is_best_effort_after_render()
    {
        foreach (var file in AttachingFiles)
        {
            var text = Read(file);

            Assert.Contains("OnAfterRenderAsync", text);
            Assert.Contains("catch (JSDisconnectedException)", text);
            Assert.Contains("catch (JSException)", text);
        }
    }
}
