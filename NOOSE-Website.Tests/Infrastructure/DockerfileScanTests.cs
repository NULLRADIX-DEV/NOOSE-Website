using System.Runtime.CompilerServices;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>The image build keeps its publish shape and its output checks, held by source scan.</summary>
public class DockerfileScanTests
{
    [Fact]
    public void Publish_is_ready_to_run_for_linux_x64()
    {
        var publish = PublishLine();

        Assert.Contains("-r linux-x64", publish);
        Assert.Contains("--self-contained false", publish);
        Assert.Contains("-p:PublishReadyToRun=true", publish);
    }

    [Fact]
    public void Publish_still_restores_with_all_sources()
    {
        var lines = Code();

        Assert.DoesNotContain(lines, l => l.Contains("dotnet restore"));
        var copy = lines.FindIndex(l => l.TrimStart().StartsWith("COPY NOOSE-Website/ "));
        var publish = lines.FindIndex(l => l.Contains("dotnet publish"));
        Assert.True(copy >= 0 && publish > copy, "COPY NOOSE-Website/ must precede dotnet publish");
    }

    [Fact]
    public void Publish_stays_framework_dependent()
    {
        var publish = PublishLine();

        Assert.Contains("--self-contained false", publish);
        Assert.DoesNotContain("--self-contained true", publish);
        Assert.DoesNotContain("-p:SelfContained=true", publish);
    }

    [Fact]
    public void Blazor_script_check_survives()
    {
        var text = string.Join('\n', Code());

        Assert.Contains("test -f /app/wwwroot/_framework/blazor.web.js", text);
    }

    [Fact]
    public void Skia_native_check_survives()
    {
        var text = string.Join('\n', Code());

        Assert.Contains("test -f /app/libSkiaSharp.so", text);
    }

    [Fact]
    public void Version_check_survives()
    {
        var text = string.Join('\n', Code());

        Assert.Contains("grep -aq \"1\\.0\\.$BUILD_NUMBER\"", text);
    }

    private static string PublishLine() => Code().Single(l => l.Contains("dotnet publish"));

    private static List<string> Code([CallerFilePath] string here = "")
    {
        var path = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "Dockerfile"));
        return File.ReadAllLines(path).Where(l => !l.TrimStart().StartsWith('#')).ToList();
    }
}
