using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace NOOSE_Website.Tests.Services;

/// <summary>Pasted pictures respect the page state.</summary>
public sealed class PasteCoverageTests
{
    [Fact]
    public void Disabled_StopsAPaste()
    {
        var method = RazorMethod("PasteImageButton.razor", "OnPhotoPastedAsync");

        var guard = Regex.Match(method, @"if \([^)]*\bDisabled\b[^)]*\)\s*\{\s*return;");
        Assert.True(guard.Success);
        Assert.True(guard.Index < method.IndexOf("OnPasted.InvokeAsync", StringComparison.Ordinal));
    }

    [Fact]
    public void OpenDialog_BlocksThePageBehind()
    {
        var method = JsFunction("fotoeinfuegen.js", "waehle");

        Assert.Contains(".mud-dialog-container", method);
        Assert.Contains("dialog.contains(z.anker)", method);
    }

    [Fact]
    public void Pictures_AreSentOneByOne()
    {
        var method = JsFunction("fotoeinfuegen.js", "sende");

        Assert.Contains("await ref.invokeMethodAsync('OnPhotoPastedAsync'", method);
    }

    private static string RazorMethod(string file, string name)
    {
        var path = Directory.GetFiles(AppPath("Components"), file, SearchOption.AllDirectories).Single();
        return RazorCode.SplitMembers(File.ReadAllText(path)).Single(m => RazorCode.MemberName(m) == name);
    }

    private static string JsFunction(string file, string name)
    {
        var text = File.ReadAllText(AppPath("wwwroot", "js", file));
        var start = text.IndexOf($"function {name}(", StringComparison.Ordinal);
        Assert.True(start >= 0, $"{name} missing in {file}");

        var depth = 0;
        for (var i = text.IndexOf('{', start); i < text.Length; i++)
        {
            depth += text[i] == '{' ? 1 : text[i] == '}' ? -1 : 0;
            if (depth == 0)
            {
                return text[start..(i + 1)];
            }
        }
        return text[start..];
    }

    private static string AppPath(params string[] parts)
        => Path.GetFullPath(Path.Combine([Path.GetDirectoryName(Here())!, "..", "..", "NOOSE-Website", .. parts]));

    private static string Here([CallerFilePath] string here = "") => here;
}
