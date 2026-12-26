using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using NOOSE_Website.Tests.Infrastructure;

namespace NOOSE_Website.Tests.Components;

/// <summary>Chosen files are read before their dialog closes.</summary>
public sealed class DialogUploadScanTests
{
    [Fact]
    public void NoDialogResult_CarriesUnreadFiles()
    {
        var files = Directory.GetFiles(Root(), "*.razor", SearchOption.AllDirectories)
            .Select(path => (Name: Path.GetFileName(path), Text: File.ReadAllText(path))).ToList();

        // guards the path
        Assert.True(files.Count > 300, $"only {files.Count} files found");
        Assert.Empty(files.Where(f => Regex.IsMatch(f.Text, @"record\s+\w+\([^;{]*\bIBrowserFile\b")).Select(f => f.Name));
    }

    [Fact]
    public void Library_UploadsInsideTheDialog()
    {
        Assert.DoesNotContain("OpenReadStream", Library("LibraryPanel.razor"), StringComparison.Ordinal);
        Assert.DoesNotContain("IBrowserFile", Library("LibraryPanel.razor"), StringComparison.Ordinal);

        var upload = Member("UploadAsync");
        var send = upload.IndexOf("await FileBatch.SendAsync(", StringComparison.Ordinal);
        Assert.True(send >= 0 && send < upload.IndexOf("MudDialog.Close(", StringComparison.Ordinal));
    }

    [Fact]
    public void Library_LocksBeforeTheFirstWait()
    {
        var save = Member("SaveAsync");

        var guard = Regex.Match(save, @"if \(_busy\)\s*\{\s*return;\s*\}\s*_busy = true;");
        Assert.True(guard.Success);
        Assert.True(guard.Index < save.IndexOf("await ", StringComparison.Ordinal));
        Assert.Contains("_busy = closing;", save, StringComparison.Ordinal);
        Assert.Contains("Disabled=\"@(_busy || SaveDisabled)\"", Library("LibraryFileDialog.razor"), StringComparison.Ordinal);
    }

    private static string Member(string name)
        => RazorCode.SplitMembers(Library("LibraryFileDialog.razor")).Single(m => RazorCode.MemberName(m) == name);

    private static string Library(string file) => File.ReadAllText(Path.Combine(Root(), "Pages", "Documents", "Shared", file));

    private static string Root([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website", "Components"));
}
